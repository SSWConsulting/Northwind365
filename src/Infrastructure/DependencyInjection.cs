using EntityFramework.Exceptions.SqlServer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Northwind.Application.Common.Interfaces;
using Northwind.Infrastructure.Files;
using Northwind.Infrastructure.Identity;
using Northwind.Infrastructure.Persistence;
using Northwind.Infrastructure.Persistence.Interceptors;
using Northwind.Infrastructure.Services;

namespace Northwind.Infrastructure;

public static class DependencyInjection
{
    public static void AddInfrastructure(this IHostApplicationBuilder builder)
    {
        builder.AddPersistence();
        builder.AddIdentity();

        var services = builder.Services;

        services.AddTransient<ICsvBuilder, CsvBuilder>();
        services.AddTransient<INotificationService, NotificationService>();

        services.AddSingleton(TimeProvider.System);
    }

    private static void AddPersistence(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;
        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringNames.Northwind);

        // Registered with AddDbContext, not Aspire's pooled AddSqlServerDbContext, so the interceptors and what
        // they depend on (current user, MediatR publisher) come from the scope that owns the context
        services.AddDbContext<NorthwindDbContext>((serviceProvider, options) =>
        {
            options.UseSqlServer(connectionString);

            // Order of the interceptors is important
            options.AddInterceptors(
                serviceProvider.GetRequiredService<EntitySaveChangesInterceptor>(),
                serviceProvider.GetRequiredService<DispatchDomainEventsInterceptor>());

            // Return strongly typed useful exceptions
            options.UseExceptionProcessor();
        });

        // Aspire's retries, health check, logging and telemetry
        builder.EnrichSqlServerDbContext<NorthwindDbContext>();

        services.AddScoped<INorthwindDbContext>(sp => sp.GetRequiredService<NorthwindDbContext>());

        services.AddScoped<EntitySaveChangesInterceptor>();
        services.AddScoped<DispatchDomainEventsInterceptor>();
    }

    private static void AddIdentity(this IHostApplicationBuilder builder)
    {
        // Same database as NorthwindDbContext
        builder.AddSqlServerDbContext<NorthwindIdentityDbContext>(ConnectionStringNames.Northwind);

        var services = builder.Services;

        services.AddScoped<IUserManager, UserManagerService>();

        services.AddAuthentication()
            .AddBearerToken(IdentityConstants.BearerScheme);

        services.AddAuthorizationBuilder();

        services.AddIdentityCore<ApplicationUser>()
            .AddEntityFrameworkStores<NorthwindIdentityDbContext>()
            .AddApiEndpoints();
    }
}
