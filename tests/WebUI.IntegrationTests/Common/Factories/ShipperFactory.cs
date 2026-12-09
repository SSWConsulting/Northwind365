using Bogus;
using Northwind.Domain.Shipping;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class ShipperFactory
{
    private static readonly Faker<Shipper> Faker = new Faker<Shipper>().CustomInstantiator(f => Shipper.Create(
        f.Company.CompanyName(0),
        f.Phone.PhoneNumber()
    ));

    public static Shipper Generate() => Faker.Generate();
}
