using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Northwind.Infrastructure;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Infrastructure.Web;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Config;

public class GetConfigTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    // The sample is deliberately a browser SDK connection string: it only allows sending telemetry
    private const string ConnectionString =
        "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:1/";

    [Fact]
    public async Task Query_WithoutConnectionString_ShouldReturnOkWithNullAndNotCache()
    {
        // Arrange
        var client = GetAnonymousClient();

        // Act
        var response = await client.GetAsync("/api/config", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        json.GetProperty("applicationInsightsConnectionString").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Query_WithConnectionString_ShouldReturnItToAnonymousCallers()
    {
        // Arrange: a host of its own, because the shared one is built without the setting
        await using var factory = new WebApplicationFactory<IWebUiMarker>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting($"ConnectionStrings:{ConnectionStringNames.Northwind}", "Server=127.0.0.1,1;Connect Timeout=1");
            builder.UseSetting("APPLICATIONINSIGHTS_CONNECTION_STRING", ConnectionString);
        });
        using var client = factory.CreateDefaultClient(new Uri("http://localhost"), new AppPathBaseHandler());

        // Act
        var response = await client.GetAsync("/api/config", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        json.GetProperty("applicationInsightsConnectionString").GetString().Should().Be(ConnectionString);
    }
}
