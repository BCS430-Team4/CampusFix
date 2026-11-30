using CampusFix.Server.Data.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Issue> Issues => Set<Issue>();
    public DbSet<IssuePhoto> IssuePhotos => Set<IssuePhoto>();
    public DbSet<Upvote> Upvotes => Set<Upvote>();
    public DbSet<Comment> Comments => Set<Comment>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<StatusLog> StatusLogs => Set<StatusLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Department>(entity =>
        {
            entity.HasIndex(d => d.Name).IsUnique();
            entity.Property(d => d.Name).HasMaxLength(150);
        });

        builder.Entity<Location>(entity =>
        {
            entity.HasIndex(l => l.Name).IsUnique();
            entity.Property(l => l.Name).HasMaxLength(150);
            entity.Property(l => l.BuildingCode).HasMaxLength(20);
            entity.Property(l => l.Latitude).HasPrecision(9, 6);
            entity.Property(l => l.Longitude).HasPrecision(9, 6);
        });

        builder.Entity<Category>(entity =>
        {
            entity.HasIndex(c => c.Name).IsUnique();
            entity.Property(c => c.Name).HasMaxLength(150);

            entity.HasOne(c => c.DefaultDepartment)
                .WithMany(d => d.Categories)
                .HasForeignKey(c => c.DefaultDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FirstName).HasMaxLength(100);
            entity.Property(u => u.LastName).HasMaxLength(100);

            entity.HasOne(u => u.Department)
                .WithMany(d => d.Users)
                .HasForeignKey(u => u.DepartmentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Issue>(entity =>
        {
            entity.Property(i => i.Title).HasMaxLength(250);
            entity.Property(i => i.PhotoUrl).HasMaxLength(500);
            entity.Property(i => i.SpecificLocationDetails).HasMaxLength(250);
            entity.Property(i => i.Asset).HasMaxLength(200);
            entity.Property(i => i.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(i => i.Priority).HasConversion<string>().HasMaxLength(30);

            entity.HasOne(i => i.Reporter)
                .WithMany(u => u.ReportedIssues)
                .HasForeignKey(i => i.ReporterId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Category)
                .WithMany(c => c.Issues)
                .HasForeignKey(i => i.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Location)
                .WithMany(l => l.Issues)
                .HasForeignKey(i => i.LocationId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<IssuePhoto>(entity =>
        {
            entity.Property(p => p.ObjectKey).HasMaxLength(500);
            entity.Property(p => p.ContentType).HasMaxLength(100);

            entity.HasOne(p => p.Issue)
                .WithMany(i => i.Photos)
                .HasForeignKey(p => p.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Upvote>(entity =>
        {
            entity.HasKey(u => new { u.UserId, u.IssueId });

            entity.HasOne(u => u.User)
                .WithMany(user => user.Upvotes)
                .HasForeignKey(u => u.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(u => u.Issue)
                .WithMany(i => i.Upvotes)
                .HasForeignKey(u => u.IssueId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Comment>(entity =>
        {
            entity.HasOne(c => c.Issue)
                .WithMany(i => i.Comments)
                .HasForeignKey(c => c.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(c => c.User)
                .WithMany(u => u.Comments)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Assignment>(entity =>
        {
            entity.HasOne(a => a.Issue)
                .WithMany(i => i.Assignments)
                .HasForeignKey(a => a.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Technician)
                .WithMany(u => u.TechnicianAssignments)
                .HasForeignKey(a => a.TechnicianId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.AssignedBy)
                .WithMany(u => u.AssignedByMe)
                .HasForeignKey(a => a.AssignedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StatusLog>(entity =>
        {
            entity.Property(s => s.OldStatus).HasConversion<string>().HasMaxLength(30);
            entity.Property(s => s.NewStatus).HasConversion<string>().HasMaxLength(30);

            entity.HasOne(s => s.Issue)
                .WithMany(i => i.StatusLogs)
                .HasForeignKey(s => s.IssueId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(s => s.ChangedBy)
                .WithMany(u => u.StatusChanges)
                .HasForeignKey(s => s.ChangedById)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
