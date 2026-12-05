using Bogus;
using Northwind.Domain.Common;
using Northwind.Domain.Customers;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class CustomerFactory
{
    private static readonly Faker<Customer> Faker = new Faker<Customer>().CustomInstantiator(f => Customer.Create(
        CustomerId.From(f.Commerce.Ean8()),
        f.Company.CompanyName(0),
        f.Name.FullName(),
        f.Name.JobTitle(),
        Address.Create(
            f.Address.StreetAddress(),
            f.Address.City(),
            f.Address.State(),
            new PostCode(f.Address.ZipCode()),
            new Country(Truncate(f.Address.Country(), Country.NameMaxLength))
        ),
        new Phone(f.Phone.PhoneNumber()),
        new Phone(f.Phone.PhoneNumber())
    ));

    public static Customer Generate() => Faker.Generate();

    public static IEnumerable<Customer> Generate(int num) => Faker.Generate(num);

    /// <summary>
    /// A customer with the given ID and otherwise random details
    /// </summary>
    public static Customer Generate(string id)
    {
        var random = Generate();
        return Customer.Create(CustomerId.From(id), random.CompanyName, random.ContactName, random.ContactTitle,
            random.Address, random.Phone, random.Fax);
    }

    /// <summary>
    /// A customer with an Australian, Queensland postcode address, so the Queensland phone and fax rules apply.
    /// </summary>
    public static Customer GenerateInQueensland(string phone, string fax)
    {
        var random = Generate();
        var address = Address.Create("1 Queen Street", "Brisbane", "QLD", new PostCode("4000"),
            new Country("Australia"));
        return Customer.Create(random.Id, random.CompanyName, random.ContactName, random.ContactTitle, address,
            new Phone(phone), new Phone(fax));
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
