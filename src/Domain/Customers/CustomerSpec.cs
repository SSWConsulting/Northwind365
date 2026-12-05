namespace Northwind.Domain.Customers;

// For more on the Specification Pattern see: https://www.ssw.com.au/rules/use-specification-pattern/
public sealed class CustomerSpec : SingleResultSpecification<Customer>
{
    public static CustomerSpec ById(CustomerId customerId)
    {
        var spec = new CustomerSpec();
        spec.Query
            .Include(c => c.Orders)
            .Where(c => c.Id == customerId);
        return spec;
    }
}
