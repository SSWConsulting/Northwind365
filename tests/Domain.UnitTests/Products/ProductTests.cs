using ErrorOr;
using Northwind.Domain.Categories;
using Northwind.Domain.Products;
using Northwind.Domain.Supplying;

namespace Northwind.Domain.UnitTests.Products;

public class ProductTests
{
    [Fact]
    public void Create_ShouldSetProperties()
    {
        var product = Product.Create("Chai", CategoryId.From(1), SupplierId.From(2), 18.5m, true);

        product.ProductName.Should().Be("Chai");
        product.CategoryId.Should().Be(CategoryId.From(1));
        product.SupplierId.Should().Be(SupplierId.From(2));
        product.UnitPrice.Should().Be(18.5m);
        product.Discontinued.Should().BeTrue();
        product.OrderDetails.Should().BeEmpty();
    }

    [Fact]
    public void Create_GivenNoCategoryOrSupplier_LeavesThemNull()
    {
        var product = Product.Create("Chai", null, null, null, false);

        product.CategoryId.Should().BeNull();
        product.SupplierId.Should().BeNull();
        product.UnitPrice.Should().BeNull();
        product.Discontinued.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_GivenBlankName_Throws(string name)
    {
        var act = () => Product.Create(name, null, null, 1m, false);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_GivenNullName_Throws()
    {
        var act = () => Product.Create(null!, null, null, 1m, false);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_GivenMaximumNameLength_SetsIt()
    {
        var name = new string('x', Product.ProductNameMaxLength);

        var product = Product.Create(name, null, null, 1m, false);

        product.ProductName.Should().Be(name);
    }

    [Fact]
    public void Create_GivenNameTooLong_Throws()
    {
        var act = () => Product.Create(new string('x', Product.ProductNameMaxLength + 1), null, null, 1m, false);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateProduct_GivenNameTooLong_ThrowsAndKeepsValues()
    {
        var product = Product.Create("Chai", null, null, 18m, false);

        var act = () => product.UpdateProduct(new string('x', Product.ProductNameMaxLength + 1), null, null, 19m, true);

        act.Should().Throw<ArgumentOutOfRangeException>();
        product.ProductName.Should().Be("Chai");
        product.UnitPrice.Should().Be(18m);
        product.Discontinued.Should().BeFalse();
    }

    [Fact]
    public void UpdateProduct_ShouldReplaceValues()
    {
        var product = Product.Create("Chai", CategoryId.From(1), SupplierId.From(2), 18m, false);

        product.UpdateProduct("Chang", CategoryId.From(3), null, 19.5m, true);

        product.ProductName.Should().Be("Chang");
        product.CategoryId.Should().Be(CategoryId.From(3));
        product.SupplierId.Should().BeNull();
        product.Discontinued.Should().BeTrue();
        product.UnitPrice.Should().Be(19.5m);
    }

    [Fact]
    public void Create_GivenNegativePrice_Throws()
    {
        var act = () => Product.Create("Chai", null, null, -0.01m, false);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_GivenZeroPrice_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 0m, false);

        product.UnitPrice.Should().Be(0m);
    }

    [Fact]
    public void Create_GivenMaximumPrice_SetsIt()
    {
        var product = Product.Create("Chai", null, null, Product.UnitPriceMax, false);

        product.UnitPrice.Should().Be(922_337_203_685_477.5807m);
    }

    [Fact]
    public void Create_GivenPriceJustOverMaximum_Throws()
    {
        var act = () => Product.Create("Chai", null, null, Product.UnitPriceMax + 0.0001m, false);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateProduct_GivenMaximumPrice_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 18m, false);

        product.UpdateProduct("Chai", null, null, Product.UnitPriceMax, false);

        product.UnitPrice.Should().Be(Product.UnitPriceMax);
    }

    [Fact]
    public void UpdateProduct_GivenPriceJustOverMaximum_ThrowsAndKeepsValues()
    {
        var product = Product.Create("Chai", null, null, 18m, false);

        var act = () => product.UpdateProduct("Chang", null, null, Product.UnitPriceMax + 0.0001m, true);

        act.Should().Throw<ArgumentOutOfRangeException>();
        product.ProductName.Should().Be("Chai");
        product.UnitPrice.Should().Be(18m);
    }

    [Fact]
    public void UpdateProduct_GivenNegativePrice_ThrowsAndKeepsValues()
    {
        var product = Product.Create("Chai", null, null, 18m, false);

        var act = () => product.UpdateProduct("Chang", null, null, -1m, true);

        act.Should().Throw<ArgumentOutOfRangeException>();
        product.ProductName.Should().Be("Chai");
        product.UnitPrice.Should().Be(18m);
    }

    [Fact]
    public void UpdateProduct_GivenBlankName_Throws()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        var act = () => product.UpdateProduct(" ", null, null, 1m, false);

        act.Should().Throw<ArgumentException>();
        product.ProductName.Should().Be("Chai");
    }

    [Fact]
    public void UpdateUnitsInStock_GivenPositive_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        product.UpdateUnitsInStock(10);

        product.UnitsInStock.Should().Be(10);
    }

    [Fact]
    public void UpdateUnitsInStock_GivenNegative_Throws()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        var act = () => product.UpdateUnitsInStock(-1);

        act.Should().Throw<ArgumentOutOfRangeException>();
        product.UnitsInStock.Should().BeNull();
    }

    [Fact]
    public void UpdateUnitsOnOrder_GivenNegative_Throws()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        var act = () => product.UpdateUnitsOnOrder(-1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateUnitsOnOrder_GivenZero_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        product.UpdateUnitsOnOrder(0);

        product.UnitsOnOrder.Should().Be(0);
    }

    [Fact]
    public void UpdateReorderLevel_GivenNegative_Throws()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        var act = () => product.UpdateReorderLevel(-5);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateReorderLevel_GivenPositive_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        product.UpdateReorderLevel(25);

        product.ReorderLevel.Should().Be(25);
    }

    [Fact]
    public void UpdateQuantityPerUnit_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        product.UpdateQuantityPerUnit("10 boxes x 20 bags");

        product.QuantityPerUnit.Should().Be("10 boxes x 20 bags");
    }

    [Fact]
    public void UpdateQuantityPerUnit_GivenMaximumLength_SetsIt()
    {
        var product = Product.Create("Chai", null, null, 1m, false);

        product.UpdateQuantityPerUnit(new string('q', Product.QuantityPerUnitMaxLength));

        product.QuantityPerUnit.Should().HaveLength(30);
    }

    [Fact]
    public void UpdateQuantityPerUnit_GivenTooLong_ThrowsAndKeepsValue()
    {
        var product = Product.Create("Chai", null, null, 1m, false);
        product.UpdateQuantityPerUnit("10 boxes x 20 bags");

        var act = () => product.UpdateQuantityPerUnit(new string('q', Product.QuantityPerUnitMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
        product.QuantityPerUnit.Should().Be("10 boxes x 20 bags");
    }

    [Fact]
    public void ProductErrors_ShouldHaveExpectedCodes()
    {
        ProductErrors.NotFound.Code.Should().Be("Product.NotFound");
        ProductErrors.HasOrders.Code.Should().Be("Product.HasOrders");
        // The reference errors are keyed by the property name, so the API returns them as a validation problem
        ProductErrors.CategoryNotFound.Code.Should().Be("CategoryId");
        ProductErrors.CategoryNotFound.Type.Should().Be(ErrorType.Validation);
        ProductErrors.SupplierNotFound.Code.Should().Be("SupplierId");
        ProductErrors.SupplierNotFound.Type.Should().Be(ErrorType.Validation);
    }
}
