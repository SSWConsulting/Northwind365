using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Products;

public class GetProductsFileQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnProductsCsvDownload()
    {
        // Arrange
        var category = CategoryFactory.Generate("Beverages");
        await AddAsync(category);
        await AddAsync(ProductFactory.Generate("Chai", 18.00m, category.Id, null));
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/products/download", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");

        // NOTE: The date prefix depends on when the test runs, so only its shape is checked
        response.GetDownloadFileName().Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}-Products\.csv$");

        var body = await response.Content.ReadAsStringAsync(CancellationToken);
        var lines = body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines.Should().HaveCount(2);
        lines[0].Should().Be("Category,Name,Unit Price,Discontinued");
        // NOTE: The price is formatted with the server culture, so it is not part of this check
        lines[1].Should().StartWith("Beverages,Chai,");
        lines[1].Should().EndWith(",False");
    }
}
