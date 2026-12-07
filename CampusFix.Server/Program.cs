using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using System.Text.Json.Serialization;
using CampusFix.Server;
using CampusFix.Server.Auth;
using CampusFix.Server.Data;
using CampusFix.Server.Endpoints;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Minio;
using Minio.DataModel.Args;

var builder = WebApplication.CreateBuilder(args);

var isExportOpenApi = args.Contains("--export-openapi");
if (isExportOpenApi)
{
    builder.Configuration["ConnectionStrings:campusfix-dev"] ??= "Host=localhost;Database=campusfix-dev";
    builder.Configuration["ConnectionStrings:minio"] ??= "Endpoint=http://localhost:9000;AccessKey=minio;SecretKey=minio123";
}

// Add service defaults & Aspire client integrations.
builder.AddServiceDefaults();

// PostgreSQL + EF Core wired from Aspire connection string.
builder.AddNpgsqlDbContext<ApplicationDbContext>("campusfix-dev");

// ASP.NET Identity backed by EF Core + cookie/bearer auth + roles.
builder.Services.AddIdentityApiEndpoints<ApplicationUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Register the MinIO client wired up from Aspire connection string.
builder.AddMinioClient("minio");

// Add services to the container.
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.RequireUser, policy =>
        policy.RequireAuthenticatedUser())
    .AddPolicy(Policies.RequireTechnician, policy =>
        policy.RequireRole(Roles.Technician, Roles.Admin))
    .AddPolicy(Policies.RequireAdmin, policy =>
        policy.RequireRole(Roles.Admin));

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.Zero);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Traefik connects over the Docker bridge network with a dynamic container IP.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    Directory.CreateDirectory(dataProtectionKeysPath);
    builder.Services.AddDataProtection()
        .SetApplicationName("CampusFix")
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
}
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("recovery", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));
});

var app = builder.Build();

if (!isExportOpenApi)
{
    // Apply EF migrations and seed initial data automatically on startup.
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync();
            await DbInitializer.SeedAsync(scope.ServiceProvider);
        }
    }

    // Ensure the default S3 bucket exists on every startup.
    await using (var scope = app.Services.CreateAsyncScope())
    {
        var minio = scope.ServiceProvider.GetRequiredService<IMinioClient>();
        var exists = await minio.BucketExistsAsync(new BucketExistsArgs().WithBucket(UploadEndpoints.DefaultBucket));
        if (!exists)
            await minio.MakeBucketAsync(new MakeBucketArgs().WithBucket(UploadEndpoints.DefaultBucket));
    }
}

// Configure the HTTP request pipeline.
app.UseForwardedHeaders();
app.UseExceptionHandler();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment() || isExportOpenApi)
    app.MapOpenApi();

var api = app.MapGroup("/api");

// Identity endpoints: /api/auth/register, /api/auth/login, /api/auth/refresh, etc.
var auth = api.MapGroup("/auth").WithTags("Auth");
auth.MapIdentityApi<ApplicationUser>();
auth.MapRecoveryEndpoints();
auth.MapPost("/logout", async (SignInManager<ApplicationUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.NoContent();
})
    .RequireAuthorization()
    .WithName("Logout");

api.MapReferenceEndpoints()
   .MapUserEndpoints()
   .MapIssueEndpoints()
   .MapUploadEndpoints();

app.MapDefaultEndpoints();

app.UseFileServer();
app.MapFallback("/api/{**path}", () => Results.NotFound()).ExcludeFromDescription();
app.MapFallbackToFile("index.html");

if (isExportOpenApi)
{
    app.Urls.Clear();
    app.Urls.Add("http://127.0.0.1:0");
    await app.StartAsync();
    var address = app.Urls.First();
    using var http = new HttpClient();
    var json = await http.GetStringAsync($"{address}/openapi/v1.json");
    await File.WriteAllTextAsync(Path.Combine(app.Environment.ContentRootPath, "openapi.json"), json);
    await app.StopAsync();
    return;
}

app.Run();
