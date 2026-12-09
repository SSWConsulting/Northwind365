using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Customers.Commands.UpdateCustomer;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;
using System.Net.Http.Json;
using System.Text;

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
    public async Task Command_WithOnlyCompanyName_ShouldUpdateCustomer()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var customer = CustomerFactory.Generate();
        await AddAsync(customer);
        var command = ValidCommand(customer.Id.Value) with
        {
            Address = "", City = "", ContactName = "", ContactTitle = "", Country = "", Fax = "", Phone = "",
            PostalCode = "", Region = ""
        };

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{command.Id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        updated.Phone.Number.Should().BeEmpty();
        updated.Address.PostalCode.Number.Should().BeEmpty();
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

    [Theory]
    [InlineData("0712345678", "")]
    [InlineData("", "0712345678")]
    [InlineData("", "")]
    public async Task Command_ForQueenslandCustomerWithNoPhoneOrFax_ShouldReturnNoContent(string phone, string fax)
    {
        // Arrange
        var customer = CustomerFactory.GenerateInQueensland(phone: "0712345678", fax: "0787654321");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand(customer.Id.Value) with
        {
            Country = "Australia",
            PostalCode = "4000",
            Phone = phone,
            Fax = fax
        };

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{command.Id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var stored = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        stored.Phone.Number.Should().Be(phone);
        stored.Fax.Number.Should().Be(fax);
    }

    [Theory]
    [InlineData(nameof(UpdateCustomerCommand.Address))]
    [InlineData(nameof(UpdateCustomerCommand.City))]
    [InlineData(nameof(UpdateCustomerCommand.CompanyName))]
    [InlineData(nameof(UpdateCustomerCommand.ContactName))]
    [InlineData(nameof(UpdateCustomerCommand.ContactTitle))]
    [InlineData(nameof(UpdateCustomerCommand.Country))]
    [InlineData(nameof(UpdateCustomerCommand.Fax))]
    [InlineData(nameof(UpdateCustomerCommand.Phone))]
    [InlineData(nameof(UpdateCustomerCommand.PostalCode))]
    [InlineData(nameof(UpdateCustomerCommand.Region))]
    public async Task Command_WithMissingRequiredField_ShouldReturnValidationProblemKeyedByPropertyName(string field)
    {
        // Arrange
        var customer = CustomerFactory.Generate("ALFKI");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = WithoutField(ValidCommand("ALFKI"), field);

        // Act
        var response = await client.PutAsJsonAsync("/api/customers/ALFKI", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo([field]);
    }

    [Fact]
    public async Task Command_WithEmptyBody_ShouldReturnValidationProblemForEveryRequiredField()
    {
        // Arrange
        var customer = CustomerFactory.Generate("ALFKI");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");

        // Act
        var response = await client.PutAsync("/api/customers/ALFKI", content, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        // The ID comes from the route, so it is never missing on update
        problem.Errors.Keys.Should().BeEquivalentTo(
        [
            "Address", "City", "CompanyName", "ContactName", "ContactTitle", "Country", "Fax", "Phone",
            "PostalCode", "Region"
        ]);
    }

    [Fact]
    public async Task Command_WithEmptyCompanyName_ShouldReturnValidationProblemForCompanyName()
    {
        // Arrange
        var customer = CustomerFactory.Generate("ALFKI");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand("ALFKI") with { CompanyName = "" };

        // Act
        var response = await client.PutAsJsonAsync("/api/customers/ALFKI", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["CompanyName"]);
    }

    [Fact]
    public async Task Command_WithFieldsAtTheirMaximumLengths_ShouldReturnNoContentAndUpdateCustomer()
    {
        // Arrange
        var id = new string('1', Customer.IdMaxLength);
        var customer = CustomerFactory.Generate(id);
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateCustomerCommand(
            Id: id,
            Address: new string('a', Address.Line1MaxLength),
            City: new string('b', Address.CityMaxLength),
            CompanyName: new string('c', Customer.CompanyNameMaxLength),
            ContactName: new string('d', Customer.ContactNameMaxLength),
            ContactTitle: new string('e', Customer.ContactTitleMaxLength),
            Country: new string('f', Country.NameMaxLength),
            Fax: new string('2', Phone.NumberMaxLength),
            Phone: new string('3', Phone.NumberMaxLength),
            PostalCode: new string('4', PostCode.NumberMaxLength),
            Region: new string('g', Address.RegionMaxLength));

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        updated.CompanyName.Should().Be(command.CompanyName);
        updated.ContactTitle.Should().Be(command.ContactTitle);
        updated.Address.City.Should().Be(command.City);
        updated.Address.PostalCode.Number.Should().Be(command.PostalCode);
        updated.Fax.Number.Should().Be(command.Fax);
    }

    [Fact]
    public async Task Command_WithFieldsOverTheirMaximumLengths_ShouldReturnValidationProblemKeyedByPropertyName()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        // The ID comes from the route. The validator runs before the handler looks the customer up
        var id = new string('1', Customer.IdMaxLength + 1);
        var command = new UpdateCustomerCommand(
            Id: id,
            Address: new string('a', Address.Line1MaxLength + 1),
            City: new string('b', Address.CityMaxLength + 1),
            CompanyName: new string('c', Customer.CompanyNameMaxLength + 1),
            ContactName: new string('d', Customer.ContactNameMaxLength + 1),
            ContactTitle: new string('e', Customer.ContactTitleMaxLength + 1),
            Country: new string('f', Country.NameMaxLength + 1),
            Fax: new string('2', Phone.NumberMaxLength + 1),
            Phone: new string('3', Phone.NumberMaxLength + 1),
            PostalCode: new string('4', PostCode.NumberMaxLength + 1),
            Region: new string('g', Address.RegionMaxLength + 1));

        // Act
        var response = await client.PutAsJsonAsync($"/api/customers/{id}", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(
        [
            "Id", "Address", "City", "CompanyName", "ContactName", "ContactTitle", "Country", "Fax", "Phone",
            "PostalCode", "Region"
        ]);
    }

    private static UpdateCustomerCommand WithoutField(UpdateCustomerCommand command, string field) => field switch
    {
        nameof(UpdateCustomerCommand.Address) => command with { Address = null! },
        nameof(UpdateCustomerCommand.City) => command with { City = null! },
        nameof(UpdateCustomerCommand.CompanyName) => command with { CompanyName = null! },
        nameof(UpdateCustomerCommand.ContactName) => command with { ContactName = null! },
        nameof(UpdateCustomerCommand.ContactTitle) => command with { ContactTitle = null! },
        nameof(UpdateCustomerCommand.Country) => command with { Country = null! },
        nameof(UpdateCustomerCommand.Fax) => command with { Fax = null! },
        nameof(UpdateCustomerCommand.Phone) => command with { Phone = null! },
        nameof(UpdateCustomerCommand.PostalCode) => command with { PostalCode = null! },
        nameof(UpdateCustomerCommand.Region) => command with { Region = null! },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
    };
}
