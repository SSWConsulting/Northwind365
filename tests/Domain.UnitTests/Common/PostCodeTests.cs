using Northwind.Domain.Common;

namespace Northwind.Domain.UnitTests.Common;

public class PostCodeTests
{
    [Fact]
    public void IsQueenslandPostCode_GivenQLDPostCode_ReturnsTrue()
    {
        // Arrange
        var postCode = new PostCode("4000");

        // Act
        var result = postCode.IsQueenslandPostCode;

        // Assert
        result.Should().BeTrue();
    }

    [Fact]
    public void IsQueenslandPostCode_GivenNonQLDPostCode_ReturnsFalse()
    {
        // Arrange
        var postCode = new PostCode("2000");

        // Act
        var result = postCode.IsQueenslandPostCode;

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void Constructor_GivenMaximumLength_Succeeds()
    {
        new PostCode(new string('1', PostCode.NumberMaxLength)).Number.Should().HaveLength(10);
    }

    [Fact]
    public void Constructor_GivenTooLong_Throws()
    {
        var act = () => new PostCode(new string('1', PostCode.NumberMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
