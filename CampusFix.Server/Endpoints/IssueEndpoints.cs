using System.Security.Claims;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Minio;
using Minio.DataModel.Args;

namespace CampusFix.Server.Endpoints;

public static class IssueEndpoints
{
    public static RouteGroupBuilder MapIssueEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/issues").WithTags("Issues");

        group.MapGet("/", async (
            IssueStatus? status,
            int? categoryId,
            int? locationId,
            bool? mine,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var currentUserId = userManager.GetUserId(principal);
            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);

            var query = db.Issues
                .Include(i => i.Reporter)
                .Include(i => i.Category)
                .Include(i => i.Location)
                .Include(i => i.Photos)
                .Include(i => i.Upvotes)
                .Include(i => i.Comments)
                .AsQueryable();

            if (status is not null)
                query = query.Where(i => i.Status == status);

            if (categoryId is not null)
                query = query.Where(i => i.CategoryId == categoryId);

            if (locationId is not null)
                query = query.Where(i => i.LocationId == locationId);

            if (mine == true && currentUserId is not null)
                query = query.Where(i => i.ReporterId == currentUserId);

            var issues = await query
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            return Results.Ok(issues.Select(i => new IssueSummaryDto(
                i.Id,
                i.Title,
                i.Description,
                i.PhotoUrl ?? (i.Photos.FirstOrDefault() is { } firstPhoto ? $"/api/uploads/{firstPhoto.ObjectKey}" : null),
                i.Status,
                i.Priority,
                i.ReporterId,
                FormatUserName(i.Reporter),
                i.CategoryId,
                i.Category.Name,
                i.LocationId,
                i.Location?.Name,
                i.SpecificLocationDetails,
                i.Asset,
                i.Upvotes.Count,
                currentUserId is not null && i.Upvotes.Any(u => u.UserId == currentUserId),
                isStaff ? i.Comments.Count : i.Comments.Count(c => !c.IsStaffOnly),
                i.Photos.Count,
                i.CreatedAt,
                i.UpdatedAt)));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<List<IssueSummaryDto>>()
        .WithName("GetIssues");

        group.MapGet("/{id:int}", async (
            int id,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var currentUserId = userManager.GetUserId(principal);
            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);

            var issue = await db.Issues
                .Include(i => i.Reporter)
                .Include(i => i.Category)
                .Include(i => i.Location)
                .Include(i => i.Photos)
                .Include(i => i.Upvotes)
                .Include(i => i.Comments).ThenInclude(c => c.User)
                .Include(i => i.Assignments).ThenInclude(a => a.Technician)
                .Include(i => i.Assignments).ThenInclude(a => a.AssignedBy)
                .Include(i => i.StatusLogs).ThenInclude(s => s.ChangedBy)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (issue is null) return Results.NotFound();

            var photos = issue.Photos
                .OrderBy(p => p.CreatedAt)
                .Select(p => new IssuePhotoDto(p.Id, p.ObjectKey, $"/api/uploads/{p.ObjectKey}", p.ContentType, p.CreatedAt))
                .ToList();

            var comments = issue.Comments
                .Where(c => isStaff || !c.IsStaffOnly)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new CommentDto(c.Id, c.IssueId, c.UserId, FormatUserName(c.User), c.CommentText, c.IsStaffOnly, c.CreatedAt))
                .ToList();

            var assignments = isStaff
                ? issue.Assignments
                    .OrderByDescending(a => a.AssignedAt)
                    .Select(a => new AssignmentDto(a.Id, a.IssueId, a.TechnicianId, FormatUserName(a.Technician), a.AssignedById, FormatUserName(a.AssignedBy), a.AssignedAt))
                    .ToList()
                : [];

            var statusLogs = issue.StatusLogs
                .OrderByDescending(s => s.ChangedAt)
                .Select(s => new StatusLogDto(s.Id, s.IssueId, s.ChangedById, FormatUserName(s.ChangedBy), s.OldStatus, s.NewStatus, s.ChangedAt))
                .ToList();

            return Results.Ok(new IssueDetailDto(
                issue.Id,
                issue.Title,
                issue.Description,
                issue.PhotoUrl ?? photos.FirstOrDefault()?.Url,
                issue.Status,
                issue.Priority,
                issue.ReporterId,
                FormatUserName(issue.Reporter),
                issue.CategoryId,
                issue.Category.Name,
                issue.LocationId,
                issue.Location?.Name,
                issue.SpecificLocationDetails,
                issue.Asset,
                issue.Upvotes.Count,
                currentUserId is not null && issue.Upvotes.Any(u => u.UserId == currentUserId),
                issue.CreatedAt,
                issue.UpdatedAt,
                photos,
                comments,
                assignments,
                statusLogs));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<IssueDetailDto>()
        .WithName("GetIssue");

        group.MapPost("/", async (
            CreateIssueRequest req,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId))
                return Results.BadRequest("Invalid CategoryId.");
            if (req.LocationId is not null && !await db.Locations.AnyAsync(l => l.Id == req.LocationId))
                return Results.BadRequest("Invalid LocationId.");

            var now = DateTimeOffset.UtcNow;
            var issue = new Issue
            {
                Title = req.Title.Trim(),
                Description = req.Description.Trim(),
                CategoryId = req.CategoryId,
                LocationId = req.LocationId,
                SpecificLocationDetails = req.SpecificLocationDetails?.Trim(),
                Asset = req.Asset?.Trim(),
                PhotoUrl = req.PhotoUrl,
                Priority = req.Priority,
                Status = IssueStatus.Open,
                ReporterId = userId,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Issues.Add(issue);
            await db.SaveChangesAsync();

            return Results.Created($"/api/issues/{issue.Id}", new IdResponse(issue.Id));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<IdResponse>(StatusCodes.Status201Created)
        .WithName("CreateIssue");

        group.MapPut("/{id:int}", async (
            int id,
            UpdateIssueRequest req,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);

            var issue = await db.Issues.FindAsync(id);
            if (issue is null) return Results.NotFound();

            if (!isStaff && issue.ReporterId != userId)
                return Results.Forbid();

            if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId))
                return Results.BadRequest("Invalid CategoryId.");
            if (req.LocationId is not null && !await db.Locations.AnyAsync(l => l.Id == req.LocationId))
                return Results.BadRequest("Invalid LocationId.");

            issue.Title = req.Title.Trim();
            issue.Description = req.Description.Trim();
            issue.CategoryId = req.CategoryId;
            issue.LocationId = req.LocationId;
            issue.SpecificLocationDetails = req.SpecificLocationDetails?.Trim();
            if (isStaff)
                issue.Asset = req.Asset?.Trim();
            issue.PhotoUrl = req.PhotoUrl;
            if (isStaff || req.Priority is not null)
                issue.Priority = req.Priority;
            issue.UpdatedAt = DateTimeOffset.UtcNow;

            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("UpdateIssue");

        group.MapPatch("/{id:int}/status", async (
            int id,
            UpdateIssueStatusRequest req,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var issue = await db.Issues.FindAsync(id);
            if (issue is null) return Results.NotFound();

            if (issue.Status != req.Status)
            {
                db.StatusLogs.Add(new StatusLog
                {
                    IssueId = issue.Id,
                    ChangedById = userId,
                    OldStatus = issue.Status,
                    NewStatus = req.Status,
                    ChangedAt = DateTimeOffset.UtcNow
                });
                issue.Status = req.Status;
                issue.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync();
            }

            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireTechnician)
        .WithName("UpdateIssueStatus");

        group.MapDelete("/{id:int}", async (int id, ApplicationDbContext db, IMinioClient minio) =>
        {
            var issue = await db.Issues
                .Include(i => i.Photos)
                .FirstOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();

            foreach (var photo in issue.Photos)
            {
                await minio.RemoveObjectAsync(new RemoveObjectArgs()
                    .WithBucket(UploadEndpoints.DefaultBucket)
                    .WithObject(photo.ObjectKey));
            }

            db.Issues.Remove(issue);
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("DeleteIssue");

        group.MapPost("/{id:int}/cancel", async (
            int id,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var issue = await db.Issues.FindAsync(id);
            if (issue is null) return Results.NotFound();

            var isAdmin = principal.IsInRole(Roles.Admin);
            if (!isAdmin && issue.ReporterId != userId)
                return Results.Forbid();

            if (issue.Status != IssueStatus.Open)
                return Results.BadRequest("Only open issues can be cancelled.");

            var now = DateTimeOffset.UtcNow;
            db.StatusLogs.Add(new StatusLog
            {
                IssueId = issue.Id,
                ChangedById = userId,
                OldStatus = issue.Status,
                NewStatus = IssueStatus.Closed,
                ChangedAt = now
            });
            db.Comments.Add(new Comment
            {
                IssueId = issue.Id,
                UserId = userId,
                CommentText = "Report cancelled by reporter.",
                IsStaffOnly = false,
                CreatedAt = now
            });
            issue.Status = IssueStatus.Closed;
            issue.UpdatedAt = now;

            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("CancelIssue");

        // Photos (S3 / MinIO)
        group.MapPost("/{id:int}/photos", async (
            int id,
            IFormFileCollection files,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db,
            IMinioClient minio) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var issue = await db.Issues.Include(i => i.Photos).FirstOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();

            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);
            if (!isStaff && issue.ReporterId != userId)
                return Results.Forbid();

            if (files.Count == 0)
                return Results.BadRequest("No files uploaded.");

            var added = new List<IssuePhoto>();
            foreach (var file in files)
            {
                if (file.Length == 0) continue;
                var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
                if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    return Results.BadRequest($"Unsupported file type '{contentType}'. Only images are allowed.");

                var ext = Path.GetExtension(file.FileName);
                var key = $"issues/{id}/{Guid.NewGuid():N}{ext}";

                await using var stream = file.OpenReadStream();
                await minio.PutObjectAsync(new PutObjectArgs()
                    .WithBucket(UploadEndpoints.DefaultBucket)
                    .WithObject(key)
                    .WithStreamData(stream)
                    .WithObjectSize(file.Length)
                    .WithContentType(contentType));

                var photo = new IssuePhoto
                {
                    IssueId = id,
                    ObjectKey = key,
                    ContentType = contentType,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                db.IssuePhotos.Add(photo);
                added.Add(photo);
            }

            if (added.Count == 0)
                return Results.BadRequest("All uploaded files were empty.");

            issue.PhotoUrl ??= $"/api/uploads/{added[0].ObjectKey}";
            issue.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            return Results.Ok(added.Select(p =>
                new IssuePhotoDto(p.Id, p.ObjectKey, $"/api/uploads/{p.ObjectKey}", p.ContentType, p.CreatedAt)).ToList());
        })
        .DisableAntiforgery()
        .RequireAuthorization(Policies.RequireUser)
        .Produces<List<IssuePhotoDto>>()
        .WithName("UploadIssuePhotos");

        group.MapDelete("/{id:int}/photos/{photoId:int}", async (
            int id,
            int photoId,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db,
            IMinioClient minio) =>
        {
            var userId = userManager.GetUserId(principal);
            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);

            var issue = await db.Issues.Include(i => i.Photos).FirstOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();

            if (!isStaff && (issue.ReporterId != userId || issue.Status != IssueStatus.Open))
                return Results.Forbid();

            var photo = issue.Photos.FirstOrDefault(p => p.Id == photoId);
            if (photo is null) return Results.NotFound();

            await minio.RemoveObjectAsync(new RemoveObjectArgs()
                .WithBucket(UploadEndpoints.DefaultBucket)
                .WithObject(photo.ObjectKey));

            db.IssuePhotos.Remove(photo);
            if (issue.PhotoUrl == $"/api/uploads/{photo.ObjectKey}")
            {
                var next = issue.Photos.FirstOrDefault(p => p.Id != photoId);
                issue.PhotoUrl = next is not null ? $"/api/uploads/{next.ObjectKey}" : null;
            }
            issue.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("DeleteIssuePhoto");

        // Upvotes
        group.MapPost("/{id:int}/upvote", async (
            int id,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            if (!await db.Issues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var existing = await db.Upvotes.FindAsync(userId, id);
            bool hasUpvoted;
            if (existing is null)
            {
                db.Upvotes.Add(new Upvote { UserId = userId, IssueId = id });
                hasUpvoted = true;
            }
            else
            {
                db.Upvotes.Remove(existing);
                hasUpvoted = false;
            }

            await db.SaveChangesAsync();
            var count = await db.Upvotes.CountAsync(u => u.IssueId == id);
            return Results.Ok(new UpvoteResponse(id, count, hasUpvoted));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<UpvoteResponse>()
        .WithName("ToggleUpvote");

        // Comments
        group.MapGet("/{id:int}/comments", async (
            int id,
            ClaimsPrincipal principal,
            ApplicationDbContext db) =>
        {
            if (!await db.Issues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);
            var comments = await db.Comments
                .Include(c => c.User)
                .Where(c => c.IssueId == id && (isStaff || !c.IsStaffOnly))
                .OrderBy(c => c.CreatedAt)
                .ToListAsync();

            return Results.Ok(comments.Select(c =>
                new CommentDto(c.Id, c.IssueId, c.UserId, FormatUserName(c.User), c.CommentText, c.IsStaffOnly, c.CreatedAt)));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<List<CommentDto>>()
        .WithName("GetIssueComments");

        group.MapPost("/{id:int}/comments", async (
            int id,
            CreateCommentRequest req,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var issue = await db.Issues.FindAsync(id);
            if (issue is null) return Results.NotFound();

            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);
            var isStaffOnly = isStaff && req.IsStaffOnly;

            var comment = new Comment
            {
                IssueId = id,
                UserId = userId,
                CommentText = req.CommentText.Trim(),
                IsStaffOnly = isStaffOnly,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Comments.Add(comment);
            issue.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();

            var author = await db.Users.FindAsync(userId);
            return Results.Created(
                $"/api/issues/{id}/comments/{comment.Id}",
                new CommentDto(comment.Id, comment.IssueId, comment.UserId, FormatUserName(author), comment.CommentText, comment.IsStaffOnly, comment.CreatedAt));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<CommentDto>(StatusCodes.Status201Created)
        .WithName("CreateIssueComment");

        group.MapDelete("/{id:int}/comments/{commentId:int}", async (
            int id,
            int commentId,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            var isAdmin = principal.IsInRole(Roles.Admin);

            var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.IssueId == id);
            if (comment is null) return Results.NotFound();

            if (!isAdmin && comment.UserId != userId)
                return Results.Forbid();

            db.Comments.Remove(comment);
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("DeleteIssueComment");

        // Assignments
        group.MapGet("/{id:int}/assignments", async (int id, ApplicationDbContext db) =>
        {
            if (!await db.Issues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var assignments = await db.Assignments
                .Include(a => a.Technician)
                .Include(a => a.AssignedBy)
                .Where(a => a.IssueId == id)
                .OrderByDescending(a => a.AssignedAt)
                .ToListAsync();

            return Results.Ok(assignments.Select(a =>
                new AssignmentDto(a.Id, a.IssueId, a.TechnicianId, FormatUserName(a.Technician), a.AssignedById, FormatUserName(a.AssignedBy), a.AssignedAt)));
        })
        .RequireAuthorization(Policies.RequireTechnician)
        .Produces<List<AssignmentDto>>()
        .WithName("GetIssueAssignments");

        group.MapPost("/{id:int}/assignments", async (
            int id,
            CreateAssignmentRequest req,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var assignedById = userManager.GetUserId(principal);
            if (assignedById is null) return Results.Unauthorized();

            var issue = await db.Issues.FindAsync(id);
            if (issue is null) return Results.NotFound();

            var technician = await userManager.FindByIdAsync(req.TechnicianId);
            if (technician is null) return Results.BadRequest("Invalid TechnicianId.");

            var now = DateTimeOffset.UtcNow;
            var assignment = new Assignment
            {
                IssueId = id,
                TechnicianId = req.TechnicianId,
                AssignedById = assignedById,
                AssignedAt = now
            };
            db.Assignments.Add(assignment);

            if (issue.Status == IssueStatus.Open)
            {
                db.StatusLogs.Add(new StatusLog
                {
                    IssueId = id,
                    ChangedById = assignedById,
                    OldStatus = issue.Status,
                    NewStatus = IssueStatus.Assigned,
                    ChangedAt = now
                });
                issue.Status = IssueStatus.Assigned;
            }
            issue.UpdatedAt = now;

            await db.SaveChangesAsync();

            var assigner = await db.Users.FindAsync(assignedById);
            return Results.Created(
                $"/api/issues/{id}/assignments/{assignment.Id}",
                new AssignmentDto(assignment.Id, assignment.IssueId, assignment.TechnicianId, FormatUserName(technician), assignment.AssignedById, FormatUserName(assigner), assignment.AssignedAt));
        })
        .RequireAuthorization(Policies.RequireTechnician)
        .Produces<AssignmentDto>(StatusCodes.Status201Created)
        .WithName("CreateIssueAssignment");

        // Status Logs
        group.MapGet("/{id:int}/status-logs", async (int id, ApplicationDbContext db) =>
        {
            if (!await db.Issues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var logs = await db.StatusLogs
                .Include(s => s.ChangedBy)
                .Where(s => s.IssueId == id)
                .OrderByDescending(s => s.ChangedAt)
                .ToListAsync();

            return Results.Ok(logs.Select(s =>
                new StatusLogDto(s.Id, s.IssueId, s.ChangedById, FormatUserName(s.ChangedBy), s.OldStatus, s.NewStatus, s.ChangedAt)));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<List<StatusLogDto>>()
        .WithName("GetIssueStatusLogs");

        return api;
    }

    private static string FormatUserName(ApplicationUser? user)
    {
        if (user is null) return "Unknown";
        if (!string.IsNullOrWhiteSpace(user.DisplayName)) return user.DisplayName;
        var full = $"{user.FirstName} {user.LastName}".Trim();
        return string.IsNullOrWhiteSpace(full) ? user.Email ?? user.UserName ?? user.Id : full;
    }
}
