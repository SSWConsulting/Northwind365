using Bogus;
using Northwind.Domain.Categories;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class CategoryFactory
{
    private static readonly Faker<Category> Faker = new Faker<Category>().CustomInstantiator(f => Category.Create(
        f.Commerce.Categories(1)[0],
        f.Lorem.Sentence(10),
        f.Random.Bytes(5)
    ));

    public static Category Generate() => Faker.Generate();

    public static IEnumerable<Category> Generate(int num) => Faker.Generate(num);

    public static Category Generate(string categoryName) =>
        Category.Create(categoryName, new Faker().Lorem.Sentence(10), new Faker().Random.Bytes(5));
}
