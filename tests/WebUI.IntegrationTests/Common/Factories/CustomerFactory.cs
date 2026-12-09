using Bogus;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class CustomerFactory
{
    private static readonly Faker<Customer> Faker = new Faker<Customer>().CustomInstantiator(f =>
    {
        var id = CustomerId.From(f.Commerce.Ean8());
        var companyName = Truncate(f.Company.CompanyName(0), Customer.CompanyNameMaxLength);
        var contactName = f.Name.FullName();
        var contactTitle = f.Name.JobTitle();
        var address = Address.Create(
            Truncate(f.Address.StreetAddress(), Address.Line1MaxLength),
            Truncate(f.Address.City(), Address.CityMaxLength),
            Truncate(f.Address.State(), Address.RegionMaxLength),
            new PostCode(Truncate(f.Address.ZipCode(), PostCode.NumberMaxLength)),
            new Country(Truncate(f.Address.Country(), Country.NameMaxLength)));

        var customer = Customer.Create(id, companyName, contactName, contactTitle, address,
            new Phone(f.Phone.PhoneNumber()), new Phone(f.Phone.PhoneNumber()));

        // A random address can land in Queensland (Australia, 4xxx postcode); give it Queensland landlines
        if (customer.IsError)
            customer = Customer.Create(id, companyName, contactName, contactTitle, address,
                new Phone(f.Phone.PhoneNumber("07 #### ####")), new Phone(f.Phone.PhoneNumber("07 #### ####")));

        return customer.Value;
    });

    public static Customer Generate() => Faker.Generate();

    public static IEnumerable<Customer> Generate(int num) => Faker.Generate(num);

    /// <summary>
    /// A customer with the given ID and otherwise random details
    /// </summary>
    public static Customer Generate(string id)
    {
        var random = Generate();
        return Customer.Create(CustomerId.From(id), random.CompanyName, random.ContactName, random.ContactTitle,
            random.Address, random.Phone, random.Fax).Value;
    }

    /// <summary>
    /// A customer with an Australian, Queensland postcode address, so the Queensland phone and fax rules apply.
    /// The phone and fax must be Queensland landlines (starting 07), or creating the customer fails.
    /// </summary>
    public static Customer GenerateInQueensland(string phone, string fax)
    {
        var random = Generate();
        var address = Address.Create("1 Queen Street", "Brisbane", "QLD", new PostCode("4000"),
            new Country("Australia"));
        return Customer.Create(random.Id, random.CompanyName, random.ContactName, random.ContactTitle, address,
            new Phone(phone), new Phone(fax)).Value;
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
