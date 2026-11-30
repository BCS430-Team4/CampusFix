var builder = DistributedApplication.CreateBuilder(args);

var database = builder
    .AddPostgres("postgres-server")
    .WithDataVolume("postgres")
    .WithPgAdmin()
    .AddDatabase("campusfix-dev");

var minio = builder.AddMinioContainer("minio")
    .WithImage("pgsty/silo")
    .WithDataVolume("minio-data-volume");

var server = builder.AddDotnetProject("server","../CampusFix.Server")
    .WithHttpHealthCheck("/health")
    .WithReference(database)
    .WithReference(minio)
    .WaitFor(database)
    .WaitFor(minio)
    .WithExternalHttpEndpoints()
    // Default admin account seeded on first run — override in appsettings or .env for prod
    .WithEnvironment("Seed__AdminEmail",     "admin@campusfix.app")
    .WithEnvironment("Seed__AdminPassword",  "Admin1234!")
    .WithEnvironment("Seed__AdminFirstName", "Campus")
    .WithEnvironment("Seed__AdminLastName",  "Admin");

var frontend = builder.AddViteApp("frontend", "../frontend")
    .WithReference(server)
    .WithEnvironment("VITE_BROWSER", "true")
    .WaitFor(server);

server.PublishWithContainerFiles(frontend, "wwwroot");

builder.Build().Run();