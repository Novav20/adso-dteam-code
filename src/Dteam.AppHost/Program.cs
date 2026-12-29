IDistributedApplicationBuilder builder = DistributedApplication.CreateBuilder(args);

IResourceBuilder<PostgresDatabaseResource> postgres = builder.AddPostgres("postgres")
    .WithImage("timescale/timescaledb-ha", "pg18")
    .AddDatabase("dteamdb");

IResourceBuilder<RedisResource> redis = builder.AddRedis("redis");

IResourceBuilder<ProjectResource> api = builder.AddProject<Projects.Dteam_Api>("api")
    .WithHttpHealthCheck("/health")
    .WithReference(postgres)
    .WithReference(redis)
    .WaitFor(postgres)
    .WaitFor(redis);

builder.AddProject<Projects.Dteam_Web>("web")
    .WithExternalHttpEndpoints()
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
