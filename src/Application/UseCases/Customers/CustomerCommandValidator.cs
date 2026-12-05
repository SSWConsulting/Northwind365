using static Northwind.Application.UseCases.Customers.CustomerValidationRules;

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
/// than a database error or a null reference in the Queensland phone and fax rules. The fields a customer may not
/// have (a region, say) can be an empty string.
/// </summary>
internal abstract class CustomerCommandValidator<T> : AbstractValidator<T> where T : ICustomerCommand
{
    protected CustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().MaximumLength(IdMaxLength);
        RuleFor(x => x.Address).NotNull().MaximumLength(AddressMaxLength);
        RuleFor(x => x.City).NotNull().MaximumLength(CityMaxLength);
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(CompanyNameMaxLength);
        RuleFor(x => x.ContactName).NotNull().MaximumLength(ContactNameMaxLength);
        RuleFor(x => x.ContactTitle).NotNull().MaximumLength(ContactTitleMaxLength);
        RuleFor(x => x.Country).NotNull().MaximumLength(CountryMaxLength);
        RuleFor(x => x.Fax).NotEmpty().MaximumLength(PhoneMaxLength);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(PhoneMaxLength);
        RuleFor(x => x.PostalCode).NotEmpty().MaximumLength(PostalCodeMaxLength);
        RuleFor(x => x.Region).NotNull().MaximumLength(RegionMaxLength);
    }
}
