var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithImage("timescale/timescaledb-ha", "pg18")
    .AddDatabase("dteamdb");

var redis = builder.AddRedis("redis");

var api = builder.AddProject<Projects.Dteam_Api>("api")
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
