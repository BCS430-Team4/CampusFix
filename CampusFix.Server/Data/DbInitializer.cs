using CampusFix.Server.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        // Reference data is installed by the migration before historic tickets are imported.
        // Serialize Identity bootstrap across replicas and commit the new admin and role together.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync("""LOCK TABLE "AspNetRoles" IN SHARE ROW EXCLUSIVE MODE""");
            foreach (var role in Roles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                    EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(role)), $"create {role} role");
            }

            await SeedAdminAsync(services, db);
            await transaction.CommitAsync();
        });
    }

    private static async Task SeedAdminAsync(IServiceProvider services, ApplicationDbContext db)
    {
        var config = services.GetRequiredService<IConfiguration>();
        var email = config["Seed:AdminEmail"]?.Trim();
        var password = config["Seed:AdminPassword"];

        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
            return;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set both Seed:AdminEmail and Seed:AdminPassword to provision an administrator.");

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await users.IsInRoleAsync(existing, Roles.Admin))
                throw new InvalidOperationException("The configured seed email belongs to an existing non-admin account. Choose a new admin email.");
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = config["Seed:AdminFirstName"] ?? "Campus",
            LastName = config["Seed:AdminLastName"] ?? "Admin",
            DepartmentId = await db.Departments.Where(d => d.Name == "General").Select(d => (int?)d.Id).SingleOrDefaultAsync()
        };

        EnsureSucceeded(await users.CreateAsync(admin, password), "create seed admin");
        EnsureSucceeded(await users.AddToRoleAsync(admin, Roles.Admin), "assign seed admin role");
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Failed to {operation}: {string.Join(", ", result.Errors.Select(error => error.Description))}");
    }
}
