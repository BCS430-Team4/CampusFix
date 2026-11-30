using CampusFix.Server.Auth;
using Minio;
using Minio.DataModel.Args;

namespace CampusFix.Server.Endpoints;

public static class UploadEndpoints
{
    public const string DefaultBucket = "campusfix";

    public static RouteGroupBuilder MapUploadEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/uploads").WithTags("Uploads");

        group.MapPost("/", async (IFormFile file, IMinioClient minio) =>
        {
            if (file.Length == 0) return Results.BadRequest("Empty file.");

            var ext = Path.GetExtension(file.FileName);
            var key = $"{Guid.NewGuid():N}{ext}";

            await using var stream = file.OpenReadStream();
            await minio.PutObjectAsync(new PutObjectArgs()
                .WithBucket(DefaultBucket)
                .WithObject(key)
                .WithStreamData(stream)
                .WithObjectSize(file.Length)
                .WithContentType(string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType));

            return Results.Ok(new UploadResponse(key, $"/api/uploads/{key}"));
        })
        .DisableAntiforgery()
        .RequireAuthorization(Policies.RequireUser)
        .Produces<UploadResponse>()
        .WithName("UploadPhoto");

        group.MapGet("/{*key}", async (string key, IMinioClient minio) =>
        {
            var ms = new MemoryStream();
            var stat = await minio.StatObjectAsync(new StatObjectArgs()
                .WithBucket(DefaultBucket)
                .WithObject(key));

            await minio.GetObjectAsync(new GetObjectArgs()
                .WithBucket(DefaultBucket)
                .WithObject(key)
                .WithCallbackStream(s => s.CopyTo(ms)));

            ms.Position = 0;
            return Results.File(ms, stat.ContentType ?? "application/octet-stream");
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("GetUploadedPhoto");

        return api;
    }
}
