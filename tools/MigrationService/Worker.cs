using MigrationService.Initializers;
using System.Diagnostics;

namespace MigrationService;

public class Worker(
    IServiceProvider serviceProvider,
    IHostApplicationLifetime hostApplicationLifetime,
    ILogger<Worker> logger) : BackgroundService
{
    public const string ActivitySourceName = "Migrations";
    private static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    /// <summary>
    /// Seeds the demo data when true. Unset: seeds only in Development (local runs through the Aspire AppHost).
    /// </summary>
    public const string SeedEnabledKey = "Seed:Enabled";

    /// <summary>
    /// Creates the database when it is missing. Unset: true. Set it to false where the database is provisioned
    /// separately (Azure), so an identity that is a server admin never creates one at the server's default SKU.
    /// </summary>
    public const string CreateIfMissingKey = "Database:CreateIfMissing";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var activity = ActivitySource.StartActivity("Migrating database", ActivityKind.Client);

        // Failed until proven otherwise: docker/entrypoint.sh starts the web app only when this process exits 0, and a
        // cancelled run (SIGTERM, or a shutdown that times out waiting for this method) otherwise stops the host normally
        Environment.ExitCode = 1;

        try
        {
            var sw = Stopwatch.StartNew();
            using var scope = serviceProvider.CreateScope();
            var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();
            var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

            var seed = configuration.GetValue<bool?>(SeedEnabledKey) ?? environment.IsDevelopment();
            var createIfMissing = configuration.GetValue<bool?>(CreateIfMissingKey) ?? true;

            // Identity first, then Northwind, as the old WebUI startup did. Seeding needs both schemas.
            var identityInitializer = scope.ServiceProvider.GetRequiredService<NorthwindIdentityDbContextInitializer>();
            if (createIfMissing)
            {
                await identityInitializer.EnsureDatabaseAsync(stoppingToken);
            }
            else if (!await identityInitializer.ExistsAsync(stoppingToken))
            {
                // MigrateAsync creates a missing database itself, so stop before it runs
                throw new InvalidOperationException(
                    $"The database does not exist and '{CreateIfMissingKey}' is false, so it is not created. " +
                    "Create the database first, or check the database name in the connection string.");
            }

            await identityInitializer.CreateSchemaAsync(true, stoppingToken);

            var initializer = scope.ServiceProvider.GetRequiredService<NorthwindDbContextInitializer>();
            await initializer.CreateSchemaAsync(true, stoppingToken);

            if (seed)
            {
                await initializer.SeedDataAsync(stoppingToken);
            }

            sw.Stop();
            logger.LogInformation("DB creation and seeding took {ElapsedTime}", sw.Elapsed);
            Environment.ExitCode = 0;
        }
        catch (Exception ex)
        {
            activity?.AddException(ex);
            throw;
        }

        hostApplicationLifetime.StopApplication();
    }
}
