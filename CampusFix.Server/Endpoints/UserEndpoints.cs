using System.Security.Claims;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/users").WithTags("Users");

        group.MapGet("/me", async (ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var user = await db.Users
                .Include(u => u.Department)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user is null) return Results.NotFound();

            var roles = (await userManager.GetRolesAsync(user)).ToList();
            return Results.Ok(ToDto(user, roles));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<UserProfileDto>()
        .WithName("GetMyProfile");

        group.MapPut("/me", async (UpdateMyProfileRequest req, ClaimsPrincipal principal, UserManager<ApplicationUser> userManager, ApplicationDbContext db) =>
        {
            var userId = userManager.GetUserId(principal);
            if (userId is null) return Results.Unauthorized();

            var user = await db.Users.Include(u => u.Department).FirstOrDefaultAsync(u => u.Id == userId);
            if (user is null) return Results.NotFound();

            if (req.DepartmentId is not null && !await db.Departments.AnyAsync(d => d.Id == req.DepartmentId))
                return Results.BadRequest("Invalid DepartmentId.");

            user.FirstName = req.FirstName?.Trim();
            user.LastName = req.LastName?.Trim();
            user.DisplayName = req.DisplayName?.Trim();
            user.DepartmentId = req.DepartmentId;
            await db.SaveChangesAsync();

            var deptName = user.DepartmentId is not null
                ? await db.Departments.Where(d => d.Id == user.DepartmentId).Select(d => d.Name).FirstOrDefaultAsync()
                : null;
            var roles = (await userManager.GetRolesAsync(user)).ToList();

            return Results.Ok(new UserProfileDto(
                user.Id, user.Email, user.FirstName, user.LastName, user.DisplayName,
                user.DepartmentId, deptName, roles, user.CreatedAt));
        })
        .RequireAuthorization(Policies.RequireUser)
        .Produces<UserProfileDto>()
        .WithName("UpdateMyProfile");

        group.MapGet("/", async (string? role, UserManager<ApplicationUser> userManager, ApplicationDbContext db) =>
        {
            IList<ApplicationUser> users = string.IsNullOrWhiteSpace(role)
                ? await db.Users.Include(u => u.Department).OrderBy(u => u.Email).ToListAsync()
                : await userManager.GetUsersInRoleAsync(role);

            var deptMap = await db.Departments.ToDictionaryAsync(d => d.Id, d => d.Name);
            var result = new List<UserProfileDto>(users.Count);
            foreach (var u in users)
            {
                var roles = (await userManager.GetRolesAsync(u)).ToList();
                var deptName = u.DepartmentId is not null ? deptMap.GetValueOrDefault(u.DepartmentId.Value) : null;
                result.Add(new UserProfileDto(
                    u.Id, u.Email, u.FirstName, u.LastName, u.DisplayName,
                    u.DepartmentId, deptName, roles, u.CreatedAt));
            }
            return Results.Ok(result);
        })
        .RequireAuthorization(Policies.RequireTechnician)
        .Produces<List<UserProfileDto>>()
        .WithName("GetUsers");

        group.MapPut("/{id}/role", async (string id, UpdateUserRoleRequest req, UserManager<ApplicationUser> userManager, ApplicationDbContext db) =>
        {
            if (!Roles.All.Contains(req.Role))
                return Results.BadRequest($"Role must be one of: {string.Join(", ", Roles.All)}");

            var user = await userManager.FindByIdAsync(id);
            if (user is null) return Results.NotFound();

            if (req.DepartmentId is not null && !await db.Departments.AnyAsync(d => d.Id == req.DepartmentId))
                return Results.BadRequest("Invalid DepartmentId.");

            var currentRoles = await userManager.GetRolesAsync(user);
            if (currentRoles.Count > 0)
                await userManager.RemoveFromRolesAsync(user, currentRoles);

            await userManager.AddToRoleAsync(user, req.Role);

            user.DepartmentId = req.DepartmentId;
            await userManager.UpdateAsync(user);

            var deptName = user.DepartmentId is not null
                ? await db.Departments.Where(d => d.Id == user.DepartmentId).Select(d => d.Name).FirstOrDefaultAsync()
                : null;

            return Results.Ok(new UserProfileDto(
                user.Id, user.Email, user.FirstName, user.LastName, user.DisplayName,
                user.DepartmentId, deptName, [req.Role], user.CreatedAt));
        })
        .RequireAuthorization(Policies.RequireAdmin)
        .Produces<UserProfileDto>()
        .WithName("UpdateUserRole");

        return api;
    }

    private static UserProfileDto ToDto(ApplicationUser u, IReadOnlyList<string> roles) =>
        new(u.Id, u.Email, u.FirstName, u.LastName, u.DisplayName,
            u.DepartmentId, u.Department?.Name, roles, u.CreatedAt);
}
