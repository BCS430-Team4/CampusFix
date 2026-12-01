using System.Security.Claims;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

internal static class IssueAccess
{
    // The campus map shares report details and attached images with signed-in students.
    internal static IQueryable<Issue> ReadableCampusReports(this ApplicationDbContext db, ClaimsPrincipal principal) =>
        principal.Identity?.IsAuthenticated == true && AuthorRole(principal) == Roles.User
            ? db.Issues : db.VisibleIssues(principal);

    internal static IQueryable<Issue> VisibleIssues(this ApplicationDbContext db, ClaimsPrincipal principal)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return db.Issues.Where(_ => false);
        if (principal.IsInRole(Roles.Admin)) return db.Issues;
        if (principal.IsInRole(Roles.Technician))
            return db.Issues.Where(i => i.CurrentTechnicianId == userId ||
                (i.CurrentTechnicianId == null && i.Status == IssueStatus.Open));
        return db.Issues.Where(i => i.ReporterId == userId);
    }

    internal static bool CanContribute(this Issue issue, ClaimsPrincipal principal) =>
        principal.IsInRole(Roles.Admin) ||
        (principal.IsInRole(Roles.Technician)
            ? issue.CurrentTechnicianId == principal.FindFirstValue(ClaimTypes.NameIdentifier)
            : issue.ReporterId == principal.FindFirstValue(ClaimTypes.NameIdentifier));

    internal static string AuthorRole(ClaimsPrincipal principal) =>
        principal.IsInRole(Roles.Admin) ? Roles.Admin :
        principal.IsInRole(Roles.Technician) ? Roles.Technician : Roles.User;

    // PostgreSQL stores microseconds. Every related write must advance the version,
    // even when two requests arrive in the same clock tick.
    internal static void Touch(this Issue issue)
    {
        var now = DateTimeOffset.UtcNow;
        issue.UpdatedAt = now > issue.UpdatedAt.AddTicks(10) ? now : issue.UpdatedAt.AddTicks(10);
    }

    internal static async ValueTask<object?> GuardResponse(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        context.HttpContext.Response.Headers.CacheControl = "private, no-store";
        try
        {
            return await next(context);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Conflict("The issue changed. Refresh and retry.");
        }
    }
}
