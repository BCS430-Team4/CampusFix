using System.Buffers.Binary;
using System.Security.Claims;
using System.Security.Cryptography;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace CampusFix.Server.Endpoints;

public static class UploadEndpoints
{
    public const string DefaultBucket = "campusfix";
    private const int MaxPhotos = 4;
    private const int MaxBytes = 5 * 1024 * 1024;
    private const string UploadPath = "/api/uploads/";

    public static RouteGroupBuilder MapUploadEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/uploads").WithTags("Uploads")
            .RequireAuthorization(Policies.RequireUser);
        group.AddEndpointFilter(IssueAccess.GuardResponse);

        group.MapPost("/", (int issueId, IFormFile file, ClaimsPrincipal principal,
            ApplicationDbContext db, IMinioClient minio, ILoggerFactory logs) =>
                UploadAsync(issueId, [file], principal, db, minio, logs, genericResponse: true))
            .DisableAntiforgery().Produces<UploadResponse>().WithName("UploadPhoto");

        group.MapGet("/{*key}", async (string key, ClaimsPrincipal principal, ApplicationDbContext db,
            IMinioClient minio, HttpContext context) =>
        {
            var visible = db.VisibleIssues(principal);
            var attached = await visible.SelectMany(i => i.Photos).AnyAsync(p => p.ObjectKey == key);
            // Old standalone uploads used root-level GUID keys stored only in Issue.PhotoUrl.
            if (!attached && !(IsLegacyKey(key) && await visible.AnyAsync(i => i.PhotoUrl == UploadPath + key)))
                return Results.NotFound();
            return await ReadObjectAsync(key, minio, context);
        }).WithName("GetUploadedPhoto");

        return api;
    }

    internal static void MapIssuePhotos(this RouteGroupBuilder group)
    {
        group.MapPost("/{id:int}/photos", (int id, IFormFileCollection files, ClaimsPrincipal principal,
            ApplicationDbContext db, IMinioClient minio, ILoggerFactory logs) =>
                UploadAsync(id, files, principal, db, minio, logs, genericResponse: false))
            .DisableAntiforgery().RequireAuthorization(Policies.RequireUser)
            .Produces<List<IssuePhotoDto>>().WithName("UploadIssuePhotos");

        group.MapGet("/{id:int}/photos/{photoId:int}", async (int id, int photoId, ClaimsPrincipal principal,
            ApplicationDbContext db, IMinioClient minio, HttpContext context) =>
        {
            var key = await db.ReadableCampusReports(principal).Where(i => i.Id == id).SelectMany(i => i.Photos)
                .Where(p => p.Id == photoId).Select(p => p.ObjectKey).SingleOrDefaultAsync();
            return key is null ? Results.NotFound() : await ReadObjectAsync(key, minio, context);
        }).RequireAuthorization(Policies.RequireUser).WithName("GetIssuePhotoContent");

        group.MapDelete("/{id:int}/photos/{photoId:int}", async (int id, int photoId, ClaimsPrincipal principal,
            ApplicationDbContext db, IMinioClient minio, ILoggerFactory logs) =>
        {
            var issue = await db.VisibleIssues(principal).Include(i => i.Photos).SingleOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();
            if (!issue.CanContribute(principal) || (IssueAccess.AuthorRole(principal) == Roles.User &&
                issue.Status != IssueStatus.Open)) return Results.Forbid();
            var photo = issue.Photos.SingleOrDefault(p => p.Id == photoId);
            if (photo is null) return Results.NotFound();

            issue.Photos.Remove(photo);
            db.IssuePhotos.Remove(photo);
            if (issue.PhotoUrl == UploadPath + photo.ObjectKey || issue.PhotoUrl == ToDto(photo).Url)
                issue.PhotoUrl = null;
            issue.Touch();
            await db.SaveChangesAsync();
            await RemoveObjectsAsync([photo.ObjectKey], minio, logs);
            return Results.NoContent();
        }).RequireAuthorization(Policies.RequireUser).WithName("DeleteIssuePhoto");

        group.MapDelete("/{id:int}", async (int id, ApplicationDbContext db, IMinioClient minio, ILoggerFactory logs) =>
        {
            var issue = await db.Issues.Include(i => i.Photos).SingleOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();
            var keys = issue.Photos.Select(p => p.ObjectKey).ToList();
            db.Issues.Remove(issue);
            await db.SaveChangesAsync();
            if (LegacyCoverKey(issue.PhotoUrl) is { } legacy &&
                !await db.Issues.AnyAsync(i => i.PhotoUrl == issue.PhotoUrl) &&
                !await db.IssuePhotos.AnyAsync(p => p.ObjectKey == legacy))
                keys.Add(legacy);
            await RemoveObjectsAsync(keys, minio, logs);
            return Results.NoContent();
        }).RequireAuthorization(Policies.RequireAdmin).WithName("DeleteIssue");
    }

    internal static IssuePhotoDto ToDto(IssuePhoto photo) =>
        new(photo.Id, photo.ObjectKey, $"/api/issues/{photo.IssueId}/photos/{photo.Id}",
            photo.ContentType, photo.CreatedAt, photo.FileName);

    internal static string? CoverUrl(Issue issue)
    {
        if (LegacyCoverKey(issue.PhotoUrl) is not null) return issue.PhotoUrl;
        var cover = issue.Photos.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).FirstOrDefault();
        return cover is null ? null : ToDto(cover).Url;
    }

    private static string? LegacyCoverKey(string? url) =>
        url?.StartsWith(UploadPath, StringComparison.Ordinal) == true && IsLegacyKey(url[UploadPath.Length..])
            ? url[UploadPath.Length..] : null;

    private static bool IsLegacyKey(string key) =>
        key.Length >= 32 && Guid.TryParseExact(key[..32], "N", out _) &&
        (key.Length == 32 || key[32] == '.' && key[33..].All(char.IsAsciiLetterOrDigit));

    private static async Task<IResult> UploadAsync(int id, IReadOnlyList<IFormFile> files,
        ClaimsPrincipal principal, ApplicationDbContext db, IMinioClient minio, ILoggerFactory logs, bool genericResponse)
    {
        var issue = await db.VisibleIssues(principal).Include(i => i.Photos).SingleOrDefaultAsync(i => i.Id == id);
        if (issue is null) return Results.NotFound();
        if (!issue.CanContribute(principal)) return Results.Forbid();
        if (files.Count is < 1 or > MaxPhotos) return Results.BadRequest("Choose one to four photos.");

        var requested = new List<IssuePhoto>();
        var pending = new List<(IssuePhoto Photo, IFormFile File)>();
        var latest = issue.Photos.Select(p => p.CreatedAt).DefaultIfEmpty(DateTimeOffset.MinValue).Max();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(name) || name.Length > 255 || name.Any(char.IsControl))
                return Results.BadRequest("Invalid photo filename.");
            if (file.Length is <= 0 or > MaxBytes) return Results.BadRequest("Photos must be 1 byte to 5 MiB.");

            await using var stream = file.OpenReadStream();
            var bytes = new byte[(int)file.Length];
            await stream.ReadExactlyAsync(bytes);
            var type = RasterType(bytes);
            if (type is null || !string.Equals(type, file.ContentType, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest("Choose a JPEG, PNG or WebP image matching its content type.");

            // The digest and name identify a replay, while a per-attempt suffix isolates
            // storage cleanup from concurrent requests uploading identical content.
            var digest = Convert.ToHexString(SHA256.HashData(bytes));
            var prefix = $"issues/{id}/{digest}-";
            var existing = issue.Photos.FirstOrDefault(p => p.FileName == name &&
                p.ObjectKey.StartsWith(prefix, StringComparison.Ordinal));
            if (existing is not null)
            {
                if (!requested.Contains(existing)) requested.Add(existing);
                continue;
            }
            if (issue.Photos.Count >= MaxPhotos) return Results.BadRequest("An issue can have up to four photos.");

            var now = DateTimeOffset.UtcNow;
            latest = now > latest.AddTicks(10) ? now : latest.AddTicks(10);
            var photo = new IssuePhoto { IssueId = id, ObjectKey = prefix + Guid.NewGuid().ToString("N"),
                ContentType = type, FileName = name, CreatedAt = latest };
            issue.Photos.Add(photo);
            requested.Add(photo);
            pending.Add((photo, file));
        }

        if (pending.Count != 0)
        {
            var attempted = new List<string>();
            bool saving = false;
            try
            {
                foreach (var (photo, file) in pending)
                {
                    attempted.Add(photo.ObjectKey);
                    await using var stream = file.OpenReadStream();
                    await minio.PutObjectAsync(new PutObjectArgs().WithBucket(DefaultBucket).WithObject(photo.ObjectKey)
                        .WithStreamData(stream).WithObjectSize(file.Length).WithContentType(photo.ContentType));
                }
                issue.Touch();
                saving = true;
                await db.SaveChangesAsync();
            }
            catch
            {
                // A connection loss during commit can leave a successfully persisted batch.
                // Only remove keys whose rows are absent. A retry will find any committed rows.
                if (saving)
                {
                    var persisted = await db.IssuePhotos.AsNoTracking().Where(p => attempted.Contains(p.ObjectKey))
                        .Select(p => p.ObjectKey).ToListAsync();
                    attempted.RemoveAll(persisted.Contains);
                }
                await RemoveObjectsAsync(attempted, minio, logs);
                throw;
            }
        }
        var photos = requested.Select(ToDto).ToList();
        return genericResponse ? Results.Ok(new UploadResponse(photos[0].ObjectKey, photos[0].Url)) : Results.Ok(photos);
    }

    private static string? RasterType(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 16 && data[0] == 0xff && data[1] == 0xd8 && data[2] == 0xff &&
            data[^2] == 0xff && data[^1] == 0xd9 && data.IndexOf((ReadOnlySpan<byte>)[0xff, 0xda]) >= 0)
            return "image/jpeg";
        if (data.Length >= 45 && data[..8].SequenceEqual((ReadOnlySpan<byte>)[137, 80, 78, 71, 13, 10, 26, 10]) &&
            BinaryPrimitives.ReadUInt32BigEndian(data[8..]) == 13 && data[12..16].SequenceEqual("IHDR"u8) &&
            BinaryPrimitives.ReadUInt32BigEndian(data[16..]) > 0 && BinaryPrimitives.ReadUInt32BigEndian(data[20..]) > 0 &&
            data[^8..^4].SequenceEqual("IEND"u8)) return "image/png";
        if (data.Length >= 26 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8) &&
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == data.Length - 8 &&
            (data[12..16].SequenceEqual("VP8 "u8) || data[12..16].SequenceEqual("VP8L"u8) ||
             data[12..16].SequenceEqual("VP8X"u8))) return "image/webp";
        return null;
    }

    private static async Task<IResult> ReadObjectAsync(string key, IMinioClient minio, HttpContext context)
    {
        try
        {
            var cancellation = context.RequestAborted;
            var stat = await minio.StatObjectAsync(new StatObjectArgs().WithBucket(DefaultBucket).WithObject(key), cancellation);
            if (stat.Size is <= 0 or > MaxBytes) return Results.NotFound();
            using var bytes = new MemoryStream((int)stat.Size);
            await minio.GetObjectAsync(new GetObjectArgs().WithBucket(DefaultBucket).WithObject(key)
                .WithCallbackStream((source, ct) => source.CopyToAsync(bytes, ct)), cancellation);
            var type = RasterType(bytes.GetBuffer().AsSpan(0, (int)bytes.Length));
            if (type is null) return Results.NotFound();
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Bytes(bytes.GetBuffer().AsMemory(0, (int)bytes.Length), type);
        }
        catch (ObjectNotFoundException)
        {
            return Results.NotFound();
        }
    }

    private static async Task RemoveObjectsAsync(IEnumerable<string> keys, IMinioClient minio, ILoggerFactory logs)
    {
        foreach (var key in keys)
        {
            var remove = new RemoveObjectArgs().WithBucket(DefaultBucket).WithObject(key);
            try
            {
                await minio.RemoveObjectAsync(remove);
            }
            catch (Exception)
            {
                try { await minio.RemoveObjectAsync(remove); }
                catch (Exception error)
                {
                    logs.CreateLogger(typeof(UploadEndpoints)).LogError(error, "Storage cleanup failed for {ObjectKey}", key);
                }
            }
        }
    }
}
