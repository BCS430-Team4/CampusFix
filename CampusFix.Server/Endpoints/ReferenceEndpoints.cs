using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

public static class ReferenceEndpoints
{
    public static RouteGroupBuilder MapReferenceEndpoints(this RouteGroupBuilder api)
    {
        MapDepartments(api);
        MapLocations(api);
        MapCategories(api);
        return api;
    }

    private static void MapDepartments(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/departments").WithTags("Departments");

        group.MapGet("/", async (ApplicationDbContext db) =>
            await db.Departments
                .OrderBy(d => d.Name)
                .Select(d => new DepartmentDto(d.Id, d.Name, d.Description))
                .ToListAsync())
            .RequireAuthorization(Policies.RequireUser)
            .WithName("GetDepartments");

        group.MapGet("/{id:int}", async (int id, ApplicationDbContext db) =>
            await db.Departments
                .Where(d => d.Id == id)
                .Select(d => new DepartmentDto(d.Id, d.Name, d.Description))
                .FirstOrDefaultAsync() is { } dept
                ? Results.Ok(dept)
                : Results.NotFound())
            .RequireAuthorization(Policies.RequireUser)
            .WithName("GetDepartment");

        group.MapPost("/", async (CreateDepartmentRequest req, ApplicationDbContext db) =>
        {
            var dept = new Department { Name = req.Name.Trim(), Description = req.Description };
            db.Departments.Add(dept);
            await db.SaveChangesAsync();
            return Results.Created($"/api/departments/{dept.Id}", new DepartmentDto(dept.Id, dept.Name, dept.Description));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("CreateDepartment");

        group.MapPut("/{id:int}", async (int id, UpdateDepartmentRequest req, ApplicationDbContext db) =>
        {
            var dept = await db.Departments.FindAsync(id);
            if (dept is null) return Results.NotFound();

            dept.Name = req.Name.Trim();
            dept.Description = req.Description;
            await db.SaveChangesAsync();
            return Results.Ok(new DepartmentDto(dept.Id, dept.Name, dept.Description));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("UpdateDepartment");

        group.MapDelete("/{id:int}", async (int id, ApplicationDbContext db) =>
        {
            var dept = await db.Departments.FindAsync(id);
            if (dept is null) return Results.NotFound();

            db.Departments.Remove(dept);
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("DeleteDepartment");
    }

    private static void MapLocations(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/locations").WithTags("Locations");

        group.MapGet("/", async (ApplicationDbContext db) =>
            await db.Locations
                .OrderBy(l => l.Name)
                .Select(l => new LocationDto(l.Id, l.Name, l.BuildingCode, l.Latitude, l.Longitude))
                .ToListAsync())
            .RequireAuthorization(Policies.RequireUser)
            .WithName("GetLocations");

        group.MapGet("/{id:int}", async (int id, ApplicationDbContext db) =>
            await db.Locations
                .Where(l => l.Id == id)
                .Select(l => new LocationDto(l.Id, l.Name, l.BuildingCode, l.Latitude, l.Longitude))
                .FirstOrDefaultAsync() is { } loc
                ? Results.Ok(loc)
                : Results.NotFound())
            .RequireAuthorization(Policies.RequireUser)
            .WithName("GetLocation");

        group.MapPost("/", async (CreateLocationRequest req, ApplicationDbContext db) =>
        {
            var loc = new Location
            {
                Name = req.Name.Trim(),
                BuildingCode = req.BuildingCode.Trim(),
                Latitude = req.Latitude,
                Longitude = req.Longitude
            };
            db.Locations.Add(loc);
            await db.SaveChangesAsync();
            return Results.Created($"/api/locations/{loc.Id}", new LocationDto(loc.Id, loc.Name, loc.BuildingCode, loc.Latitude, loc.Longitude));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("CreateLocation");

        group.MapPut("/{id:int}", async (int id, UpdateLocationRequest req, ApplicationDbContext db) =>
        {
            var loc = await db.Locations.FindAsync(id);
            if (loc is null) return Results.NotFound();

            loc.Name = req.Name.Trim();
            loc.BuildingCode = req.BuildingCode.Trim();
            loc.Latitude = req.Latitude;
            loc.Longitude = req.Longitude;
            await db.SaveChangesAsync();
            return Results.Ok(new LocationDto(loc.Id, loc.Name, loc.BuildingCode, loc.Latitude, loc.Longitude));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("UpdateLocation");

        group.MapDelete("/{id:int}", async (int id, ApplicationDbContext db) =>
        {
            var loc = await db.Locations.FindAsync(id);
            if (loc is null) return Results.NotFound();

            db.Locations.Remove(loc);
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("DeleteLocation");
    }

    private static void MapCategories(RouteGroupBuilder api)
    {
        var group = api.MapGroup("/categories").WithTags("Categories");

        group.MapGet("/", async (ApplicationDbContext db) =>
            await db.Categories
                .Include(c => c.DefaultDepartment)
                .OrderBy(c => c.Name)
                .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.DefaultDepartmentId, c.DefaultDepartment.Name))
                .ToListAsync())
            .RequireAuthorization(Policies.RequireUser)
            .WithName("GetCategories");

        group.MapGet("/{id:int}", async (int id, ApplicationDbContext db) =>
            await db.Categories
                .Include(c => c.DefaultDepartment)
                .Where(c => c.Id == id)
                .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.DefaultDepartmentId, c.DefaultDepartment.Name))
                .FirstOrDefaultAsync() is { } cat
                ? Results.Ok(cat)
                : Results.NotFound())
            .RequireAuthorization(Policies.RequireUser)
            .WithName("GetCategory");

        group.MapPost("/", async (CreateCategoryRequest req, ApplicationDbContext db) =>
        {
            var dept = await db.Departments.FindAsync(req.DefaultDepartmentId);
            if (dept is null) return Results.BadRequest("Invalid DefaultDepartmentId.");

            var cat = new Category
            {
                Name = req.Name.Trim(),
                Description = req.Description,
                DefaultDepartmentId = req.DefaultDepartmentId
            };
            db.Categories.Add(cat);
            await db.SaveChangesAsync();
            return Results.Created($"/api/categories/{cat.Id}", new CategoryDto(cat.Id, cat.Name, cat.Description, cat.DefaultDepartmentId, dept.Name));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("CreateCategory");

        group.MapPut("/{id:int}", async (int id, UpdateCategoryRequest req, ApplicationDbContext db) =>
        {
            var cat = await db.Categories.FindAsync(id);
            if (cat is null) return Results.NotFound();

            var dept = await db.Departments.FindAsync(req.DefaultDepartmentId);
            if (dept is null) return Results.BadRequest("Invalid DefaultDepartmentId.");

            cat.Name = req.Name.Trim();
            cat.Description = req.Description;
            cat.DefaultDepartmentId = req.DefaultDepartmentId;
            await db.SaveChangesAsync();
            return Results.Ok(new CategoryDto(cat.Id, cat.Name, cat.Description, cat.DefaultDepartmentId, dept.Name));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("UpdateCategory");

        group.MapDelete("/{id:int}", async (int id, ApplicationDbContext db) =>
        {
            var cat = await db.Categories.FindAsync(id);
            if (cat is null) return Results.NotFound();

            db.Categories.Remove(cat);
            await db.SaveChangesAsync();
            return Results.NoContent();
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .WithName("DeleteCategory");
    }
}
