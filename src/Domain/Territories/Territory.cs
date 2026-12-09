using Northwind.Domain.Employees;
using Northwind.Domain.Regions;

namespace Northwind.Domain.Territories;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<string>]
public readonly partial struct TerritoryId;

public class Territory : AggregateRoot<TerritoryId>
{
    public const int IdMaxLength = 20;
    public const int TerritoryDescriptionMaxLength = 50;

    public string TerritoryDescription { get; private set; } = null!;
    public RegionId RegionId { get; private set; }

    public Region? Region { get; private set; }

    private readonly List<Employee> _employees = [];
    public IEnumerable<Employee> Employees => _employees.AsReadOnly();

    private Territory() { }

    public static Territory Create(TerritoryId territoryId, RegionId regionId, string description)
    {
        // Null is tolerated, as it was before the length guards
        if (territoryId.Value is not null)
            ThrowIfGreaterThan(territoryId.Value.Length, IdMaxLength, nameof(territoryId));

        if (description is not null)
            ThrowIfGreaterThan(description.Length, TerritoryDescriptionMaxLength, nameof(description));

        var territory = new Territory { Id = territoryId, RegionId = regionId, TerritoryDescription = description! };

        return territory;
    }
}
