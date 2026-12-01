namespace CampusFix.Server.Data.Entities;

public class Location
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string BuildingCode { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    public ICollection<Issue> Issues { get; set; } = [];
}
