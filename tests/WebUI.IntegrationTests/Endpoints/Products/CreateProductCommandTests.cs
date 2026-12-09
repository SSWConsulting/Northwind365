using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Products.Commands.CreateProduct;
using Northwind.Domain.Products;
using Northwind.Infrastructure.Identity;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using Northwind.WebUI.IntegrationTests.Common.Utilities;
using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Products;

public class CreateProductCommandTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Command_ShouldReturnCreatedWithNewIdAndStoreProduct()
    {
        // Arrange
        var supplier = SupplierFactory.Generate();
        var category = CategoryFactory.Generate();
        await AddAsync(supplier);
        await AddAsync(category);
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 19.00m, supplier.Id.Value, category.Id.Value, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var productId = await response.Content.ReadFromJsonAsync<int>(CancellationToken);
        productId.Should().NotBe(0);
        var product = await GetQueryable<Product>().SingleAsync(CancellationToken);
        product.Id.Value.Should().Be(productId);
        product.ProductName.Should().Be("Coffee");
        product.UnitPrice.Should().Be(19.00m);
        product.SupplierId.Should().Be(supplier.Id);
        product.CategoryId.Should().Be(category.Id);
        product.Discontinued.Should().BeFalse();
    }

    [Fact]
    public async Task Command_ShouldSetCreatedByToTheSignedInUser()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var userId = await GetService<NorthwindIdentityDbContext>().Users
            .Where(u => u.Email == TestUserEmail)
            .Select(u => u.Id)
            .SingleAsync(CancellationToken);
        var command = new CreateProductCommand("Coffee", 19.00m, null, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var product = await GetQueryable<Product>().SingleAsync(CancellationToken);
        product.CreatedBy.Should().Be(userId);
    }

    [Fact]
    public async Task Command_WithNoSupplier_ShouldCreateProduct()
    {
        // Arrange
        var category = CategoryFactory.Generate();
        await AddAsync(category);
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 19.00m, null, category.Id.Value, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var product = await GetQueryable<Product>().SingleAsync(CancellationToken);
        product.SupplierId.Should().BeNull();
        product.CategoryId.Should().Be(category.Id);
    }

    [Fact]
    public async Task Command_WithNoCategory_ShouldCreateProduct()
    {
        // Arrange
        var supplier = SupplierFactory.Generate();
        await AddAsync(supplier);
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 19.00m, supplier.Id.Value, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var product = await GetQueryable<Product>().SingleAsync(CancellationToken);
        product.CategoryId.Should().BeNull();
        product.SupplierId.Should().Be(supplier.Id);
    }

    [Fact]
    public async Task Command_WithNoUnitPrice_ShouldCreateProduct()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", null, null, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var product = await GetQueryable<Product>().SingleAsync(CancellationToken);
        // The UnitPrice column has a database default of 0, which applies when no price is sent
        product.UnitPrice.Should().Be(0m);
    }

    [Fact]
    public async Task Command_WithEmptyName_ShouldReturnValidationProblemKeyedByPropertyName()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("", 19.00m, null, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["ProductName"]);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithUnitPriceOverTheMoneyLimit_ShouldReturnValidationProblemKeyedByPropertyName()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 1000000000000000m, null, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["UnitPrice"]);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithNegativeUnitPrice_ShouldReturnValidationProblemKeyedByPropertyName()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", -0.01m, null, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["UnitPrice"]);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithNumberSentAsString_ShouldReturnBadRequest()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        const string json = """{"productName":"Coffee","unitPrice":"19.00","supplierId":null,"categoryId":null,"discontinued":false}""";
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        // Act
        var response = await client.PostAsync("/api/products", content, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithUnknownCategory_ShouldReturnValidationProblemKeyedByCategoryId()
    {
        // Arrange
        var supplier = SupplierFactory.Generate();
        await AddAsync(supplier);
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 19.00m, supplier.Id.Value, 999_999, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["CategoryId"]);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithUnknownSupplier_ShouldReturnValidationProblemKeyedBySupplierId()
    {
        // Arrange
        var category = CategoryFactory.Generate();
        await AddAsync(category);
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 19.00m, 999_999, category.Id.Value, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["SupplierId"]);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Command_WithUnknownCategoryAndSupplier_ShouldReturnValidationProblemForBoth()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();
        var command = new CreateProductCommand("Coffee", 19.00m, 999_998, 999_999, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.ReadValidationProblemAsync(CancellationToken);
        problem.Errors.Keys.Should().BeEquivalentTo(["CategoryId", "SupplierId"]);
    }
}
