using Microsoft.Extensions.Logging.Abstractions;
using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Categories;
using Northwind.Domain.Customers;
using Northwind.Domain.Employees;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Regions;
using Northwind.Domain.Shipping;
using Northwind.Domain.Supplying;
using Northwind.Domain.Territories;
using Northwind.Infrastructure.Persistence;
using Northwind.WebUI.IntegrationTests.Common;
using MigrationService.Initializers;
using Microsoft.EntityFrameworkCore;

namespace Northwind.WebUI.IntegrationTests.MigrationService;

public class NorthwindDbContextInitializerTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task SeedDataAsync_OnEmptyDatabase_PopulatesDatabase()
    {
        // Arrange: the real seeder, with the same context and user manager the application uses
        var initializer = new NorthwindDbContextInitializer(
            NullLogger<NorthwindDbContextInitializer>.Instance,
            GetService<NorthwindDbContext>(),
            GetService<IUserManager>());

        // Act
        await initializer.SeedDataAsync(CancellationToken);

        // Assert
        (await GetQueryable<Category>().CountAsync(CancellationToken)).Should().Be(5);
        (await GetQueryable<Customer>().CountAsync(CancellationToken)).Should().Be(10);
        (await GetQueryable<Employee>().CountAsync(CancellationToken)).Should().Be(50);
        (await GetQueryable<Order>().CountAsync(CancellationToken)).Should().Be(50);
        (await GetQueryable<Product>().CountAsync(CancellationToken)).Should().Be(20);
        (await GetQueryable<Shipper>().CountAsync(CancellationToken)).Should().Be(3);
        (await GetQueryable<Supplier>().CountAsync(CancellationToken)).Should().Be(5);
        (await GetQueryable<Region>().CountAsync(CancellationToken)).Should().Be(4);
        (await GetQueryable<Territory>().CountAsync(CancellationToken)).Should().Be(20); // 5 per region
        // Each employee has between 2 and 10 territories, and each order between 1 and 10 lines
        (await GetQueryable<EmployeeTerritory>().CountAsync(CancellationToken)).Should().BeGreaterThanOrEqualTo(100);
        (await GetQueryable<OrderDetail>().CountAsync(CancellationToken)).Should().BeGreaterThanOrEqualTo(50);
    }
}
