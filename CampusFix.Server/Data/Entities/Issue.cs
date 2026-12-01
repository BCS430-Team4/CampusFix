using System.ComponentModel.DataAnnotations;

namespace CampusFix.Server.Data.Entities;

public enum IssueStatus
{
    Open,
    Assigned,
    InProgress,
    Resolved,
    Closed
}

public enum IssuePriority
{
    Low,
    Medium,
    High,
    Critical
}

public class Issue
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public string? PhotoUrl { get; set; }
    [ConcurrencyCheck]
    public IssueStatus Status { get; set; } = IssueStatus.Open;
    public IssuePriority? Priority { get; set; }

    public required string ReporterId { get; set; }
    public ApplicationUser Reporter { get; set; } = null!;

    [ConcurrencyCheck]
    public string? CurrentTechnicianId { get; set; }
    public ApplicationUser? CurrentTechnician { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public int? LocationId { get; set; }
    public Location? Location { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    public string? SpecificLocationDetails { get; set; }
    public string? Asset { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    [ConcurrencyCheck]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<IssuePhoto> Photos { get; set; } = [];
    public ICollection<Upvote> Upvotes { get; set; } = [];
    public ICollection<Comment> Comments { get; set; } = [];
    public ICollection<Assignment> Assignments { get; set; } = [];
    public ICollection<StatusLog> StatusLogs { get; set; } = [];
}
