using Northwind.Domain.Categories;

namespace Northwind.Domain.UnitTests.Categories;

public class CategoryTests
{
    [Fact]
    public void Create_ShouldSetProperties()
    {
        byte[] picture = [1, 2, 3];

        var category = Category.Create("Beverages", "Soft drinks, coffees, teas", picture);

        category.CategoryName.Should().Be("Beverages");
        category.Description.Should().Be("Soft drinks, coffees, teas");
        category.Picture.Should().Equal(1, 2, 3);
        category.Products.Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldNotRaiseDomainEvents()
    {
        var category = Category.Create("Beverages", "Soft drinks, coffees, teas", []);

        category.PopDomainEvents().Should().BeEmpty();
    }

    [Fact]
    public void CategoryId_ShouldRoundTripItsValue()
    {
        CategoryId.From(7).Value.Should().Be(7);
    }
}
