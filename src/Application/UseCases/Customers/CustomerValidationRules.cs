using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.Application.UseCases.Customers;

/// <summary>
/// Field limits shared by the create and update customer validators. They match the domain guards and the
/// database columns, so over-long input is rejected with a 400 rather than failing in the domain or database.
/// </summary>
internal static class CustomerValidationRules
{
    public const int AddressMaxLength = 60;
    public const int CityMaxLength = 15;
    public const int ContactNameMaxLength = 30;
    // Stricter than the domain guard and column (50), as the validators have always been
    public const int ContactTitleMaxLength = 30;
    public const int CountryMaxLength = Country.NameMaxLength;
    public const int PostalCodeMaxLength = 10;
    public const int RegionMaxLength = 15;
    public const int PhoneMaxLength = Phone.NumberMaxLength;
    public const int IdMaxLength = Customer.IdMaxLength;
    public const int CompanyNameMaxLength = Customer.CompanyNameMaxLength;
}
