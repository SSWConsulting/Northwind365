using Northwind.Application.UseCases.Products.Queries.GetProductsList;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net.Http.Json;
using System.Text.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Products;

public class GetProductsListQueryTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnArrangedProducts()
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
        var response = await client.GetAsync("/api/products", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<ProductsListVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.Products.Should().ContainSingle();
        var dto = vm.Products[0];
        dto.ProductId.Should().Be(product.Id.Value);
        dto.ProductName.Should().Be("Chai");
        dto.UnitPrice.Should().Be(18.00m);
        dto.CategoryId.Should().Be(category.Id.Value);
        dto.CategoryName.Should().Be("Beverages");
        dto.SupplierId.Should().Be(supplier.Id.Value);
        dto.SupplierCompanyName.Should().Be(supplier.CompanyName);
        dto.Discontinued.Should().BeFalse();
    }

    [Fact]
    public async Task Query_ForProductWithoutSupplierOrCategory_ShouldReturnNullIds()
    {
        // Arrange
        await AddAsync(ProductFactory.Generate("Chai", 18.00m, null, null));
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/products", CancellationToken);

        // Assert: read the raw JSON so that null cannot be mistaken for 0
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        var product = json.GetProperty("products")[0];
        product.GetProperty("supplierId").ValueKind.Should().Be(JsonValueKind.Null);
        product.GetProperty("categoryId").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
