using Northwind.WebUI.IntegrationTests.Common;
using System.Net;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Site;

/// <summary>
/// The marketing site is served at the root and the application under /app. These tests use the site client,
/// which sends paths as they are and does not follow redirects.
/// </summary>
public class SiteLayoutTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Root_ShouldReturnTheMarketingPageThatLinksToTheApp()
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync("/", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await response.Content.ReadAsStringAsync(CancellationToken);
        html.Should().Contain("href=\"/app/\"");
    }

    [Theory]
    [InlineData("/css/style.css")]
    [InlineData("/images/Northwind365%20logo.png")]
    [InlineData("/robots.txt")]
    public async Task MarketingFile_ShouldBeServedAtTheRoot(string path)
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync(path, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/README.md")]
    [InlineData("/api/products")]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/v1")]
    [InlineData("/favicon.ico")]
    public async Task AppPath_AtTheRoot_ShouldReturnNotFound(string path)
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync(path, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UnknownRootPage_ShouldReturnTheNotFoundPage()
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync("/no-such-page", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await response.Content.ReadAsStringAsync(CancellationToken);
        html.Should().Contain("Page not found");
    }

    [Theory]
    [InlineData("/", HttpStatusCode.OK)]
    [InlineData("/css/style.css", HttpStatusCode.OK)]
    [InlineData("/js/analytics.js", HttpStatusCode.OK)]
    [InlineData("/no-such-page", HttpStatusCode.NotFound)]
    public async Task MarketingResponse_ShouldRestrictScriptSources(string path, HttpStatusCode expectedStatus)
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync(path, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(expectedStatus);
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle()
            .Which.Should().Contain("script-src 'self' https://www.googletagmanager.com;");
    }

    [Theory]
    [InlineData("/app/api/products")]
    [InlineData("/app/scalar/v1")]
    public async Task AppResponse_ShouldNotGetTheMarketingSitePolicy(string path)
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync(path, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Contains("Content-Security-Policy").Should().BeFalse();
    }

    [Theory]
    [InlineData("/app/api/products")]
    [InlineData("/app/favicon.ico")]
    [InlineData("/app/scalar/v1")]
    public async Task AppPath_UnderAppPathBase_ShouldReturnOk(string path)
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync(path, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("/app", "/app/")]
    [InlineData("/app?tab=1", "/app/?tab=1")]
    [InlineData("/APP/api/products", "/app/api/products")]
    public async Task NonCanonicalAppPath_ShouldRedirectToTheCanonicalPath(string path, string expectedLocation)
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync(path, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.PermanentRedirect);
        response.Headers.Location!.OriginalString.Should().Be(expectedLocation);
    }

    [Fact]
    public async Task Health_ShouldBeAtTheSiteRoot()
    {
        // Arrange
        var client = GetSiteClient();

        // Act
        var response = await client.GetAsync("/health", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
