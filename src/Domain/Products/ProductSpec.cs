namespace Northwind.Domain.Products;

// For more on the Specification Pattern see: https://www.ssw.com.au/rules/use-specification-pattern/
public sealed class ProductSpec : SingleResultSpecification<Product>
{
    public static ProductSpec ById(ProductId productId)
    {
        var spec = new ProductSpec();
        spec.Query.Where(p => p.Id == productId);
        return spec;
    }
}
