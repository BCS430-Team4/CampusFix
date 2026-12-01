namespace CampusFix.Server.Data.Entities;

public class Comment
{
    public int Id { get; set; }

    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public required string UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public required string CommentText { get; set; }
    public string? AuthorRole { get; set; }
    public bool IsStaffOnly { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
