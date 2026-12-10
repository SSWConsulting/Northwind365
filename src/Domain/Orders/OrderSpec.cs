using Northwind.Domain.Customers;
using Northwind.Domain.Products;

namespace Northwind.Domain.Orders;

// For more on the Specification Pattern see: https://www.ssw.com.au/rules/use-specification-pattern/
public sealed class OrderSpec : Specification<Order>
{
    public static OrderSpec NewestFirst()
    {
        var spec = new OrderSpec();
        spec.Query
            .OrderByDescending(o => o.OrderDate)
            .ThenByDescending(o => o.Id);
        return spec;
    }

    public static OrderSpec ByCustomerId(CustomerId customerId)
    {
        var spec = new OrderSpec();
        spec.Query.Where(o => o.CustomerId == customerId);
        return spec;
    }

    public static OrderSpec ContainingProduct(ProductId productId)
    {
        var spec = new OrderSpec();
        spec.Query.Where(o => o.OrderDetails.Any(od => od.ProductId == productId));
        return spec;
    }
}
