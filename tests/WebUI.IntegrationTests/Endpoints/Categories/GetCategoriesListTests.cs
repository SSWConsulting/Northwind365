using Northwind.Application.UseCases.Categories.Queries.GetCategoriesList;
using Northwind.WebUI.IntegrationTests.Common;
using Northwind.WebUI.IntegrationTests.Common.Factories;
using System.Net.Http.Json;

namespace Northwind.WebUI.IntegrationTests.Endpoints.Categories;

public class GetCategoriesListTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Query_ShouldReturnArrangedCategories()
    {
        // Arrange
        var beverages = CategoryFactory.Generate("Beverages");
        var condiments = CategoryFactory.Generate("Condiments");
        await AddRangeAsync([beverages, condiments]);
        var client = await GetAuthenticatedClientAsync();

        // Act
        var response = await client.GetAsync("/api/categories", CancellationToken);

        // Assert
        response.EnsureSuccessStatusCode();
        var vm = await response.Content.ReadFromJsonAsync<CategoriesListVm>(CancellationToken);
        vm.Should().NotBeNull();
        vm.Categories.Should().HaveCount(2);
        vm.Categories.Should().ContainSingle(c => c.Name == "Beverages" && c.Id == beverages.Id.Value);
        vm.Categories.Should().ContainSingle(c => c.Name == "Condiments" && c.Id == condiments.Id.Value);
    }
}
