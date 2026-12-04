using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CampusFix.Server.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusFix.Server.Endpoints;

public record GenerateRecoveryCodeRequest([property: Required] string CurrentPassword);
public record RecoverPasswordRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string RecoveryCode,
    [property: Required] string NewPassword);
public record RecoveryCodeResponse(string RecoveryCode);

public static class RecoveryEndpoints
{
    private const string Provider = "CampusFixRecovery";
    private const string TokenName = "PasswordRecoveryHash";

    public static RouteGroupBuilder MapRecoveryEndpoints(this RouteGroupBuilder auth)
    {
        auth.MapPost("/recovery-code", GenerateAsync)
            .RequireAuthorization().RequireRateLimiting("recovery")
            .Produces<RecoveryCodeResponse>().Produces<string>(400).WithName("GenerateRecoveryCode");
        auth.MapPost("/recover-password", RecoverAsync)
            .RequireRateLimiting("recovery")
            .Produces<RecoveryCodeResponse>().Produces<string>(400).WithName("RecoverPasswordWithCode");
        return auth;
    }

    private static Task<IResult> GenerateAsync(GenerateRecoveryCodeRequest request,
        ClaimsPrincipal principal, UserManager<ApplicationUser> users, ApplicationDbContext db,
        HttpContext context) => db.Database.CreateExecutionStrategy().ExecuteAsync<IResult>(async () =>
    {
        context.Response.Headers.CacheControl = "no-store";
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null) return Results.Unauthorized();
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await db.Users.FromSqlInterpolated(
            $"""SELECT * FROM "AspNetUsers" WHERE "Id" = {id} FOR UPDATE""").SingleOrDefaultAsync();
        if (user is null) return Results.Unauthorized();
        if (string.IsNullOrEmpty(request.CurrentPassword) ||
            !await users.CheckPasswordAsync(user, request.CurrentPassword))
            return Results.BadRequest("Check your current password and try again.");
        var code = NewCode();
        await StoreHashAsync(db, user.Id, code);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Ok(new RecoveryCodeResponse(code));
    });

    private static Task<IResult> RecoverAsync(RecoverPasswordRequest request,
        UserManager<ApplicationUser> users, ApplicationDbContext db, HttpContext context) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync<IResult>(async () =>
    {
        context.Response.Headers.CacheControl = "no-store";
        var email = users.NormalizeEmail(request.Email?.Trim() ?? "");
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync();
        // Lock the account so reset and regeneration cannot reuse the same code concurrently.
        var user = await db.Users.FromSqlInterpolated(
            $"""SELECT * FROM "AspNetUsers" WHERE "NormalizedEmail" = {email} FOR UPDATE""").SingleOrDefaultAsync();
        var token = user is null ? null :
            await db.UserTokens.FindAsync(user.Id, Provider, TokenName);
        var normalized = Normalize(request.RecoveryCode ?? "");
        var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        var valid = normalized.Length == 64 && token?.Value is { Length: 64 } &&
            CryptographicOperations.FixedTimeEquals(supplied, Convert.FromHexString(token.Value));
        if (user is null || !valid)
            return Results.BadRequest("The email or recovery code is incorrect or the code has already been used.");
        if (string.IsNullOrEmpty(request.NewPassword))
            return Results.BadRequest("Enter a new password.");
        var resetToken = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, resetToken, request.NewPassword);
        if (!reset.Succeeded)
            return Results.ValidationProblem(reset.Errors.GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
        var code = NewCode();
        await StoreHashAsync(db, user.Id, code);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return Results.Ok(new RecoveryCodeResponse(code));
    });

    private static string NewCode()
    {
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return string.Join("-", Enumerable.Range(0, 8).Select(i => raw.Substring(i * 8, 8)));
    }

    private static string Normalize(string code) =>
        string.Concat(code.Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();

    private static async Task StoreHashAsync(ApplicationDbContext db, string id, string code)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(code))));
        var token = await db.UserTokens.FindAsync(id, Provider, TokenName);
        if (token is null)
            db.UserTokens.Add(new IdentityUserToken<string>
                { UserId = id, LoginProvider = Provider, Name = TokenName, Value = hash });
        else token.Value = hash;
    }
}


