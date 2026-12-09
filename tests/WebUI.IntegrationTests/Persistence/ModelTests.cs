using Microsoft.EntityFrameworkCore;
using Northwind.Infrastructure.Identity;
using Northwind.Infrastructure.Persistence;
using Northwind.WebUI.IntegrationTests.Common;

namespace Northwind.WebUI.IntegrationTests.Persistence;

public class ModelTests(TestingDatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public void NorthwindDbContext_ShouldHaveNoPendingModelChanges()
    {
        // Act
        var hasPendingModelChanges = GetService<NorthwindDbContext>().Database.HasPendingModelChanges();

        // Assert
        hasPendingModelChanges.Should().BeFalse("the Initial migration must match the model");
    }

    [Fact]
    public void NorthwindIdentityDbContext_ShouldHaveNoPendingModelChanges()
    {
        // Act
        var hasPendingModelChanges = GetService<NorthwindIdentityDbContext>().Database.HasPendingModelChanges();

        // Assert
        hasPendingModelChanges.Should().BeFalse("the Initial migration must match the model");
    }
}
