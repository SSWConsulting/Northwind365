using Microsoft.EntityFrameworkCore;
using Northwind.Application.UseCases.Products.Commands.CreateProduct;
using Northwind.Application.UseCases.Products.Commands.UpdateProduct;
using Northwind.Domain.Products;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Auth;

public class AnonymousAccessTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("/api/customers")]
    [InlineData("/api/customers/download")]
    [InlineData("/api/categories")]
    [InlineData("/api/orders")]
    public async Task Request_WithoutBearerToken_ShouldReturnUnauthorized(string url)
    {
        // Arrange
        var client = GetAnonymousClient();

        // Act
        var response = await client.GetAsync(url, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProductReads_WithoutBearerToken_ShouldBeAllowed()
    {
        // Arrange
        var product = ProductFactory.Generate();
        await AddAsync(product);
        var client = GetAnonymousClient();

        // Act
        var list = await client.GetAsync("/api/products", CancellationToken);
        var detail = await client.GetAsync($"/api/products/{product.Id.Value}", CancellationToken);
        var download = await client.GetAsync("/api/products/download", CancellationToken);

        // Assert
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        download.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Config_WithoutBearerToken_ShouldBeAllowed()
    {
        // Arrange
        var client = GetAnonymousClient();

        // Act
        var response = await client.GetAsync("/api/config", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CreateProduct_WithoutBearerToken_ShouldReturnUnauthorizedAndNotStoreProduct()
    {
        // Arrange
        var client = GetAnonymousClient();
        var command = new CreateProductCommand("Coffee", 19.00m, null, null, false);

        // Act
        var response = await client.PostAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetQueryable<Product>().AnyAsync(CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task UpdateProduct_WithoutBearerToken_ShouldReturnUnauthorizedAndKeepProduct()
    {
        // Arrange
        var product = ProductFactory.Generate("Chai", 18.00m, null, null);
        await AddAsync(product);
        var client = GetAnonymousClient();
        var command = new UpdateProductCommand(product.Id.Value, "Chang", 19.00m, null, null, true);

        // Act
        var response = await client.PutAsJsonAsync("/api/products", command, CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var stored = await GetQueryable<Product>().SingleAsync(CancellationToken);
        stored.ProductName.Should().Be("Chai");
        stored.Discontinued.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteProduct_WithoutBearerToken_ShouldReturnUnauthorizedAndKeepProduct()
    {
        // Arrange
        var product = ProductFactory.Generate();
        await AddAsync(product);
        var client = GetAnonymousClient();

        // Act
        var response = await client.DeleteAsync($"/api/products/{product.Id.Value}", CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetQueryable<Product>().CountAsync(CancellationToken)).Should().Be(1);
    }
}
