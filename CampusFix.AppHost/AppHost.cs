var builder = DistributedApplication.CreateBuilder(args);

var database = builder
    .AddPostgres("postgres-server")
    .WithPgAdmin()
    .AddDatabase("campusfix-dev");

var minio = builder.AddMinioContainer("minio")
    .WithDataVolume("minio-data-volume");

var server = builder.AddProject<Projects.CampusFix_Server>("server")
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