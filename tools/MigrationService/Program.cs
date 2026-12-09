using MigrationService;
using Microsoft.EntityFrameworkCore;
using MigrationService.Initializers;
using Northwind.Application.Common.Interfaces;
using Northwind.Infrastructure;
using Northwind.Infrastructure.Identity;
using Northwind.Infrastructure.Persistence;
using Northwind.Infrastructure.Persistence.Interceptors;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddHostedService<Worker>();

builder.Services
    .AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(Worker.ActivitySourceName));

builder.Services.AddScoped<NorthwindIdentityDbContextInitializer>();
builder.Services.AddScoped<NorthwindDbContextInitializer>();
builder.Services.AddScoped<EntitySaveChangesInterceptor>();
builder.Services.AddScoped<ICurrentUserService, MigrationUserService>();
builder.Services.AddSingleton(TimeProvider.System);

// Both contexts share the Northwind database (and its __EFMigrationsHistory table)
var connectionString = builder.Configuration.GetConnectionString(ConnectionStringNames.Northwind);
builder.Services.AddDbContext<NorthwindDbContext>((serviceProvider, options) =>
{
    options.UseSqlServer(connectionString);
    options.AddInterceptors(
        serviceProvider.GetRequiredService<EntitySaveChangesInterceptor>());
});
builder.EnrichSqlServerDbContext<NorthwindDbContext>();

builder.AddSqlServerDbContext<NorthwindIdentityDbContext>(ConnectionStringNames.Northwind);

// Needed to seed a user for each employee
builder.Services.AddIdentityCore<ApplicationUser>()
    .AddEntityFrameworkStores<NorthwindIdentityDbContext>();
builder.Services.AddScoped<IUserManager, UserManagerService>();

var host = builder.Build();

await host.RunAsync();
