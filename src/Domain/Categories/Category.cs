using Northwind.Domain.Products;

namespace Northwind.Domain.Categories;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct CategoryId;

public class Category : AggregateRoot<CategoryId>
{
    public const int CategoryNameMaxLength = 15;

    private readonly List<Product> _products = [];

    private Category() { } // Needed for EF Core

    public static Category Create(string categoryName, string description, byte[] picture)
    {
        return new Category { CategoryName = categoryName, Description = description, Picture = picture };
    }

    public string CategoryName { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public byte[] Picture { get; private set; } = null!;

    public IReadOnlyList<Product> Products => _products.AsReadOnly();
}
