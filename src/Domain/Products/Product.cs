using Northwind.Domain.Categories;
using Northwind.Domain.Orders;
using Northwind.Domain.Supplying;

namespace Northwind.Domain.Products;

// For strongly typed IDs, check out the rule: https://www.ssw.com.au/rules/do-you-use-strongly-typed-ids/
[ValueObject<int>]
public readonly partial struct ProductId;

public class Product : AggregateRoot<ProductId>
{
    public const int ProductNameMaxLength = 40;
    public const int QuantityPerUnitMaxLength = 30;

    // The largest value a SQL Server money column holds
    public const decimal UnitPriceMax = 922_337_203_685_477.5807m;

    public string ProductName { get; private set; } = null!;
    public SupplierId? SupplierId { get; private set; }
    public CategoryId? CategoryId { get; private set; }
    public string? QuantityPerUnit { get; private set; }
    public decimal? UnitPrice { get; private set; }
    public short? UnitsInStock { get; private set; }
    public short? UnitsOnOrder { get; private set; }
    public short? ReorderLevel { get; private set; }
    public bool Discontinued { get; private set; }

    public Category? Category { get; private set; }
    public Supplier? Supplier { get; private set; }

    private readonly List<OrderDetail> _orderDetails = [];

    public IEnumerable<OrderDetail> OrderDetails => _orderDetails.AsReadOnly();

    private Product() { }

    public static Product Create(string productName, CategoryId? categoryId, SupplierId? supplierId,
        decimal? unitPrice, bool discontinued)
    {
        var product = new Product();

        product.UpdateProduct(productName, categoryId, supplierId, unitPrice, discontinued);

        return product;
    }

    public void UpdateProduct(string productName, CategoryId? categoryId, SupplierId? supplierId,
        decimal? unitPrice, bool discontinued)
    {
        ThrowIfNullOrWhiteSpace(productName);
        ThrowIfGreaterThan(productName.Length, ProductNameMaxLength, nameof(productName));
        if (unitPrice is { } price)
        {
            ThrowIfNegative(price, nameof(unitPrice));
            ThrowIfGreaterThan(price, UnitPriceMax, nameof(unitPrice));
        }

        ProductName = productName;
        CategoryId = categoryId;
        SupplierId = supplierId;
        UnitPrice = unitPrice;
        Discontinued = discontinued;
    }

    public void UpdateQuantityPerUnit(string description)
    {
        // Null is tolerated, as the column is nullable
        if (description is not null)
            ThrowIfGreaterThan(description.Length, QuantityPerUnitMaxLength, nameof(description));

        QuantityPerUnit = description;
    }

    public void UpdateUnitsInStock(short s)
    {
        ThrowIfNegative(s);
        UnitsInStock = s;
    }

    public void UpdateUnitsOnOrder(short s)
    {
        ThrowIfNegative(s);
        UnitsOnOrder = s;
    }

    public void UpdateReorderLevel(short s)
    {
        ThrowIfNegative(s);
        ReorderLevel = s;
    }
}
