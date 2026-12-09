using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Northwind.Infrastructure.Identity;
using Northwind.Infrastructure.Persistence;
using Respawn;
using System.Data.Common;

namespace Northwind.WebUI.IntegrationTests.Common.Infrastructure.Database;

/// <summary>
/// Manages the schema and data for the database container
/// </summary>
public class TestDatabase : IAsyncDisposable
{
    private readonly SqlServerContainer _sqlServer = new();
    private Respawner _checkpoint = null!;
    private string _connectionString = null!;

    /// <summary>
    /// Create the database and apply the migrations of both contexts, which share one database
    /// </summary>
    public async Task InitializeAsync()
    {
        await _sqlServer.InitializeAsync();

        var builder = new SqlConnectionStringBuilder(_sqlServer.Connection!.ConnectionString)
        {
            InitialCatalog = "Northwind-IntegrationTests"
        };

        _connectionString = builder.ConnectionString;

        // Same order as MigrationService: Identity first, then Northwind
        var identityOptions = new DbContextOptionsBuilder<NorthwindIdentityDbContext>()
            .UseSqlServer(_connectionString)
            .Options;

        await using (var identityDbContext = new NorthwindIdentityDbContext(identityOptions))
        {
            await identityDbContext.Database.MigrateAsync();
        }

        var northwindOptions = new DbContextOptionsBuilder<NorthwindDbContext>()
            .UseSqlServer(_connectionString)
            .Options;

        await using (var northwindDbContext = new NorthwindDbContext(northwindOptions))
        {
            await northwindDbContext.Database.MigrateAsync();
        }

        await using var connection = DbConnection;
        await connection.OpenAsync();
        _checkpoint = await Respawner.CreateAsync(connection,
            new RespawnerOptions { TablesToIgnore = ["__EFMigrationsHistory"] });
    }

    public DbConnection DbConnection => new SqlConnection(_connectionString);

    public async Task ResetAsync()
    {
        await using var connection = DbConnection;
        await connection.OpenAsync();
        await _checkpoint.ResetAsync(connection);
    }

    public async ValueTask DisposeAsync()
    {
        await _sqlServer.DisposeAsync();
    }
}
