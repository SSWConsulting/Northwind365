using Microsoft.EntityFrameworkCore;
using Northwind.Domain.Customers;
using Northwind.Domain.Orders;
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

    [Fact]
    public void CustomerOrdersRelationship_ShouldUseOrderCustomerIdAsTheForeignKey()
    {
        // Arrange
        var model = GetService<NorthwindDbContext>().Model;

        // Act
        var foreignKeys = model.FindEntityType(typeof(Order))!.GetForeignKeys()
            .Where(fk => fk.PrincipalEntityType.ClrType == typeof(Customer))
            .ToList();

        // Assert
        var foreignKey = foreignKeys.Should().ContainSingle().Subject;
        foreignKey.Properties.Select(p => p.Name).Should().Equal(nameof(Order.CustomerId));
        foreignKey.PrincipalKey.Properties.Select(p => p.Name).Should().Equal(nameof(Customer.Id));
        foreignKey.DependentToPrincipal!.Name.Should().Be(nameof(Order.Customer));
        foreignKey.PrincipalToDependent!.Name.Should().Be(nameof(Customer.Orders));
        foreignKey.IsRequired.Should().BeTrue();
        foreignKey.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
    }
}
