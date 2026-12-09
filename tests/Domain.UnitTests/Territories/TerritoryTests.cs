using Northwind.Domain.Regions;
using Northwind.Domain.Territories;

namespace Northwind.Domain.UnitTests.Territories;

public class TerritoryTests
{
    [Fact]
    public void Create_GivenMaximumLengths_Succeeds()
    {
        var territory = Territory.Create(TerritoryId.From(new string('1', Territory.IdMaxLength)), RegionId.From(1),
            new string('t', Territory.TerritoryDescriptionMaxLength));

        territory.Id.Value.Should().HaveLength(20);
        territory.TerritoryDescription.Should().HaveLength(50);
    }

    [Fact]
    public void Create_GivenIdTooLong_Throws()
    {
        var act = () => Territory.Create(TerritoryId.From(new string('1', Territory.IdMaxLength + 1)),
            RegionId.From(1), "Westboro");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenDescriptionTooLong_Throws()
    {
        var act = () => Territory.Create(TerritoryId.From("01581"), RegionId.From(1),
            new string('t', Territory.TerritoryDescriptionMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
