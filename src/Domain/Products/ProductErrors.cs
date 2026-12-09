namespace Northwind.Domain.Products;

public static class ProductErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "Product.NotFound",
        "Product is not found");

    public static readonly Error HasOrders = Error.Conflict(
        "Product.HasOrders",
        "There are existing orders associated with this product.");
}
