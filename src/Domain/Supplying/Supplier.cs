using Northwind.Domain.Common;
using Northwind.Domain.Products;

namespace Northwind.Domain.Supplying;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct SupplierId;

public class Supplier : AggregateRoot<SupplierId>
{
    public const int CompanyNameMaxLength = 40;
    public const int ContactNameMaxLength = 30;
    public const int ContactTitleMaxLength = 50;
    public const int PhoneMaxLength = 24;
    public const int FaxMaxLength = 24;

    public string CompanyName { get; private set; } = null!;
    public string ContactName { get; private set; } = null!;
    public string ContactTitle { get; private set; } = null!;
    public Address Address { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Fax { get; private set; } = null!;
    public string HomePage { get; private set; } = null!;

    private readonly List<Product> _products = [];
    public IEnumerable<Product> Products => _products.AsReadOnly();

    private Supplier() { }

    public static Supplier Create(string companyName, string contactName, string contactTitle, Address address,
        string phone, string fax, string homePage)
    {
        // Null is tolerated, as it was before the length guards
        if (companyName is not null)
            ThrowIfGreaterThan(companyName.Length, CompanyNameMaxLength, nameof(companyName));

        if (contactName is not null)
            ThrowIfGreaterThan(contactName.Length, ContactNameMaxLength, nameof(contactName));

        if (contactTitle is not null)
            ThrowIfGreaterThan(contactTitle.Length, ContactTitleMaxLength, nameof(contactTitle));

        if (phone is not null)
            ThrowIfGreaterThan(phone.Length, PhoneMaxLength, nameof(phone));

        if (fax is not null)
            ThrowIfGreaterThan(fax.Length, FaxMaxLength, nameof(fax));

        var supplier = new Supplier
        {
            CompanyName = companyName!,
            ContactName = contactName!,
            ContactTitle = contactTitle!,
            Address = address,
            Phone = phone!,
            Fax = fax!,
            HomePage = homePage
        };

        return supplier;
    }
}
