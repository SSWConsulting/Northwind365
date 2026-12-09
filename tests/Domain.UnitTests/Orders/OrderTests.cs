using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Shipping;

namespace Northwind.Domain.UnitTests.Orders;

public class OrderTests
{
    [Fact]
    public void AddOrderDetails_GivenNewProduct_AddsALine()
    {
        var order = CreateOrder();

        order.AddOrderDetails(ProductId.From(1), 10m, 3, 0.1f);

        var line = order.OrderDetails.Should().ContainSingle().Subject;
        line.ProductId.Should().Be(ProductId.From(1));
        line.UnitPrice.Should().Be(10m);
        line.Quantity.Should().Be(3);
        line.Discount.Should().Be(0.1f);
    }

    [Fact]
    public void AddOrderDetails_GivenSameProductTwice_AddsTheQuantities()
    {
        var order = CreateOrder();

        order.AddOrderDetails(ProductId.From(1), 10m, 3, 0f);
        order.AddOrderDetails(ProductId.From(1), 10m, 2, 0f);

        order.OrderDetails.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(-5)]
    public void AddOrderDetails_GivenTotalOfZeroOrLess_ThrowsAndKeepsQuantity(short quantity)
    {
        var order = CreateOrder();
        order.AddOrderDetails(ProductId.From(1), 10m, 3, 0f);

        var act = () => order.AddOrderDetails(ProductId.From(1), 10m, quantity, 0f);

        act.Should().Throw<ArgumentOutOfRangeException>();
        order.OrderDetails.Should().ContainSingle().Which.Quantity.Should().Be(3);
    }

    [Fact]
    public void AddOrderDetails_GivenDifferentProducts_AddsALineEach()
    {
        var order = CreateOrder();

        order.AddOrderDetails(ProductId.From(1), 10m, 3, 0f);
        order.AddOrderDetails(ProductId.From(2), 12m, 2, 0f);

        order.OrderDetails.Select(d => d.Quantity).Should().Equal(3, 2);
    }

    [Fact]
    public void AddOrderDetails_GivenTotalAboveShortMaxValue_ThrowsAndKeepsQuantity()
    {
        var order = CreateOrder();
        order.AddOrderDetails(ProductId.From(1), 10m, short.MaxValue, 0f);

        var act = () => order.AddOrderDetails(ProductId.From(1), 10m, 1, 0f);

        act.Should().Throw<ArgumentOutOfRangeException>();
        order.OrderDetails.Should().ContainSingle().Which.Quantity.Should().Be(short.MaxValue);
    }

    [Fact]
    public void AddOrderDetails_GivenTotalOfExactlyShortMaxValue_Succeeds()
    {
        var order = CreateOrder();
        order.AddOrderDetails(ProductId.From(1), 10m, short.MaxValue - 1, 0f);

        order.AddOrderDetails(ProductId.From(1), 10m, 1, 0f);

        order.OrderDetails.Should().ContainSingle().Which.Quantity.Should().Be(short.MaxValue);
    }

    private static Order CreateOrder() => Order.Create(
        CustomerId.From("ALFKI"),
        null,
        new DateTime(2026, 1, 1),
        new DateTime(2026, 1, 8),
        new DateTime(2026, 1, 3),
        ShipperId.From(1),
        10m,
        "Alfreds Futterkiste",
        Address.Create("Obere Str. 57", "Berlin", "NA", new PostCode("12209"), new Country("Germany")));
}
