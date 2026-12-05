using Northwind.Domain.Common;
using Northwind.Domain.Customers;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Shipping;

namespace Northwind.WebUI.IntegrationTests.Common.Factories;

public static class OrderFactory
{
    /// <summary>
    /// An order from the customer, shipped by the shipper, with one line for the product.
    /// The customer, shipper and product must already be saved so that their IDs are assigned.
    /// </summary>
    public static Order Generate(Customer customer, Shipper shipper, Product product)
    {
        var order = Order.Create(
            customer.Id,
            null,
            new DateTime(2024, 1, 10),
            new DateTime(2024, 1, 20),
            new DateTime(2024, 1, 15),
            shipper.Id,
            12.50m,
            "Test ship name",
            Address.Create("1 Test Street", "Sydney", "NSW", new PostCode("2000"), new Country("Australia")));

        order.AddOrderDetails(product.Id, 10m, 2, 0f);

        return order;
    }
}
