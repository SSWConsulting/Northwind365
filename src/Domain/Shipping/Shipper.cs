using Northwind.Domain.Orders;

namespace Northwind.Domain.Shipping;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct ShipperId;

public class Shipper : AggregateRoot<ShipperId>
{
    public string CompanyName { get; private set; } = null!;
    public string Phone { get; private set; } = null!;

    private readonly List<Order> _orders = [];

    public IEnumerable<Order> Orders => _orders.AsReadOnly();

    private Shipper() { }

    public static Shipper Create(string companyName, string phoneNumber)
    {
        var shipper = new Shipper { CompanyName = companyName, Phone = phoneNumber };
        return shipper;
    }
}
