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
    public async Task Command_WithUnitPriceOverTheMoneyLimit_ShouldReturnValidationProblemAndKeepPrice()
    {
        // Arrange
        var product = ProductFactory.Generate("Chai", 18.00m, null, null);
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(product.Id.Value, "Chai", 1000000000000000m, null, null, false);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["UnitPrice"]);
        var stored = await GetQueryable<Product>().SingleAsync(CancellationToken);
        stored.UnitPrice.Should().Be(18.00m);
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

    [Fact]
    public async Task Command_WithUnknownCategoryAndSupplier_ShouldReturnValidationProblemAndKeepProduct()
    {
        // Arrange
        var category = CategoryFactory.Generate();
        var supplier = SupplierFactory.Generate();
        await AddAsync(category);
        await AddAsync(supplier);
        var product = ProductFactory.Generate("Chai", 18.00m, category.Id, supplier.Id);
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(product.Id.Value, "Chang", 19.00m, 999_998, 999_999, false);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["CategoryId", "SupplierId"]);
        var stored = await GetQueryable<Product>().SingleAsync(CancellationToken);
        stored.ProductName.Should().Be("Chai");
        stored.CategoryId.Should().Be(category.Id);
        stored.SupplierId.Should().Be(supplier.Id);
    }

    [Fact]
    public async Task Command_WithUnknownIdAndUnknownCategory_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new UpdateProductCommand(0, "Chang", 19.00m, null, 999_999, false);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
