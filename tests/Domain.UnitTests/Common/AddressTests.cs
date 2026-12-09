using Northwind.Domain.Common;

namespace Northwind.Domain.UnitTests.Common;

public class AddressTests
{
    private static readonly PostCode PostCode = new("4000");
    private static readonly Country Country = new("Australia");

    [Fact]
    public void Create_GivenMaximumLengths_Succeeds()
    {
        var address = Address.Create(new string('a', Address.Line1MaxLength), new string('b', Address.CityMaxLength),
            new string('c', Address.RegionMaxLength), PostCode, Country);

        address.Line1.Should().HaveLength(60);
        address.City.Should().HaveLength(50);
        address.Region.Should().HaveLength(100);
    }

    [Fact]
    public void Create_GivenLine1TooLong_Throws()
    {
        var act = () => Address.Create(new string('a', Address.Line1MaxLength + 1), "Brisbane", "QLD", PostCode,
            Country);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenCityTooLong_Throws()
    {
        var act = () => Address.Create("1 Queen Street", new string('a', Address.CityMaxLength + 1), "QLD", PostCode,
            Country);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenRegionTooLong_Throws()
    {
        var act = () => Address.Create("1 Queen Street", "Brisbane", new string('a', Address.RegionMaxLength + 1),
            PostCode, Country);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenNulls_Succeeds()
    {
        var act = () => Address.Create(null!, null!, null!, PostCode, Country);

        act.Should().NotThrow();
    }
}
