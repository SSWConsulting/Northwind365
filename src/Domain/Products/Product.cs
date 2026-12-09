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
        var product = new Product { UnitPrice = unitPrice };

        product.UpdateProduct(productName, categoryId, supplierId, discontinued);

        return product;
    }

    public void UpdateProduct(string productName, CategoryId? categoryId, SupplierId? supplierId,
        bool discontinued)
    {
        ThrowIfNullOrWhiteSpace(productName);
        ProductName = productName;
        CategoryId = categoryId;
        SupplierId = supplierId;
        Discontinued = discontinued;
    }

    public void UpdateQuantityPerUnit(string description)
    {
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
