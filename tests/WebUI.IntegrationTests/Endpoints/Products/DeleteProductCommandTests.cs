using Microsoft.EntityFrameworkCore;
using Northwind.Domain.Products;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Products;

public class DeleteProductCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Command_ShouldReturnNoContentAndDeleteProduct()
    {
        // Arrange
        var product = ProductFactory.Generate();
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync($"/api/products/{product.Id.Value}", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithUnknownId_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.DeleteAsync("/api/products/0", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Command_WhenProductHasOrders_ShouldReturnConflictAndKeepProduct()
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
        var response = await client.DeleteAsync($"/api/products/{product.Id.Value}", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await GetQueryable<Product>().CountAsync(CancellationToken)).Should().Be(1);
    }
}
