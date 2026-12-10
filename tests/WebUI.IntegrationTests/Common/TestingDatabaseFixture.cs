using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Northwind.WebUI.IntegrationTests.Common.Infrastructure.Database;
using Northwind.WebUI.IntegrationTests.Common.Infrastructure.Web;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Common;

/// <summary>
/// Initializes and resets the database before and after each test. Shared across all integration tests.
/// </summary>
// ReSharper disable once ClassNeverInstantiated.Global
public class TestingDatabaseFixture : IAsyncLifetime
{
    public const string TestUserPassword = "Northwind1!";

    private readonly TestDatabase _database = new();
    private WebUiTestFactory _factory = null!;
    private IServiceScopeFactory _scopeFactory = null!;

    /// <summary>
    /// Global setup for tests
    /// </summary>
    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        _factory = new WebUiTestFactory(_database.DbConnection);
        _scopeFactory = _factory.Services.GetRequiredService<IServiceScopeFactory>();
    }

    /// <summary>
    /// Setup for each test
    /// </summary>
    public async Task TestSetup()
    {
        await _database.ResetAsync();
    }

    /// <summary>
    /// Global cleanup for tests
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _database.DisposeAsync();
        await _factory.DisposeAsync();
    }

    /// <summary>
    /// Unauthenticated client for the application: request paths are sent under the /app path base.
    /// </summary>
    public HttpClient CreateAnonymousClient() => CreateAppClient();

    /// <summary>
    /// Client for the whole site (the marketing site at the root and the app under /app): no path prefix and
    /// no automatic redirects, so tests can assert the redirect itself.
    /// </summary>
    public HttpClient CreateSiteClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    // The handlers CreateClient() adds by default (redirects, cookies, base address http://localhost), with
    // AppPathBaseHandler first so only the original request is prefixed
    private HttpClient CreateAppClient() =>
        _factory.CreateDefaultClient(
            new Uri("http://localhost"),
            new AppPathBaseHandler(),
            new RedirectHandler(),
            new CookieContainerHandler());

    /// <summary>
    /// Registers a user through the identity endpoints, logs in and returns a client that sends the bearer token.
    /// The database is reset before each test, so a user is registered for each test that needs one.
    /// </summary>
    public async Task<HttpClient> CreateAuthenticatedClientAsync(string email, CancellationToken cancellationToken)
    {
        var client = CreateAppClient();

        var credentials = new { Email = email, Password = TestUserPassword };

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", credentials, cancellationToken);
        registerResponse.EnsureSuccessStatusCode();

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", credentials, cancellationToken);
        loginResponse.EnsureSuccessStatusCode();

        var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>(cancellationToken)
                    ?? throw new InvalidOperationException("Not able to generate access token");

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        return client;
    }

    public IServiceScope CreateScope() => _scopeFactory.CreateScope();
}

public record LoginResponse(string TokenType, string AccessToken, int ExpiresIn, string RefreshToken);

[CollectionDefinition]
public class TestingDatabaseFixtureCollection : ICollectionFixture<TestingDatabaseFixture>;
