using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Customers.Commands.CreateCustomer;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.Infrastructure.Identity;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net;
using System.Net.Http.Json;
using System.Text;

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

    [Theory]
    [InlineData(nameof(CreateCustomerCommand.Address))]
    [InlineData(nameof(CreateCustomerCommand.City))]
    [InlineData(nameof(CreateCustomerCommand.CompanyName))]
    [InlineData(nameof(CreateCustomerCommand.ContactName))]
    [InlineData(nameof(CreateCustomerCommand.ContactTitle))]
    [InlineData(nameof(CreateCustomerCommand.Country))]
    [InlineData(nameof(CreateCustomerCommand.Fax))]
    [InlineData(nameof(CreateCustomerCommand.Phone))]
    [InlineData(nameof(CreateCustomerCommand.PostalCode))]
    [InlineData(nameof(CreateCustomerCommand.Region))]
    public async Task Command_WithMissingRequiredField_ShouldReturnValidationProblemKeyedByPropertyName(string field)
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = WithoutField(ValidCommand(), field);

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo([field]);
    }

    [Fact]
    public async Task Command_WithOnlyIdAndCompanyName_ShouldCreateCustomer()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand() with
        {
            Address = "", City = "", ContactName = "", ContactTitle = "", Country = "", Fax = "", Phone = "",
            PostalCode = "", Region = ""
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.Fax.Number.Should().BeEmpty();
        customer.Address.PostalCode.Number.Should().BeEmpty();
        customer.Address.Region.Should().BeEmpty();
    }

    [Fact]
    public async Task Command_WithEmptyBody_ShouldReturnValidationProblemForEveryRequiredField()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");

        // Act
        var response = await client.PostAsync("/api/customers", content, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(
        [
            "Id", "Address", "City", "CompanyName", "ContactName", "ContactTitle", "Country", "Fax", "Phone",
            "PostalCode", "Region"
        ]);
    }

    private static CreateCustomerCommand WithoutField(CreateCustomerCommand command, string field) => field switch
    {
        nameof(CreateCustomerCommand.Address) => command with { Address = null! },
        nameof(CreateCustomerCommand.City) => command with { City = null! },
        nameof(CreateCustomerCommand.CompanyName) => command with { CompanyName = null! },
        nameof(CreateCustomerCommand.ContactName) => command with { ContactName = null! },
        nameof(CreateCustomerCommand.ContactTitle) => command with { ContactTitle = null! },
        nameof(CreateCustomerCommand.Country) => command with { Country = null! },
        nameof(CreateCustomerCommand.Fax) => command with { Fax = null! },
        nameof(CreateCustomerCommand.Phone) => command with { Phone = null! },
        nameof(CreateCustomerCommand.PostalCode) => command with { PostalCode = null! },
        nameof(CreateCustomerCommand.Region) => command with { Region = null! },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null)
    };

    [Fact]
    public async Task Command_WithExistingId_ShouldReturnConflictAndKeepExistingCustomer()
    {
        // Arrange
        var existing = CustomerFactory.Generate("ALFKI");
        await AddAsync(existing);
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand(id: "ALFKI");

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var stored = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        stored.CompanyName.Should().Be(existing.CompanyName);
    }

    [Fact]
    public async Task Command_ForQueenslandCustomerWithNonQueenslandNumbers_ShouldReturnValidationProblemForPhoneAndFax()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand() with
        {
            Country = "Australia",
            PostalCode = "4000",
            Phone = "0298765432",
            Fax = "0298765433"
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["Phone", "Fax"]);
        (await GetQueryable<Customer>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_ForQueenslandCustomerWithQueenslandNumbers_ShouldReturnCreated()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand() with
        {
            Country = "Australia",
            PostalCode = "4000",
            Phone = "0712345678",
            Fax = "0787654321"
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.Phone.Number.Should().Be("0712345678");
        customer.Fax.Number.Should().Be("0787654321");
    }

    [Theory]
    [InlineData("0712345678", "")]
    [InlineData("", "0712345678")]
    [InlineData("", "")]
    public async Task Command_ForQueenslandCustomerWithNoPhoneOrFax_ShouldReturnCreated(string phone, string fax)
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = ValidCommand() with
        {
            Country = "Australia",
            PostalCode = "4000",
            Phone = phone,
            Fax = fax
        };

        // Act
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var customer = await GetQueryable<Customer>().SingleAsync(CancellationToken);
        customer.Phone.Number.Should().Be(phone);
        customer.Fax.Number.Should().Be(fax);
    }

    [Fact]
    public async Task Command_WithFieldsAtTheirMaximumLengths_ShouldReturnCreated()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateCustomerCommand(
            Id: new string('1', Customer.IdMaxLength),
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
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Command_WithFieldsOverTheirMaximumLengths_ShouldReturnValidationProblemKeyedByPropertyName()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateCustomerCommand(
            Id: new string('1', Customer.IdMaxLength + 1),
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
        var response = await client.PostAsJsonAsync("/api/customers", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(
        [
            "Id", "Address", "City", "CompanyName", "ContactName", "ContactTitle", "Country", "Fax", "Phone",
            "PostalCode", "Region"
        ]);
    }
}
