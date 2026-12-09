using Northwind.Domain.Orders;

namespace Northwind.Domain.Shipping;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct ShipperId;

public class Shipper : AggregateRoot<ShipperId>
{
    public const int CompanyNameMaxLength = 40;
    public const int PhoneMaxLength = 24;

    public string CompanyName { get; private set; } = null!;
    public string Phone { get; private set; } = null!;

    private readonly List<Order> _orders = [];

    public IEnumerable<Order> Orders => _orders.AsReadOnly();

    private Shipper() { }

    public static Shipper Create(string companyName, string phoneNumber)
    {
        // Null is tolerated, as it was before the length guards
        if (companyName is not null)
            ThrowIfGreaterThan(companyName.Length, CompanyNameMaxLength, nameof(companyName));

        if (phoneNumber is not null)
            ThrowIfGreaterThan(phoneNumber.Length, PhoneMaxLength, nameof(phoneNumber));

        var shipper = new Shipper { CompanyName = companyName!, Phone = phoneNumber! };
        return shipper;
    }
}
