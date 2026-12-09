using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers;

/// <summary>
/// The fields that the create and update customer commands share.
/// </summary>
public interface ICustomerCommand
{
    string Id { get; }
    string Address { get; }
    string City { get; }
    string CompanyName { get; }
    string ContactName { get; }
    string ContactTitle { get; }
    string Country { get; }
    string Fax { get; }
    string Phone { get; }
    string PostalCode { get; }
    string Region { get; }
}

/// <summary>
/// The one set of rules for creating and updating a customer, so the two cannot drift apart. Every field must be
/// present because every Customers column is NOT NULL; a missing field is a 400 keyed by the property name rather
/// than a database error or a null reference in the Queensland phone and fax rules. Only the ID and company name
/// must be non-empty; anything else a customer may not have (a fax, a postal code, a region) can be an empty
/// string, so the shared rules reject nothing that either command accepted before.
/// </summary>
internal abstract class CustomerCommandValidator<T> : AbstractValidator<T> where T : ICustomerCommand
{
    protected CustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().MaximumLength(Customer.IdMaxLength);
        RuleFor(x => x.Address).NotNull().MaximumLength(Address.Line1MaxLength);
        RuleFor(x => x.City).NotNull().MaximumLength(Address.CityMaxLength);
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(Customer.CompanyNameMaxLength);
        RuleFor(x => x.ContactName).NotNull().MaximumLength(Customer.ContactNameMaxLength);
        RuleFor(x => x.ContactTitle).NotNull().MaximumLength(Customer.ContactTitleMaxLength);
        RuleFor(x => x.Country).NotNull().MaximumLength(Country.NameMaxLength);
        RuleFor(x => x.Fax).NotNull().MaximumLength(Phone.NumberMaxLength);
        RuleFor(x => x.Phone).NotNull().MaximumLength(Phone.NumberMaxLength);
        RuleFor(x => x.PostalCode).NotNull().MaximumLength(PostCode.NumberMaxLength);
        RuleFor(x => x.Region).NotNull().MaximumLength(Address.RegionMaxLength);
    }
}
