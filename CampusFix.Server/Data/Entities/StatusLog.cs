namespace CampusFix.Server.Data.Entities;

public class StatusLog
{
    public int Id { get; set; }

    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public required string ChangedById { get; set; }
    public ApplicationUser ChangedBy { get; set; } = null!;

    public IssueStatus OldStatus { get; set; }
    public IssueStatus NewStatus { get; set; }
    public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;
}
