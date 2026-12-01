namespace CampusFix.Server.Data.Entities;

public class IssuePhoto
{
    public int Id { get; set; }

    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public required string ObjectKey { get; set; }
    public required string ContentType { get; set; }
    public string? FileName { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
