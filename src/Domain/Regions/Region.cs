using Northwind.Domain.Territories;

namespace Northwind.Domain.Regions;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct RegionId;

public class Region : AggregateRoot<RegionId>
{
    public const int RegionDescriptionMaxLength = 50;

    public string RegionDescription { get; private set; } = null!;

    private readonly List<Territory> _territories = [];
    public IEnumerable<Territory> Territories => _territories.AsReadOnly();

    private Region() { }

    public static Region Create(string description)
    {
        // Null is tolerated, as it was before the length guard
        if (description is not null)
            ThrowIfGreaterThan(description.Length, RegionDescriptionMaxLength, nameof(description));

        var region = new Region { RegionDescription = description! };
        return region;
    }
}
