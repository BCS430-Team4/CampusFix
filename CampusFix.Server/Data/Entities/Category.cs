namespace CampusFix.Server.Data.Entities;

public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }

    public int DefaultDepartmentId { get; set; }
    public Department DefaultDepartment { get; set; } = null!;

    public ICollection<Issue> Issues { get; set; } = [];
}
