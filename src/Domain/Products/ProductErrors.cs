namespace Northwind.Domain.Products;

public static class ProductErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "Product.NotFound",
        "Product is not found");

    public static readonly Error HasOrders = Error.Conflict(
        "Product.HasOrders",
        "There are existing orders associated with this product.");

    // NOTE: The code is the property name, so the error is returned as a 400 validation problem keyed by 'CategoryId'
    public static readonly Error CategoryNotFound = Error.Validation(
        "CategoryId",
        "Category is not found");

    // NOTE: The code is the property name, so the error is returned as a 400 validation problem keyed by 'SupplierId'
    public static readonly Error SupplierNotFound = Error.Validation(
        "SupplierId",
        "Supplier is not found");
}
