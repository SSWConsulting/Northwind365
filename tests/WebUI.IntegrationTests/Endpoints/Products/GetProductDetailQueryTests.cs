using Northwind.Application.UseCases.Products.Queries.GetProductDetail;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Products;

public class GetProductDetailQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnArrangedProduct()
    {
        // Arrange
        var category = CategoryFactory.Generate("Beverages");
        var supplier = SupplierFactory.Generate();
        await AddAsync(category);
        await AddAsync(supplier);
        var product = ProductFactory.Generate("Chai", 18.00m, category.Id, supplier.Id);
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync($"/api/products/{product.Id.Value}", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var vm = await response.Content.ReadFromJsonAsync<ProductDetailVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.ProductId.Should().Be(product.Id.Value);
        vm.ProductName.Should().Be("Chai");
        vm.UnitPrice.Should().Be(18.00m);
        vm.CategoryId.Should().Be(category.Id.Value);
        vm.CategoryName.Should().Be("Beverages");
        vm.SupplierId.Should().Be(supplier.Id.Value);
        vm.SupplierCompanyName.Should().Be(supplier.CompanyName);
    }

    [Fact]
    public async Task Query_ForProductWithoutSupplierOrCategory_ShouldReturnNullIds()
    {
        // Arrange
        var product = ProductFactory.Generate("Chai", 18.00m, null, null);
        await AddAsync(product);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync($"/api/products/{product.Id.Value}", CancellationToken);

        // Assert: read the raw JSON so that null cannot be mistaken for 0
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        json.GetProperty("supplierId").ValueKind.Should().Be(JsonValueKind.Null);
        json.GetProperty("categoryId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Query_WithUnknownId_ShouldReturnNotFound()
    {
        // Arrange
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/products/0", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
