using Northwind.Domain.Categories;
using Northwind.Domain.Customers;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Supplying;

namespace Northwind.Application.Common.Interfaces;

public interface INorthwindDbContext
{
    DbSet<Category> Categories { get; }

    DbSet<Customer> Customers { get; }

    DbSet<Order> Orders { get; }

    DbSet<Product> Products { get; }

    DbSet<Supplier> Suppliers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
