using Northwind.Domain.Common;

namespace Northwind.Domain.UnitTests.Common;

public class CountryTests
{
    [Fact]
    public void IsAustralia_GivenAustralianCountry_ReturnsTrue()
    {
        // Arrange
        var country = new Country("Australia");

        // Act
        var result = country.IsAustralia;

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsAustralia_GivenNonAustralianCountry_ReturnsFalse()
    {
        // Arrange
        var country = new Country("New Zealand");

        // Act
        var result = country.IsAustralia;

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void Constructor_GivenMaximumNameLength_Succeeds()
    {
        new Country(new string('c', Country.NameMaxLength)).Name.Should().HaveLength(100);
    }

    [Fact]
    public void Constructor_GivenNameTooLong_Throws()
    {
        var act = () => new Country(new string('c', Country.NameMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}