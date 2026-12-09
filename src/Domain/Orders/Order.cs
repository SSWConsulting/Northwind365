using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.Domain.Employees;
using Northwind.Domain.Products;
using Northwind.Domain.Shipping;

namespace Northwind.Domain.Orders;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct OrderId;

public class Order : AggregateRoot<OrderId>
{
    public const int ShipNameMaxLength = 40;

    public CustomerId CustomerId { get; private set; }
    public EmployeeId? EmployeeId { get; private set; }
    public DateTime? OrderDate { get; private set; }
    public DateTime? RequiredDate { get; private set; }
    public DateTime? ShippedDate { get; private set; }
    public ShipperId? ShipVia { get; private set; }
    public decimal? Freight { get; private set; }
    public string ShipName { get; private set; } = null!;

    public Address ShipAddress { get; private set; } = null!;

    public Customer Customer { get; private set; } = null!;
    public Employee? Employee { get; private set; }
    public Shipper? Shipper { get; private set; }

    private readonly List<OrderDetail> _orderDetails = [];
    public IEnumerable<OrderDetail> OrderDetails => _orderDetails.AsReadOnly();

    private Order() { }

    public static Order Create(CustomerId customerId, EmployeeId? employeeId, DateTime orderDate, DateTime requiredDate,
        DateTime shippedDate, ShipperId shipper, decimal freight, string shipName, Address address)
    {
        // Null is tolerated, as it was before the length guards
        if (customerId.Value is not null)
            ThrowIfGreaterThan(customerId.Value.Length, Customer.IdMaxLength, nameof(customerId));

        if (shipName is not null)
            ThrowIfGreaterThan(shipName.Length, ShipNameMaxLength, nameof(shipName));

        var order = new Order
        {
            CustomerId = customerId,
            EmployeeId = employeeId,
            OrderDate = orderDate,
            RequiredDate = requiredDate,
            ShippedDate = shippedDate,
            ShipVia = shipper,
            Freight = freight,
            ShipName = shipName!,
            ShipAddress = address
        };

        return order;
    }

    public void AddOrderDetails(ProductId productId, decimal unitPrice, short quantity, float discount)
    {
        var existing = _orderDetails.SingleOrDefault(x => x.ProductId == productId);
        if (existing != null)
        {
            existing.AddQuantity(quantity);
        }
        else
        {
            var orderDetail = OrderDetail.Create(Id, productId, unitPrice, quantity, discount);
            _orderDetails.Add(orderDetail);
        }
    }
}
