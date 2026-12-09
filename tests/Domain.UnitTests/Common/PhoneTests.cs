using Northwind.Domain.Customers;

namespace Northwind.Domain.UnitTests.Common;

public class PhoneTests
{
    [Fact]
    public void IsQueenslandLandline_GivenQLDNumber_ReturnsTrue()
    {
        // Arrange
        var phone = new Phone("0733333333");

        // Act
        var result = phone.IsQueenslandLandLine;

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsQueenslandLandline_GivenNonQLDNumber_ReturnsFalse()
    {
        // Arrange
        var phone = new Phone("0833333333");

        // Act
        var result = phone.IsQueenslandLandLine;

        // Assert
        result.Should().BeFalse();
    }

    [Theory]
    [InlineData("0733333333", true)]
    [InlineData("0", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void HasNumber_ReturnsWhetherANumberIsPresent(string? number, bool expected)
    {
        new Phone(number!).HasNumber.Should().Be(expected);
    }

    [Fact]
    public void IsQueenslandLandline_GivenNoNumber_ReturnsFalse()
    {
        new Phone(null!).IsQueenslandLandLine.Should().BeFalse();
        new Phone("").IsQueenslandLandLine.Should().BeFalse();
    }
}
