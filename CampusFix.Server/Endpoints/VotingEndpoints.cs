using System.Security.Claims;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

internal static class VotingEndpoints
{
    internal static void MapVoting(this RouteGroupBuilder group)
    {
        group.MapGet("/campus-map/{id:int}", async (int id, ClaimsPrincipal principal, ApplicationDbContext db) =>
        {
            var viewer = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            var report = await db.ReadableCampusReports(principal).AsNoTracking().Where(i => i.Id == id).Select(i =>
                new CampusReportDetailDto(i.Id, i.Title, i.Description, i.Category.Name,
                    i.Location == null ? null : i.Location.Name, i.Latitude, i.Longitude,
                    i.CreatedAt, i.Status, i.Priority, i.Upvotes.Count, i.Upvotes.Any(v => v.UserId == viewer),
                    i.SpecificLocationDetails, i.CurrentTechnician == null ? null : IssueEndpoints.FormatUserName(i.CurrentTechnician),
                    i.Asset, i.UpdatedAt, i.Photos.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                        .Select(p => new CampusReportPhotoDto(p.Id, $"/api/issues/{p.IssueId}/photos/{p.Id}", p.FileName ?? "Report photo")).ToList()))
                .SingleOrDefaultAsync();
            return report is null ? Results.NotFound() : Results.Ok(report);
        }).RequireAuthorization(Policies.RequireUser).Produces<CampusReportDetailDto>().WithName("GetCampusReportDetail");

        group.MapPut("/{id:int}/upvote", (int id, SetUpvoteRequest request, ClaimsPrincipal principal, ApplicationDbContext db) =>
            VoteAsync(id, request.HasUpvoted, principal, db))
            .RequireAuthorization(Policies.RequireUser).Produces<UpvoteResponse>().WithName("SetIssueUpvote");
        group.MapPost("/{id:int}/upvote", (int id, ClaimsPrincipal principal, ApplicationDbContext db) =>
            VoteAsync(id, null, principal, db))
            .RequireAuthorization(Policies.RequireUser).Produces<UpvoteResponse>().WithName("ToggleUpvote");
    }

    private static async Task<IResult> VoteAsync(int id, bool? desired, ClaimsPrincipal principal, ApplicationDbContext db)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Results.Unauthorized();
        return await db.Database.CreateExecutionStrategy().ExecuteAsync<IResult>(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync();
            // Serialize votes per ticket so two students crossing a threshold update the same count.
            var issue = await db.Issues.FromSqlInterpolated(
                $"SELECT * FROM \"Issues\" WHERE \"Id\" = {id} FOR UPDATE").SingleOrDefaultAsync();
            if (issue is null) return Results.NotFound();
            if (principal.IsInRole(Roles.Technician) && !issue.CanContribute(principal)) return Results.Forbid();
            if (issue.Status is IssueStatus.Closed or IssueStatus.Resolved)
                return Results.Conflict("Voting has closed for this report.");
            var vote = await db.Upvotes.FindAsync(userId, id);
            var selected = desired ?? (vote is null);
            var count = await db.Upvotes.CountAsync(v => v.IssueId == id);
            if (selected != (vote is not null))
            {
                if (selected)
                {
                    db.Upvotes.Add(new Upvote { UserId = userId, IssueId = id });
                    count++;
                    var floor = count >= 10 ? IssuePriority.High : count >= 5 ? IssuePriority.Medium : (IssuePriority?)null;
                    if (floor.HasValue && (issue.Priority is null || issue.Priority < floor)) issue.Priority = floor;
                }
                else
                {
                    db.Upvotes.Remove(vote!);
                    count--;
                }
                issue.Touch();
                await db.SaveChangesAsync();
            }
            await tx.CommitAsync();
            return Results.Ok(new UpvoteResponse(id, count, selected, issue.Priority));
        });
    }
}
