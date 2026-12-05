using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Products.Commands.UpdateProduct;
using Northwind.Domain.Products;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Products;

public class UpdateProductCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Command_ShouldReturnNoContentAndUpdateProduct()
    {
        // Arrange
        var product = ProductFactory.Generate();
        var supplier = SupplierFactory.Generate();
        var category = CategoryFactory.Generate();
        await AddAsync(product);
        await AddAsync(supplier);
        await AddAsync(category);
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(product.Id.Value, "Chai", 15.00m, supplier.Id.Value,
            category.Id.Value, true);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await GetQueryable<Product>().SingleAsync(CancellationToken);
        updated.ProductName.Should().Be("Chai");
        updated.UnitPrice.Should().Be(15.00m);
        updated.SupplierId.Should().Be(supplier.Id);
        updated.CategoryId.Should().Be(category.Id);
        updated.Discontinued.Should().BeTrue();
        updated.UpdatedBy.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Command_WithUnknownId_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(0, "Original Frankfurter grüne Soße", 15.00m, null, null, false);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Command_ShouldUpdateUnitPrice()
    {
        // Arrange
        var product = ProductFactory.Generate("Chai", 18.00m, null, null);
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(product.Id.Value, "Chai", 21.50m, null, null, false);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var updated = await GetQueryable<Product>().SingleAsync(CancellationToken);
        updated.UnitPrice.Should().Be(21.50m);
    }

    [Fact]
    public async Task Command_WithNegativeUnitPrice_ShouldReturnValidationProblemAndKeepPrice()
    {
        // Arrange
        var product = ProductFactory.Generate("Chai", 18.00m, null, null);
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(product.Id.Value, "Chai", -1.00m, null, null, false);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["UnitPrice"]);
        var stored = await GetQueryable<Product>().SingleAsync(CancellationToken);
        stored.UnitPrice.Should().Be(18.00m);
    }
}
