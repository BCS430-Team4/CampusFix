var builder = DistributedApplication.CreateBuilder(args);

var database = builder
    .AddPostgres("postgres-server")
    .WithDataVolume(builder.Configuration["Postgres:Volume"] ?? "campusfix-postgres-data")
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
    .WithExternalHttpEndpoints();

var frontend = builder.AddViteApp("frontend", "../frontend")
    .WithReference(server)
    .WithEnvironment("VITE_BROWSER", "true")
    .WaitFor(server);

server.PublishWithContainerFiles(frontend, "wwwroot");

builder.Build().Run();
