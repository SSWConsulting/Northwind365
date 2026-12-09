using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Customers.Commands.UpdateCustomer;
using Northwind.Domain.Customers;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Customers;

public class UpdateCustomerCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static UpdateCustomerCommand ValidCommand(string id) => new(
        Id: id,
        Address: "Obere Str. 57",
        City: "Berlin",
        CompanyName: "Alfreds Futterkiste",
        ContactName: "Maria Anders",
        ContactTitle: "Sales Representative",
        Country: "Germany",
        Fax: "030-0074321",
        Phone: "030-0076545",
        PostalCode: "12209",
        Region: "Region");

    [Fact]
    public async Task Command_ShouldReturnNoContentAndUpdateCustomer()
    {
        // Arrange
        var customer = CustomerFactory.Generate();
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand(customer.Id.Value);

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{command.Id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        updated.CompanyName.Should().Be("Alfreds Futterkiste");
        updated.ContactName.Should().Be("Maria Anders");
        updated.Address.City.Should().Be("Berlin");
        updated.Phone.Number.Should().Be("030-0076545");
        updated.Fax.Number.Should().Be("030-0074321");
        updated.UpdatedBy.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Command_WithUnknownId_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand("XXX");

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{command.Id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Command_ForQueenslandCustomerWithNonQueenslandNumbers_ShouldReturnValidationProblemForPhoneAndFax()
    {
        // Arrange
        var customer = CustomerFactory.GenerateInQueensland(phone: "0712345678", fax: "0787654321");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand(customer.Id.Value) with
        {
            Country = "Australia",
            PostalCode = "4000",
            Phone = "0298765432",
            Fax = "0298765433"
        };

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{command.Id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["Phone", "Fax"]);
        var stored = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        stored.Phone.Number.Should().Be("0712345678");
        stored.Fax.Number.Should().Be("0787654321");
    }

    [Fact]
    public async Task Command_ForQueenslandCustomerWithNonQueenslandPhoneOnly_ShouldReturnValidationProblemForPhone()
    {
        // Arrange
        var customer = CustomerFactory.GenerateInQueensland(phone: "0712345678", fax: "0787654321");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand(customer.Id.Value) with
        {
            Country = "Australia",
            PostalCode = "4000",
            Phone = "0298765432",
            Fax = "0711112222"
        };

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{command.Id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["Phone"]);
    }
}
