namespace CampusFix.Server.Data.Entities;

public class Upvote
{
    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
