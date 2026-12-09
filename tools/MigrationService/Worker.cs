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

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var activity = ActivitySource.StartActivity("Migrating database", ActivityKind.Client);

        try
        {
            var sw = Stopwatch.StartNew();
            using var scope = serviceProvider.CreateScope();
            var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();

            // Identity first, then Northwind, as the old WebUI startup did. Seeding needs both schemas.
            var identityInitializer = scope.ServiceProvider.GetRequiredService<NorthwindIdentityDbContextInitializer>();
            await identityInitializer.EnsureDatabaseAsync(stoppingToken);
            await identityInitializer.CreateSchemaAsync(true, stoppingToken);

            var initializer = scope.ServiceProvider.GetRequiredService<NorthwindDbContextInitializer>();
            await initializer.CreateSchemaAsync(true, stoppingToken);

            if (environment.IsDevelopment())
            {
                await initializer.SeedDataAsync(stoppingToken);
            }

            sw.Stop();
            logger.LogInformation("DB creation and seeding took {ElapsedTime}", sw.Elapsed);
        }
        catch (Exception ex)
        {
            activity?.AddException(ex);
            throw;
        }

        hostApplicationLifetime.StopApplication();
    }
}
