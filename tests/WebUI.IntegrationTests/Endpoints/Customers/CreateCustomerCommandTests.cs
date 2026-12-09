using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Customers.Commands.CreateCustomer;
using Northwind.Domain.Customers;
using Northwind.Infrastructure.Identity;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Customers;

public class CreateCustomerCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static CreateCustomerCommand ValidCommand(string id = "456") => new(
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
    public async Task Command_ShouldReturnCreatedAndStoreCustomer()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand();

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.Id.Value.Should().Be("456");
        customer.CompanyName.Should().Be("Alfreds Futterkiste");
        customer.ContactName.Should().Be("Maria Anders");
        customer.ContactTitle.Should().Be("Sales Representative");
        customer.Address.Line1.Should().Be("Obere Str. 57");
        customer.Address.City.Should().Be("Berlin");
        customer.Address.Region.Should().Be("Region");
        customer.Address.PostalCode.Number.Should().Be("12209");
        customer.Address.Country.Name.Should().Be("Germany");
    }

    [Fact]
    public async Task Command_ShouldSetCreatedByToTheSignedInUser()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var identityDbContext = GetService<NorthwindIdentityDbContext>();
        var userId = await identityDbContext.Users
            .Where(u => u.Email == TestUserEmail)
            .Select(u => u.Id)
            .SingleAsync(CancellationToken);

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", ValidCommand(), CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.CreatedBy.Should().Be(userId);
        customer.CreatedAt.Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Command_ShouldStorePhoneAndFaxTheRightWayRound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand() with { Phone = "030-1111111", Fax = "030-2222222" };

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.Phone.Number.Should().Be("030-1111111");
        customer.Fax.Number.Should().Be("030-2222222");
    }

    [Fact]
    public async Task Command_WithInvalidFields_ShouldReturnValidationProblemKeyedByPropertyName()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand(id: "12345678901") with { CompanyName = "" };

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Status.Should().Be(400);
        problem.Errors.Keys.Should().BeEquivalentTo(["Id", "CompanyName"]);
        problem.Errors["Id"].Should().NotBeEmpty();
        problem.Errors["CompanyName"].Should().NotBeEmpty();
        (await GetQueryable<Customer>().AnyAsync(CancellationToken)).Should().BeFalse();
    }
}
