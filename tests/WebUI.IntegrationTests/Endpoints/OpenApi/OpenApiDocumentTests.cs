using Northwind.WebUI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.OpenApi;

public class OpenApiDocumentTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<JsonElement> GetDocumentAsync()
    {
        var response = await GetAnonymousClient().GetAsync("/openapi/v1.json", CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
    }

    [Fact]
    public async Task Document_ShouldPointClientsAtTheAppPathBase()
    {
        // Act
        var document = await GetDocumentAsync();

        // Assert
        // Paths stay "/api/..."; the server URL carries the /app path base, so clients such as Scalar call /app/api/...
        var serverUrl = document.GetProperty("servers")[0].GetProperty("url").GetString();
        serverUrl.Should().EndWith("/app");
    }

    [Fact]
    public async Task Document_ShouldNameTheIdentityLoginOperation()
    {
        // Act
        var document = await GetDocumentAsync();

        // Assert
        var login = document.GetProperty("paths").GetProperty("/api/auth/login").GetProperty("post");
        login.GetProperty("operationId").GetString().Should().Be("PostApiAuthLogin");
    }

    [Theory]
    [InlineData("/api/products/download", "GetProductsCsv")]
    [InlineData("/api/customers/download", "GetCustomersCsv")]
    public async Task Document_ShouldDescribeCsvDownloadsAsBinary(string path, string operationId)
    {
        // Act
        var document = await GetDocumentAsync();

        // Assert
        var operation = document.GetProperty("paths").GetProperty(path).GetProperty("get");
        operation.GetProperty("operationId").GetString().Should().Be(operationId);
        var responseSchema = operation.GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("text/csv").GetProperty("schema");

        // The response refers to the shared Stream schema, which is the binary one
        responseSchema.GetProperty("$ref").GetString().Should().Be("#/components/schemas/Stream");
        var schema = document.GetProperty("components").GetProperty("schemas").GetProperty("Stream");
        schema.GetProperty("type").GetString().Should().Be("string");
        schema.GetProperty("format").GetString().Should().Be("binary");
    }
}
