using Bogus;
using Northwind.Domain.Common;
using Northwind.Domain.Supplying;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class SupplierFactory
{
    private static readonly Faker<Supplier> Faker = new Faker<Supplier>().CustomInstantiator(f => Supplier.Create(
        f.Company.CompanyName(0),
        f.Name.FullName(),
        f.Name.JobTitle(),
        Address.Create(
            Truncate(f.Address.StreetAddress(), Address.Line1MaxLength),
            Truncate(f.Address.City(), Address.CityMaxLength),
            Truncate(f.Address.State(), Address.RegionMaxLength),
            new PostCode(Truncate(f.Address.ZipCode(), PostCode.NumberMaxLength)),
            new Country(Truncate(f.Address.Country(), Country.NameMaxLength))
        ),
        f.Phone.PhoneNumber(),
        f.Phone.PhoneNumber(),
        f.Internet.Url()
    ));

    public static Supplier Generate() => Faker.Generate();

    public static IEnumerable<Supplier> Generate(int num) => Faker.Generate(num);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
