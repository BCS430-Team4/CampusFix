using CampusFix.Server.Auth;
using CampusFix.Server.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var db = services.GetRequiredService<ApplicationDbContext>();

        await SeedDepartmentsAsync(db);
        await SeedLocationsAsync(db);
        await SeedCategoriesAsync(db);
        await SeedDefaultAdminAsync(services);
    }

    private static async Task SeedDefaultAdminAsync(IServiceProvider services)
    {
        var config      = services.GetRequiredService<IConfiguration>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        var email     = config["Seed:AdminEmail"]    ?? "admin@campusfix.app";
        var password  = config["Seed:AdminPassword"] ?? "Admin1234!";
        var firstName = config["Seed:AdminFirstName"] ?? "Campus";
        var lastName  = config["Seed:AdminLastName"]  ?? "Admin";

        if (await userManager.FindByEmailAsync(email) is not null)
            return; // already exists — skip

        var db = services.GetRequiredService<ApplicationDbContext>();
        var generalDeptId = await db.Departments
            .Where(d => d.Name == "General")
            .Select(d => (int?)d.Id)
            .FirstOrDefaultAsync();

        var admin = new ApplicationUser
        {
            UserName     = email,
            Email        = email,
            FirstName    = firstName,
            LastName     = lastName,
            DepartmentId = generalDeptId,
            EmailConfirmed = true,
        };

        var result = await userManager.CreateAsync(admin, password);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed admin user: {errors}");
        }

        await userManager.AddToRoleAsync(admin, Roles.Admin);
    }

    private static async Task SeedDepartmentsAsync(ApplicationDbContext db)
    {
        var departments = new (string Name, string Description)[]
        {
            ("General", "General campus inquiries and uncategorized requests."),
            ("Administration", "Campus administration and executive offices."),
            ("Arts and Sciences", "School of Arts and Sciences."),
            ("Math", "Department of Mathematics."),
            ("Physics", "Department of Physics."),
            ("Engineering", "School of Engineering Technology."),
            ("Computer Science", "Department of Computer Systems and Computer Science."),
            ("Visual Communications", "Department of Visual Communications."),
            ("Dental", "Department of Dental Hygiene."),
            ("Psychology", "Department of Psychology."),
            ("Library", "Greenley Library services and facilities."),
            ("Information Technology", "Campus IT, audiovisual, and network support."),
            ("Facilities & Maintenance", "Building maintenance, electrical, plumbing, HVAC, and custodial."),
            ("Campus Safety", "University Police and campus safety.")
        };

        var existing = await db.Departments.Select(d => d.Name).ToHashSetAsync();
        var toAdd = departments
            .Where(d => !existing.Contains(d.Name))
            .Select(d => new Department { Name = d.Name, Description = d.Description })
            .ToList();

        if (toAdd.Count > 0)
        {
            db.Departments.AddRange(toAdd);
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedLocationsAsync(ApplicationDbContext db)
    {
        // Farmingdale State College campus buildings
        var locations = new (string Name, string Code, decimal Lat, decimal Lon)[]
        {
            ("Horton Hall", "HORT", 40.751800m, -73.429200m),
            ("Lupton Hall", "LUPT", 40.750924m, -73.431257m),
            ("Whitman Hall", "WHIT", 40.752400m, -73.429800m),
            ("Gleeson Hall", "GLEE", 40.753014m, -73.428614m),
            ("Greenley Hall", "GREE", 40.751500m, -73.428200m),
            ("Hale Hall", "HALE", 40.752900m, -73.427500m),
            ("Nold Hall", "NOLD", 40.748869m, -73.431546m),
            ("Roosevelt Hall", "ROOS", 40.750543m, -73.429712m),
            ("Colleran Hall", "COLL", 40.753400m, -73.430400m)
        };

        var existing = await db.Locations.Select(l => l.Name).ToHashSetAsync();
        var toAdd = locations
            .Where(l => !existing.Contains(l.Name))
            .Select(l => new Location
            {
                Name = l.Name,
                BuildingCode = l.Code,
                Latitude = l.Lat,
                Longitude = l.Lon
            })
            .ToList();

        if (toAdd.Count > 0)
        {
            db.Locations.AddRange(toAdd);
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedCategoriesAsync(ApplicationDbContext db)
    {
        var deptByName = await db.Departments.ToDictionaryAsync(d => d.Name, d => d.Id);
        var generalId = deptByName["General"];
        var itId = deptByName.GetValueOrDefault("Information Technology", generalId);
        var facilitiesId = deptByName.GetValueOrDefault("Facilities & Maintenance", generalId);
        var safetyId = deptByName.GetValueOrDefault("Campus Safety", generalId);

        var categories = new (string Name, string Description, int DeptId)[]
        {
            ("IT / Tech", "Projectors, Wi-Fi, classroom computers, and AV equipment.", itId),
            ("Electrical", "Lighting, outlets, switches, and power issues.", facilitiesId),
            ("Plumbing", "Leaks, sinks, restrooms, and water fountains.", facilitiesId),
            ("HVAC", "Heating, cooling, ventilation, and thermostat issues.", facilitiesId),
            ("Furniture", "Desks, chairs, doors, locks, and fixtures.", facilitiesId),
            ("Cleaning", "Spills, trash, and custodial requests.", facilitiesId),
            ("Safety", "Hazards, emergency lighting, and security concerns.", safetyId),
            ("Other", "General issues not covered by other categories.", generalId)
        };

        var existing = await db.Categories.Select(c => c.Name).ToHashSetAsync();
        var toAdd = categories
            .Where(c => !existing.Contains(c.Name))
            .Select(c => new Category
            {
                Name = c.Name,
                Description = c.Description,
                DefaultDepartmentId = c.DeptId
            })
            .ToList();

        if (toAdd.Count > 0)
        {
            db.Categories.AddRange(toAdd);
            await db.SaveChangesAsync();
        }
    }
}
