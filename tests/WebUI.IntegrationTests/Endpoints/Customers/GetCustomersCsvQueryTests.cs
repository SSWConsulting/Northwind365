using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Customers;

public class GetCustomersCsvQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnCustomersCsvDownload()
    {
        // Arrange
        var address = Address.Create("Obere Str. 57", "Berlin", "Region", new PostCode("12209"), new Country("Germany"));
        var customer = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", address, new Phone("030-0076545"), new Phone("030-0074321")).Value;
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/customers/download", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");

        // NOTE: The date prefix depends on when the test runs, so only its shape is checked
        var fileName = response.GetDownloadFileName();
        fileName.Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}-Customers\.csv$");
        fileName.Should().NotContain("Products");

        var body = await response.Content.ReadAsStringAsync(CancellationToken);
        var lines = body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines.Should().Equal("Id,Name", "ALFKI,Alfreds Futterkiste");
    }
}
