using Northwind.Domain.Products;

namespace Northwind.Domain.Orders;

// NOTE: Not inheriting from Entity as we have a composite PK
public class OrderDetail : Auditable
{
    public OrderId OrderId { get; private set; }
    public ProductId ProductId { get; private set; }
    public decimal UnitPrice { get; private set; }
    public short Quantity { get; private set; }
    public float Discount { get; private set; }

    public Order? Order { get; private set; }
    public Product Product { get; private set; } = null!;

    private OrderDetail() { }

    // NOTE: orderId is not assigned; EF Core sets the key through the Order navigation when the order is saved
#pragma warning disable IDE0060 // Remove unused parameter
    internal static OrderDetail Create(OrderId orderId, ProductId productId, decimal unitPrice, short quantity, float discount)
#pragma warning restore IDE0060 // Remove unused parameter
    {
        var orderDetail = new OrderDetail
        {
            ProductId = productId,
            UnitPrice = unitPrice,
            Quantity = quantity,
            Discount = discount
        };

        return orderDetail;
    }

    internal void AddQuantity(short quantity)
    {
        // Added in int, so a total outside the short range is rejected rather than wrapping
        var total = Quantity + quantity;
        ThrowIfGreaterThan(total, short.MaxValue, nameof(quantity));
        ThrowIfLessThan(total, short.MinValue, nameof(quantity));

        Quantity = (short)total;
    }
}
