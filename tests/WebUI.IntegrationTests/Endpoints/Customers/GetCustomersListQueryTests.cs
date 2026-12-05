using Northwind.Application.UseCases.Customers.Queries.GetCustomersList;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.WebUI.IntegrationTests.Common;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Customers;

public class GetCustomersListQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnArrangedCustomers()
    {
        // Arrange
        var address = Address.Create("Obere Str. 57", "Berlin", "Region", new PostCode("12209"), new Country("Germany"));
        var customer = Customer.Create(CustomerId.From("ALFKI"), "Alfreds Futterkiste", "Maria Anders",
            "Sales Representative", address, new Phone("030-0076545"), new Phone("030-0074321")).Value;
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/customers", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<CustomersListVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.Customers.Should().ContainSingle();
        vm.Customers[0].Id.Should().Be("ALFKI");
        vm.Customers[0].Name.Should().Be("Alfreds Futterkiste");
    }
}
