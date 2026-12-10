using AppHost.Commands;
using Azure.Provisioning.AppService;

var builder = DistributedApplication.CreateBuilder(args);

// Configure the Azure App Service environment
builder.AddAzureAppServiceEnvironment("plan").ConfigureInfrastructure(infra =>
{
    var plan = infra.GetProvisionableResources()
        .OfType<AppServicePlan>()
        .Single();

    plan.Sku = new AppServiceSkuDescription
    {
        Name = "B1", // Basic tier, 1 core
    };
});

var sqlServer = builder
    .AddAzureSqlServer("sql")
    .RunAsContainer(container =>
    {
        // Configure SQL Server to run locally as a container
        container.WithLifetime(ContainerLifetime.Persistent);

        // Use SQL Server 2022 as the default of SQL Server 2025 doesn't work on Linux/MacOS.
        // Same image as the integration tests' SqlServerContainer, so only one image needs pulling.
        container.WithImage("mssql/server", "2022-CU14-ubuntu-22.04");

        // If desired, set SQL Server Port to a constant value
        //container.WithHostPort(1800);
    });

var db = sqlServer
    .AddDatabase("Northwind", "northwind")
    .WithDropDatabaseCommand();

// Paths are relative to this AppHost project's directory.
var migrationService = builder.AddDotnetProject("migrations", "../MigrationService/MigrationService.csproj")
    .PublishAsAzureAppServiceWebsite((_, site) =>
    {
        // Needed for hosted service to run
        site.SiteConfig.IsAlwaysOn = true;
    })
    .WithReference(db)
    .WaitFor(sqlServer);

var api = builder
    .AddDotnetProject("api", "../../src/WebUI/WebUI.csproj")
    .WithExternalHttpEndpoints()
    .WithReference(db)
    .WaitForCompletion(migrationService)
    // Dashboard links: the marketing site is at the root, the app and its API under /app (SitePaths.App in WebUI)
    .WithUrlForEndpoint("https", url => url.DisplayText = "Marketing site")
    .WithUrlForEndpoint("https", _ => new() { Url = "/app/", DisplayText = "App" })
    .WithUrlForEndpoint("https", _ => new() { Url = "/app/scalar/v1", DisplayText = "API reference" });

// Configure Application Insights and Log Analytics only if in publish mode
// When running locally, use Aspire Dashboard instead
if (builder.ExecutionContext.IsPublishMode)
{
    var logAnalytics = builder.AddAzureLogAnalyticsWorkspace("log-analytics");
    var insights = builder.AddAzureApplicationInsights("insights", logAnalytics);
    api.WithReference(insights);
    migrationService.WithReference(insights);
}

builder.Build().Run();