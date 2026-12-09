using Bogus;
using Northwind.Domain.Categories;
using Northwind.Domain.Products;
using Northwind.Domain.Supplying;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class ProductFactory
{
    private static readonly Faker<Product> Faker = new Faker<Product>().CustomInstantiator(f => Product.Create(
        f.Commerce.ProductName(),
        null,
        null,
        f.Random.Decimal(),
        f.Random.Bool()
    ));

    public static Product Generate() => Faker.Generate();

    public static IEnumerable<Product> Generate(int num) => Faker.Generate(num);

    /// <summary>
    /// A product with a known name, price, category and supplier. Pass null for a product without them.
    /// </summary>
    public static Product Generate(string productName, decimal? unitPrice, CategoryId? categoryId,
        SupplierId? supplierId, bool discontinued = false) =>
        Product.Create(productName, categoryId, supplierId, unitPrice, discontinued);
}
