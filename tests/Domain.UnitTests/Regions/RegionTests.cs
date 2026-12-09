using Northwind.Domain.Regions;

namespace Northwind.Domain.UnitTests.Regions;

public class RegionTests
{
    [Fact]
    public void Create_GivenMaximumDescriptionLength_Succeeds()
    {
        var region = Region.Create(new string('r', Region.RegionDescriptionMaxLength));

        region.RegionDescription.Should().HaveLength(50);
    }

    [Fact]
    public void Create_GivenDescriptionTooLong_Throws()
    {
        var act = () => Region.Create(new string('r', Region.RegionDescriptionMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
