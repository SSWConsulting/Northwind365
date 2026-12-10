using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Northwind.Infrastructure.Persistence;

namespace Northwind.WebUI.IntegrationTests.Common;

/// <summary>
/// Integration tests inherit from this to access helper classes
/// </summary>
[Collection<TestingDatabaseFixtureCollection>]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected const string TestUserEmail = "daniel@northwind.com";

    private readonly IServiceScope _scope;
    private readonly TestingDatabaseFixture _fixture;
    private readonly NorthwindDbContext _dbContext;

    protected IntegrationTestBase(TestingDatabaseFixture fixture)
    {
        _fixture = fixture;
        _scope = _fixture.CreateScope();
        _dbContext = _scope.ServiceProvider.GetRequiredService<NorthwindDbContext>();
    }

    /// <summary>
    /// Setup for each test
    /// </summary>
    public async ValueTask InitializeAsync()
    {
        await _fixture.TestSetup();
    }

    protected IQueryable<T> GetQueryable<T>() where T : class => _dbContext.Set<T>().AsNoTracking();

    protected T GetService<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    protected async Task AddAsync<TEntity>(TEntity entity)
        where TEntity : class
    {
        _dbContext.Add(entity);
        await _dbContext.SaveChangesAsync(CancellationToken);
    }

    protected async Task AddRangeAsync<TEntity>(IEnumerable<TEntity> entities)
        where TEntity : class
    {
        _dbContext.AddRange(entities);
        await _dbContext.SaveChangesAsync(CancellationToken);
    }

    protected async Task SaveAsync()
    {
        await _dbContext.SaveChangesAsync(CancellationToken);
    }

    protected HttpClient GetAnonymousClient() => _fixture.CreateAnonymousClient();

    /// <summary>
    /// Client for the whole site with no /app prefix and no automatic redirects.
    /// </summary>
    protected HttpClient GetSiteClient() => _fixture.CreateSiteClient();

    /// <summary>
    /// Registers and logs in a user, then returns a client that sends the bearer token.
    /// </summary>
    protected Task<HttpClient> GetAuthenticatedClientAsync() =>
        _fixture.CreateAuthenticatedClientAsync(TestUserEmail, CancellationToken);

    protected CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync()
    {
        _scope.Dispose();
        return ValueTask.CompletedTask;
    }
}
