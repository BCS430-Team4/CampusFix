namespace CampusFix.Server.Data.Entities;

public class Assignment
{
    public int Id { get; set; }

    public int IssueId { get; set; }
    public Issue Issue { get; set; } = null!;

    public required string TechnicianId { get; set; }
    public ApplicationUser Technician { get; set; } = null!;

    public required string AssignedById { get; set; }
    public ApplicationUser AssignedBy { get; set; } = null!;

    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
}
