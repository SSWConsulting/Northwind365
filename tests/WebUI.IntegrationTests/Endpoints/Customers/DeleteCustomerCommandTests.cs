using Microsoft.EntityFrameworkCore;
using Northwind.Domain.Customers;
using Northwind.Domain.Products;
using Northwind.Domain.Shipping;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Customers;

public class DeleteCustomerCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Command_ShouldReturnNoContentAndDeleteCustomer()
    {
        // Arrange
        var customer = CustomerFactory.Generate();
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync($"/api/customers/{customer.Id.Value}", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetQueryable<Customer>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithTenCharacterId_ShouldDeleteCustomer()
    {
        // Arrange: customer IDs can be up to 10 characters long
        var customer = CustomerFactory.Generate("ALFKI12345");
        await AddAsync(customer);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync("/api/customers/ALFKI12345", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetQueryable<Customer>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithUnknownId_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync("/api/customers/XXX", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Command_WhenCustomerHasOrders_ShouldReturnConflictAndKeepCustomer()
    {
        // Arrange
        var customer = CustomerFactory.Generate();
        var shipper = ShipperFactory.Generate();
        var product = ProductFactory.Generate();
        await AddAsync(customer);
        await AddAsync(shipper);
        await AddAsync(product);
        await AddAsync(OrderFactory.Generate(customer, shipper, product));
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync($"/api/customers/{customer.Id.Value}", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetQueryable<Customer>().CountAsync(CancellationToken)).Should().Be(1);
        (await GetQueryable<Product>().CountAsync(CancellationToken)).Should().Be(1);
        (await GetQueryable<Shipper>().CountAsync(CancellationToken)).Should().Be(1);
    }
}
