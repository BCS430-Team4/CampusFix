namespace CampusFix.Server.Data.Entities;

public class Department
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }

    public ICollection<ApplicationUser> Users { get; set; } = [];
    public ICollection<Category> Categories { get; set; } = [];
}
