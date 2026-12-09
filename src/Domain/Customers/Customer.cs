using Northwind.Domain.Common;
using Northwind.Domain.Orders;

namespace Northwind.Domain.Customers;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<string>]
public readonly partial struct CustomerId;

public class Customer : AggregateRoot<CustomerId>
{
    public const int IdMaxLength = 10;
    public const int CompanyNameMaxLength = 40;
    public const int ContactNameMaxLength = 30;
    public const int ContactTitleMaxLength = 50;

    private readonly List<Order> _orders = [];

    private Customer() { }

    /// <summary>
    /// Creates a customer, or returns <see cref="CustomerErrors.PhoneNotInQueensland"/> and
    /// <see cref="CustomerErrors.FaxNotInQueensland"/> when a Queensland customer's numbers break the same rule
    /// <see cref="UpdatePhone"/> and <see cref="UpdateFax"/> enforce. A customer may have no phone or no fax (an
    /// empty number), and the rule applies only to a number that is present.
    /// </summary>
    public static ErrorOr<Customer> Create(CustomerId customerId, string companyName, string contactName,
        string contactTitle, Address address, Phone phone, Phone fax)
    {
        // Null is tolerated, as it was before the move to BCL guards
        if (customerId.Value is not null)
            ThrowIfGreaterThan(customerId.Value.Length, IdMaxLength, nameof(customerId));

        ThrowIfCompanyNameTooLong(companyName);

        var customer = new Customer { Id = customerId, CompanyName = companyName };

        // The address first, as it decides whether the Queensland phone and fax rules apply
        customer.UpdateAddress(address);
        customer.UpdateContact(contactName, contactTitle);

        var phoneResult = customer.UpdatePhone(phone);
        var faxResult = customer.UpdateFax(fax);

        List<Error> errors = [.. phoneResult.ErrorsOrEmptyList, .. faxResult.ErrorsOrEmptyList];
        if (errors.Count > 0)
            return errors;

        customer.AddDomainEvent(new CustomerCreatedEvent(customer.Id));

        return customer;
    }

    public string CompanyName { get; private set; } = null!;
    public string ContactName { get; private set; } = null!;
    public string ContactTitle { get; private set; } = null!;

    public Address Address { get; private set; } = null!;

    public Phone Phone { get; private set; } = null!;
    public Phone Fax { get; private set; } = null!;

    public IEnumerable<Order> Orders => _orders.AsReadOnly();

    public void UpdateAddress(Address address)
    {
        Address = address;
    }

    public void UpdateContact(string contactName, string contactTitle)
    {
        // Null is tolerated, as it was before the move to BCL guards
        if (contactName is not null)
            ThrowIfGreaterThan(contactName.Length, ContactNameMaxLength, nameof(contactName));

        if (contactTitle is not null)
            ThrowIfGreaterThan(contactTitle.Length, ContactTitleMaxLength, nameof(contactTitle));

        ContactName = contactName!;
        ContactTitle = contactTitle!;
    }

    /// <summary>
    /// Sets the phone. For a Queensland customer a phone that is present must be a Queensland land line; an empty
    /// phone is accepted.
    /// </summary>
    public ErrorOr<Success> UpdatePhone(Phone phone)
    {
        if (IsInQueensland && phone.HasNumber && !phone.IsQueenslandLandLine)
            return CustomerErrors.PhoneNotInQueensland;

        Phone = phone;

        return Result.Success;
    }

    /// <summary>
    /// Sets the fax. For a Queensland customer a fax that is present must be a Queensland land line; an empty fax
    /// is accepted.
    /// </summary>
    public ErrorOr<Success> UpdateFax(Phone fax)
    {
        if (IsInQueensland && fax.HasNumber && !fax.IsQueenslandLandLine)
            return CustomerErrors.FaxNotInQueensland;

        Fax = fax;

        return Result.Success;
    }

    public void UpdateCompanyName(string companyName)
    {
        ThrowIfNullOrWhiteSpace(companyName);
        ThrowIfCompanyNameTooLong(companyName);
        CompanyName = companyName;
    }

    // Create has always accepted a null company name, so null is tolerated here
    private static void ThrowIfCompanyNameTooLong(string companyName)
    {
        if (companyName is not null)
            ThrowIfGreaterThan(companyName.Length, CompanyNameMaxLength, nameof(companyName));
    }

    public bool CanDelete()
    {
        return _orders.Count == 0;
    }

    private bool IsInQueensland => Address.Country.IsAustralia && Address.PostalCode.IsQueenslandPostCode;
}
