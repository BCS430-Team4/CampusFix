using System.Security.Claims;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

internal static class IssueManagementEndpoints
{
    internal static void MapIssueManagement(this RouteGroupBuilder group)
    {
        group.MapPost("/{id:int}/claim", async (int id, ClaimsPrincipal principal, ApplicationDbContext db) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Results.Unauthorized();
            var issue = await db.Issues.SingleOrDefaultAsync(i =>
                i.Id == id && i.Status == IssueStatus.Open && i.CurrentTechnicianId == null);
            if (issue is null) return Results.Conflict("This issue is unavailable to claim.");

            Assign(issue, userId, userId);
            ChangeStatus(issue, IssueStatus.Assigned, userId);
            issue.Touch();
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Technician))
          .Produces(StatusCodes.Status204NoContent).Produces(StatusCodes.Status409Conflict).WithName("ClaimIssue");

        group.MapPost("/{id:int}/release", async (int id, ClaimsPrincipal principal, ApplicationDbContext db) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null) return Results.Unauthorized();
            var issue = await db.Issues.SingleOrDefaultAsync(i =>
                i.Id == id && i.CurrentTechnicianId == userId);
            if (issue is null) return Results.NotFound();
            if (issue.Status != IssueStatus.Assigned) return Results.Conflict("Only an assigned issue can be released.");

            issue.CurrentTechnicianId = null;
            ChangeStatus(issue, IssueStatus.Open, userId);
            issue.Touch();
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Technician))
          .Produces(StatusCodes.Status204NoContent).WithName("ReleaseIssue");

        group.MapPatch("/{id:int}/management", ManageAsync)
            .RequireAuthorization(Policies.RequireTechnician)
            .Produces(StatusCodes.Status204NoContent).WithName("UpdateIssueManagement");

        group.MapPatch("/{id:int}/status", (int id, UpdateIssueStatusRequest req, ClaimsPrincipal principal,
            UserManager<ApplicationUser> users, ApplicationDbContext db) =>
                ManageAsync(id, new UpdateIssueManagementRequest { Status = req.Status }, principal, users, db))
            .RequireAuthorization(Policies.RequireTechnician)
            .Produces(StatusCodes.Status204NoContent).WithName("UpdateIssueStatus");

        // Preserve the original admin assignment response for existing clients.
        group.MapPost("/{id:int}/assignments", async (int id, CreateAssignmentRequest req, ClaimsPrincipal principal,
            UserManager<ApplicationUser> users, ApplicationDbContext db) =>
        {
            var assigner = await users.GetUserAsync(principal);
            if (assigner is null) return Results.Unauthorized();
            var issue = await db.Issues.FindAsync(id);
            if (issue is null) return Results.NotFound();
            var technician = await FindTechnicianAsync(req.TechnicianId, users);
            if (technician is null) return Results.BadRequest("Invalid TechnicianId.");

            var entry = Assign(issue, technician.Id, assigner.Id);
            if (issue.Status == IssueStatus.Open) ChangeStatus(issue, IssueStatus.Assigned, assigner.Id);
            issue.Touch();
            await db.SaveChangesAsync();
            return Results.Created($"/api/issues/{id}/assignments/{entry.Id}",
                new AssignmentDto(entry.Id, id, technician.Id, IssueEndpoints.FormatUserName(technician),
                    assigner.Id, IssueEndpoints.FormatUserName(assigner), entry.AssignedAt));
        }).RequireAuthorization(Policies.RequireAdmin)
          .Produces<AssignmentDto>(StatusCodes.Status201Created).WithName("CreateIssueAssignment");
    }

    private static async Task<IResult> ManageAsync(int id, UpdateIssueManagementRequest req,
        ClaimsPrincipal principal, UserManager<ApplicationUser> users, ApplicationDbContext db)
    {
        var userId = users.GetUserId(principal);
        if (userId is null) return Results.Unauthorized();
        var issue = await db.VisibleIssues(principal).SingleOrDefaultAsync(i => i.Id == id);
        if (issue is null) return Results.NotFound();
        if (!principal.IsInRole(Roles.Admin) &&
            (issue.CurrentTechnicianId != userId || req.HasTechnicianId || req.HasAsset))
            return Results.Forbid();

        if (req.HasStatus && (req.Status is null || !Enum.IsDefined(req.Status.Value)))
            return Results.BadRequest("Invalid status.");
        if (req.Priority.HasValue && !Enum.IsDefined(req.Priority.Value))
            return Results.BadRequest("Invalid priority.");
        if (req.Asset?.Trim().Length > 200) return Results.BadRequest("Asset exceeds 200 characters.");

        if (req.HasTechnicianId && req.TechnicianId != issue.CurrentTechnicianId)
        {
            if (req.TechnicianId is null) issue.CurrentTechnicianId = null;
            else
            {
                var technician = await FindTechnicianAsync(req.TechnicianId, users);
                if (technician is null) return Results.BadRequest("Invalid TechnicianId.");
                Assign(issue, technician.Id, userId);
            }
        }
        if (req.HasPriority) issue.Priority = req.Priority;
        if (req.HasAsset) issue.Asset = req.Asset?.Trim();
        if (req.Status.HasValue) ChangeStatus(issue, req.Status.Value, userId);
        if (db.ChangeTracker.HasChanges())
        {
            issue.Touch();
            await db.SaveChangesAsync();
        }
        return Results.NoContent();
    }

    private static async Task<ApplicationUser?> FindTechnicianAsync(string id, UserManager<ApplicationUser> users)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var user = await users.FindByIdAsync(id);
        return user is not null && await users.IsInRoleAsync(user, Roles.Technician) ? user : null;
    }

    private static Assignment Assign(Issue issue, string technicianId, string assignedBy)
    {
        issue.CurrentTechnicianId = technicianId;
        var entry = new Assignment { IssueId = issue.Id, TechnicianId = technicianId, AssignedById = assignedBy,
            AssignedAt = DateTimeOffset.UtcNow };
        issue.Assignments.Add(entry);
        return entry;
    }

    internal static void ChangeStatus(Issue issue, IssueStatus status, string actor)
    {
        if (issue.Status == status) return;
        issue.StatusLogs.Add(new StatusLog { IssueId = issue.Id, OldStatus = issue.Status, NewStatus = status,
            ChangedById = actor, ChangedAt = DateTimeOffset.UtcNow });
        issue.Status = status;
    }
}
