using System.Security.Claims;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

public static class IssueEndpoints
{
    public static RouteGroupBuilder MapIssueEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/issues").WithTags("Issues");
        group.AddEndpointFilter(IssueAccess.GuardResponse);
        group.MapIssueManagement();
        group.MapIssuePhotos();

        group.MapGet("/campus-map", async (ClaimsPrincipal principal, UserManager<ApplicationUser> users,
            ApplicationDbContext db) =>
        {
            var viewer = users.GetUserId(principal);
            return await db.Issues.AsNoTracking().OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
                .Select(i => new CampusMapReportDto(i.Id, i.Title, i.Category.Name, i.Status,
                    i.Location == null ? null : i.Location.Name,
                    i.ReporterId == viewer ? i.SpecificLocationDetails : null,
                    i.Latitude, i.Longitude, i.ReporterId == viewer)).ToListAsync();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("GetCampusMapReports");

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

            var query = db.VisibleIssues(principal).AsNoTrackingWithIdentityResolution().AsSplitQuery()
                .Include(i => i.CurrentTechnician)
                .Include(i => i.Reporter)
                .Include(i => i.Category)
                .Include(i => i.Location)
                .Include(i => i.Photos)
                .Include(i => i.Upvotes)
                .Include(i => i.Comments.Where(c => isStaff || !c.IsStaffOnly))
                .Include(i => i.StatusLogs)
                .AsQueryable();

            if (status is not null)
                query = query.Where(i => i.Status == status);

            if (categoryId is not null)
                query = query.Where(i => i.CategoryId == categoryId);

            if (locationId is not null)
                query = query.Where(i => i.LocationId == locationId);

            if (mine == true && currentUserId is not null)
                query = principal.IsInRole(Roles.Technician) && !principal.IsInRole(Roles.Admin)
                    ? query.Where(i => i.CurrentTechnicianId == currentUserId)
                    : query.Where(i => i.ReporterId == currentUserId);

            var issues = await query
                .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
                .ToListAsync();

            return Results.Ok(issues.Select(i => new IssueSummaryDto(
                i.Id,
                i.Title,
                i.Description,
                UploadEndpoints.CoverUrl(i),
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
                i.UpdatedAt,
                i.Latitude, i.Longitude, i.CurrentTechnicianId,
                i.CurrentTechnician is null ? null : FormatUserName(i.CurrentTechnician),
                CompletedAt(i), CompletionNotes(i, isStaff))));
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

            var issue = await db.VisibleIssues(principal).AsNoTrackingWithIdentityResolution().AsSplitQuery()
                .Include(i => i.CurrentTechnician)
                .Include(i => i.Reporter)
                .Include(i => i.Category)
                .Include(i => i.Location)
                .Include(i => i.Photos)
                .Include(i => i.Upvotes)
                .Include(i => i.Comments.Where(c => isStaff || !c.IsStaffOnly)).ThenInclude(c => c.User)
                .Include(i => i.Assignments.Where(a => isStaff)).ThenInclude(a => a.Technician)
                .Include(i => i.Assignments.Where(a => isStaff)).ThenInclude(a => a.AssignedBy)
                .Include(i => i.StatusLogs).ThenInclude(s => s.ChangedBy)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (issue is null) return Results.NotFound();

            var photos = issue.Photos
                .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                .Select(UploadEndpoints.ToDto)
                .ToList();

            var comments = issue.Comments
                .Where(c => isStaff || !c.IsStaffOnly)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new CommentDto(c.Id, c.IssueId, c.UserId, FormatUserName(c.User), c.CommentText, c.IsStaffOnly, c.CreatedAt, c.AuthorRole))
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
                UploadEndpoints.CoverUrl(issue),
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
                statusLogs,
                issue.Latitude, issue.Longitude, issue.CurrentTechnicianId,
                issue.CurrentTechnician is null ? null : FormatUserName(issue.CurrentTechnician),
                CompletedAt(issue), CompletionNotes(issue, isStaff)));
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

            if (!ValidPin(req.Latitude, req.Longitude))
                return Results.BadRequest("Supply a latitude and longitude pair within geographic bounds.");
            if (req.PhotoUrl is not null)
                return Results.BadRequest("Attach photos to the created issue.");
            if (!principal.IsInRole(Roles.Admin) && (req.Priority.HasValue || req.Asset is not null))
                return Results.Forbid();
            if (req.Priority.HasValue && !Enum.IsDefined(req.Priority.Value))
                return Results.BadRequest("Invalid priority.");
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
                Latitude = req.Latitude,
                Longitude = req.Longitude,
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
            var isAdmin = principal.IsInRole(Roles.Admin);
            var issue = await db.VisibleIssues(principal).Include(i => i.Photos).SingleOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();

            if (!isAdmin && (!issue.CanContribute(principal) || issue.ReporterId != userId))
                return Results.Forbid();
            if (!isAdmin && (req.Priority.HasValue && req.Priority != issue.Priority ||
                req.Asset is not null && req.Asset != issue.Asset))
                return Results.Forbid();
            if (req.Priority.HasValue && !Enum.IsDefined(req.Priority.Value))
                return Results.BadRequest("Invalid priority.");
            if (req.PhotoUrl is not null && req.PhotoUrl != UploadEndpoints.CoverUrl(issue))
                return Results.BadRequest("Use this issue's photo endpoint to attach a photo.");
            if (req.HasLatitude != req.HasLongitude || !ValidPin(req.Latitude, req.Longitude))
                return Results.BadRequest("Supply a latitude and longitude pair within geographic bounds.");

            if (!await db.Categories.AnyAsync(c => c.Id == req.CategoryId))
                return Results.BadRequest("Invalid CategoryId.");
            if (req.LocationId is not null && !await db.Locations.AnyAsync(l => l.Id == req.LocationId))
                return Results.BadRequest("Invalid LocationId.");

            issue.Title = req.Title.Trim();
            issue.Description = req.Description.Trim();
            issue.CategoryId = req.CategoryId;
            issue.LocationId = req.LocationId;
            issue.SpecificLocationDetails = req.SpecificLocationDetails?.Trim();
            if (req.HasLatitude)
            {
                issue.Latitude = req.Latitude;
                issue.Longitude = req.Longitude;
            }
            if (isAdmin)
            {
                issue.Priority = req.Priority;
                issue.Asset = req.Asset?.Trim();
            }
            issue.Touch();
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("UpdateIssue");

        group.MapPost("/{id:int}/cancel", async (
            int id,
            ClaimsPrincipal principal,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var issue = await db.VisibleIssues(principal).SingleOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();

            var isAdmin = principal.IsInRole(Roles.Admin);
            if (!isAdmin && (!issue.CanContribute(principal) || issue.ReporterId != userId))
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
                AuthorRole = IssueAccess.AuthorRole(principal),
                IsStaffOnly = false,
                CreatedAt = now
            });
            issue.Status = IssueStatus.Closed;
            issue.Touch();

            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("CancelIssue");

        group.MapVoting();

        // Comments
        group.MapGet("/{id:int}/comments", async (
            int id,
            ClaimsPrincipal principal,
            ApplicationDbContext db) =>
        {
            var visibleIssues = db.VisibleIssues(principal);
            if (!await visibleIssues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);
            var comments = await db.Comments
                .Include(c => c.User)
                .Where(c => c.IssueId == id && visibleIssues.Contains(c.Issue) && (isStaff || !c.IsStaffOnly))
                .OrderBy(c => c.CreatedAt)
                .ToListAsync();

            return Results.Ok(comments.Select(c =>
                new CommentDto(c.Id, c.IssueId, c.UserId, FormatUserName(c.User), c.CommentText, c.IsStaffOnly, c.CreatedAt, c.AuthorRole)));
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

            var issue = await db.VisibleIssues(principal).SingleOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();
            if (!issue.CanContribute(principal)) return Results.Forbid();
            if (string.IsNullOrWhiteSpace(req.CommentText)) return Results.BadRequest("Comment text is required.");

            var isStaff = principal.IsInRole(Roles.Technician) || principal.IsInRole(Roles.Admin);
            var isStaffOnly = isStaff && req.IsStaffOnly;

            var comment = new Comment
            {
                IssueId = id,
                UserId = userId,
                CommentText = req.CommentText.Trim(),
                AuthorRole = IssueAccess.AuthorRole(principal),
                IsStaffOnly = isStaffOnly,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Comments.Add(comment);
            issue.Touch();
            await db.SaveChangesAsync();

            var author = await db.Users.FindAsync(userId);
            return Results.Created(
                $"/api/issues/{id}/comments/{comment.Id}",
                new CommentDto(comment.Id, comment.IssueId, comment.UserId, FormatUserName(author), comment.CommentText, comment.IsStaffOnly, comment.CreatedAt, comment.AuthorRole));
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

            var issue = await db.VisibleIssues(principal).SingleOrDefaultAsync(i => i.Id == id);
            if (issue is null) return Results.NotFound();
            if (!issue.CanContribute(principal)) return Results.Forbid();
            var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.IssueId == id);
            if (comment is null || comment.IsStaffOnly && !isAdmin && !principal.IsInRole(Roles.Technician)) return Results.NotFound();

            if (!isAdmin && comment.UserId != userId)
                return Results.Forbid();

            issue.Touch();
            db.Comments.Remove(comment);
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireUser)
        .WithName("DeleteIssueComment");

        // Assignments
        group.MapGet("/{id:int}/assignments", async (int id, ClaimsPrincipal principal, ApplicationDbContext db) =>
        {
            var visibleIssues = db.VisibleIssues(principal);
            if (!await visibleIssues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var assignments = await db.Assignments
                .Include(a => a.Technician)
                .Include(a => a.AssignedBy)
                .Where(a => a.IssueId == id && visibleIssues.Contains(a.Issue))
                .OrderByDescending(a => a.AssignedAt)
                .ToListAsync();

            return Results.Ok(assignments.Select(a =>
                new AssignmentDto(a.Id, a.IssueId, a.TechnicianId, FormatUserName(a.Technician), a.AssignedById, FormatUserName(a.AssignedBy), a.AssignedAt)));
        })
        .RequireAuthorization(Policies.RequireTechnician)
        .Produces<List<AssignmentDto>>()
        .WithName("GetIssueAssignments");

        // Status Logs
        group.MapGet("/{id:int}/status-logs", async (int id, ClaimsPrincipal principal, ApplicationDbContext db) =>
        {
            var visibleIssues = db.VisibleIssues(principal);
            if (!await visibleIssues.AnyAsync(i => i.Id == id))
                return Results.NotFound();

            var logs = await db.StatusLogs
                .Include(s => s.ChangedBy)
                .Where(s => s.IssueId == id && visibleIssues.Contains(s.Issue))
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

    private static bool ValidPin(double? latitude, double? longitude) =>
        latitude is null && longitude is null ||
        latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180;

    private static DateTimeOffset? CompletedAt(Issue issue) =>
        issue.Status is IssueStatus.Resolved or IssueStatus.Closed
            ? issue.StatusLogs.Where(s => s.NewStatus is IssueStatus.Resolved or IssueStatus.Closed)
                .Select(s => (DateTimeOffset?)s.ChangedAt).Max()
            : null;

    private static string? CompletionNotes(Issue issue, bool isStaff)
    {
        if (issue.Status is not (IssueStatus.Resolved or IssueStatus.Closed)) return null;
        const string prefix = "Repair completed: ";
        var note = issue.Comments.Where(c => (isStaff || !c.IsStaffOnly) &&
                (c.AuthorRole == Roles.Technician || c.AuthorRole == null && c.UserId == issue.CurrentTechnicianId) &&
                c.CommentText.StartsWith(prefix, StringComparison.Ordinal))
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).FirstOrDefault();
        return note?.CommentText[prefix.Length..];
    }

    internal static string FormatUserName(ApplicationUser? user)
    {
        if (user is null) return "Unknown";
        if (!string.IsNullOrWhiteSpace(user.DisplayName)) return user.DisplayName;
        var full = $"{user.FirstName} {user.LastName}".Trim();
        return string.IsNullOrWhiteSpace(full) ? user.Email ?? user.UserName ?? user.Id : full;
    }
}
