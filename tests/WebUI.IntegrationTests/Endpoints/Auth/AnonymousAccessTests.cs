using Northwind.WebUI.IntegrationTests.Common;
using System.Net;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Auth;

public class AnonymousAccessTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("/api/customers")]
    [InlineData("/api/customers/download")]
    [InlineData("/api/categories")]
    public async Task Request_WithoutBearerToken_ShouldReturnUnauthorized(string url)
    {
        // Arrange
        var client = GetAnonymousClient();

        // Act
        var response = await client.GetAsync(url, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
