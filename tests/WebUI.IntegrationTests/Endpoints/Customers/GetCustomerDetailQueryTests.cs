using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.WebUI.IntegrationTests.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Customers;

public class GetCustomerDetailQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnCustomerDetailAsPlainStrings()
    {
        // Arrange
        var address = Address.Create("Obere Str. 57", "Berlin", "Region", new PostCode("12209"), new Country("Germany"));
        var customer = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", address, new Phone("030-0076545"), new Phone("030-0074321")).Value;
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/customers/ALFKI", CancellationToken);

        // Assert: read the raw JSON so that every value must be a plain string, not a serialised value object
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        json.GetProperty("id").GetString().Should().Be("ALFKI");
        json.GetProperty("address").GetString().Should().Be("Obere Str. 57");
        json.GetProperty("city").GetString().Should().Be("Berlin");
        json.GetProperty("companyName").GetString().Should().Be("Alfreds Futterkiste");
        json.GetProperty("contactName").GetString().Should().Be("Maria Anders");
        json.GetProperty("contactTitle").GetString().Should().Be("Sales Representative");
        json.GetProperty("region").GetString().Should().Be("Region");
        json.GetProperty("country").GetString().Should().Be("Germany");
        json.GetProperty("postalCode").GetString().Should().Be("12209");
        json.GetProperty("phone").GetString().Should().Be("030-0076545");
        json.GetProperty("fax").GetString().Should().Be("030-0074321");
    }

    [Fact]
    public async Task Query_WithUnknownId_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/customers/XXX", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
