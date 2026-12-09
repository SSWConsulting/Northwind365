using Northwind.Architecture.Tests.Common;
using Northwind.Domain.Common.Base;
using Northwind.Domain.Common.Interfaces;
using Northwind.Domain.Employees;
using Northwind.Domain.Orders;
using System.Reflection;

namespace Northwind.Architecture.Tests;

public class DomainModel(ITestOutputHelper output) : TestBase
{
    private static readonly Type AggregateRoot = typeof(AggregateRoot<>);
    private static readonly Type Entity = typeof(Entity<>);
    private static readonly Type DomainEvent = typeof(IDomainEvent);
    private static readonly Type ValueObject = typeof(IValueObject);

    // Accepted exclusions from the base-class rule:
    // - OrderDetail has a composite key (OrderId, ProductId), so it derives from Auditable and not Entity<TId>.
    // - EmployeeTerritory is a plain join entity with a composite key and no audit columns.
    private static readonly string[] AcceptedNonEntities = [nameof(OrderDetail), nameof(EmployeeTerritory)];

    [Fact]
    public void DomainModel_ShouldInheritsBaseClasses()
    {
        // Arrange
        var domainModels = Types.InAssembly(DomainAssembly)
            .That()
            .DoNotResideInNamespaceContaining("Common")
            .And().DoNotHaveNameMatching(".*Id.*")
            .And().DoNotHaveNameMatching(".*Vogen.*")
            .And().DoNotHaveName("ThrowHelper")
            .And().DoNotHaveNameEndingWith("Spec")
            .And().DoNotHaveNameEndingWith("Errors")
            .And().DoNotHaveName(AcceptedNonEntities)
            .And().MeetCustomRule(new IsNotEnumRule());

        domainModels.GetTypes().Dump(output);

        // Act
        var result = domainModels
            .Should()
            .Inherit(AggregateRoot)
            .Or().Inherit(Entity)
            .Or().ImplementInterface(DomainEvent)
            .Or().ImplementInterface(ValueObject)
            .GetResult();

        // Assert
        result.Should().BeSuccessful();
    }

    [Fact]
    public void AcceptedNonEntities_ShouldStillExist()
    {
        var names = DomainAssembly.GetTypes().Select(t => t.Name).ToList();

        names.Should().Contain(AcceptedNonEntities, "stale exclusions must be removed from the rule");
    }

    [Fact]
    public void EntitiesAndAggregates_ShouldHavePrivateParameterlessConstructor()
    {
        var entityTypes = Types.InAssembly(DomainAssembly)
            .That()
            .Inherit(Entity)
            .Or()
            .Inherit(AggregateRoot)
            .GetTypes()
            .Where(t => t != AggregateRoot)
            .ToList();

        var failingTypes = entityTypes
            .Where(t => !t.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
                .Any(c => c.IsPrivate && c.GetParameters().Length == 0))
            .Select(t => t.FullName)
            .ToList();

        failingTypes.Should().BeEmpty();
    }
}
