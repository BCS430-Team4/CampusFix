using CampusFix.Server.Data.Entities;
using Microsoft.AspNetCore.Identity;

namespace CampusFix.Server.Data;

/// <summary>
/// Extended Identity user for CampusFix.
/// </summary>
public class ApplicationUser : IdentityUser
{
    public string? DisplayName { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Issue> ReportedIssues { get; set; } = [];
    public ICollection<Upvote> Upvotes { get; set; } = [];
    public ICollection<Comment> Comments { get; set; } = [];
    public ICollection<Assignment> TechnicianAssignments { get; set; } = [];
    public ICollection<Assignment> AssignedByMe { get; set; } = [];
    public ICollection<StatusLog> StatusChanges { get; set; } = [];
}
