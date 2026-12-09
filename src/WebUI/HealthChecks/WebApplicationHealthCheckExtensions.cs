using System.Reflection;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Northwind.Infrastructure;
using Northwind.Infrastructure.Persistence;
using Northwind.WebUI.HealthChecks.EntityFrameworkDbContextHealthCheck;

namespace Northwind.WebUI.HealthChecks;

public static class WebApplicationHealthCheckExtensions
{
    // Entry assembly when 'Microsoft.Extensions.ApiDescription.Server' starts the app at build time to
    // generate the OpenAPI document. No database is configured in that case.
    private const string BuildTimeDocumentGenerator = "GetDocument.Insider";

    public static WebApplication UseHealthChecks(this WebApplication app)
    {
        // Basic Healthy/Degraded/Unhealthy result
        app.UseHealthChecks("/health");

        // Detailed report about each check. It includes check descriptions and exception messages, so it is
        // only available in Development. To expose it elsewhere, map it as an endpoint behind an authorization policy.
        if (app.Environment.IsDevelopment())
        {
            app.UseHealthChecks("/health-report",
                new HealthCheckOptions
                {
                    Predicate = _ => true,
                    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                });
        }

        return app;
    }

    public static void AddHealthChecks(this IServiceCollection services, IConfiguration config)
    {
        // Same connection name the DbContexts register with, so both checks probe the database the app actually uses
        var connectionString = config.GetConnectionString(ConnectionStringNames.Northwind);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            // Tools that start the app without a database: the build-time OpenAPI generator, and 'dotnet ef',
            // which builds the host only to create the DbContexts. Skip the health checks for them.
            if (Assembly.GetEntryAssembly()?.GetName().Name == BuildTimeDocumentGenerator || EF.IsDesignTime)
                return;

            throw new InvalidOperationException(
                $"Connection string 'ConnectionStrings:{ConnectionStringNames.Northwind}' is missing. " +
                "Run the app through the Aspire AppHost, or set it in configuration.");
        }

        services.AddHealthChecks()
            // Check 1: Check the SQL Server Connectivity (no EF, no DBContext, hardly anything to go wrong)
            .AddSqlServer(
                name: "SQL Server",
                connectionString: connectionString,
                healthQuery: $"-- SqlServerHealthCheck{Environment.NewLine}SELECT 123;",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["db", "sql", "sqlserver"])

            // Check 2: Check the Entity Framework DbContext (requires the DbContext Options, DI, Interceptors, Configurations, etc. to all be correct), and
            // then run a sample query to test important data
            // Note: Add TagWith("HealthCheck") to show up in SQL Profiling tools (usually as the opening comment) so that you know that the constant DB Queries are
            // for the health check of the current application and not something strange/unidentified.
            .AddEntityFrameworkDbContextCheck<NorthwindDbContext>(
                name: "Entity Framework DbContext",
                tags: ["db", "dbContext", "sql"],
                testQuery: async (ctx, ct) =>
                {
                    _ = await ctx
                        .Categories
                        // allows you to understand why you might see constant db queries in sql profile
                        .TagWith("HealthCheck")
                        .FirstOrDefaultAsync(ct);

                    return new DbHealthCheckResult("Database Context is healthy");
                });
    }
}
