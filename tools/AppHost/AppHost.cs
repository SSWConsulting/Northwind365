using AppHost.Commands;

// Local orchestration only. Azure is deployed from the container image and Bicep in infra/, not from this AppHost.
var builder = DistributedApplication.CreateBuilder(args);

// SQL Server runs locally as a container that outlives the AppHost, so its data survives restarts
var sqlServer = builder
    .AddSqlServer("sql")
    .WithLifetime(ContainerLifetime.Persistent)
    // Use SQL Server 2022 as the default of SQL Server 2025 doesn't work on Linux/MacOS.
    // Same image as the integration tests' SqlServerContainer, so only one image needs pulling.
    .WithImage("mssql/server", "2022-CU14-ubuntu-22.04");

// If desired, set SQL Server Port to a constant value: AddSqlServer("sql", port: 1800)

var db = sqlServer
    .AddDatabase("Northwind", "northwind")
    .WithDropDatabaseCommand();

// Paths are relative to this AppHost project's directory.
var migrationService = builder.AddDotnetProject("migrations", "../MigrationService/MigrationService.csproj")
    .WithReference(db)
    .WaitFor(sqlServer);

builder
    .AddDotnetProject("api", "../../src/WebUI/WebUI.csproj")
    .WithExternalHttpEndpoints()
    .WithReference(db)
    .WaitForCompletion(migrationService)
    // Dashboard links: the marketing site is at the root, the app and its API under /app (SitePaths.App in WebUI)
    .WithUrlForEndpoint("https", url => url.DisplayText = "Marketing site")
    .WithUrlForEndpoint("https", _ => new() { Url = "/app/", DisplayText = "App" })
    .WithUrlForEndpoint("https", _ => new() { Url = "/app/scalar/v1", DisplayText = "API reference" });

builder.Build().Run();