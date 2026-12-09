using Microsoft.EntityFrameworkCore;
using Northwind.Application.Common.Interfaces;
using Northwind.Domain.Categories;
using Northwind.Domain.Common.Interfaces;
using Northwind.Domain.Customers;
using Northwind.Domain.Employees;
using Northwind.Domain.Orders;
using Northwind.Domain.Products;
using Northwind.Domain.Regions;
using Northwind.Domain.Shipping;
using Northwind.Domain.Supplying;
using Northwind.Domain.Territories;
using Northwind.Infrastructure.Persistence.Configuration;

namespace Northwind.Infrastructure.Persistence;

// NOTE: The constructor only takes options. Interceptors are added in DependencyInjection.AddInfrastructure.
public class NorthwindDbContext(DbContextOptions<NorthwindDbContext> options)
    : DbContext(options), INorthwindDbContext
{
    public DbSet<Category> Categories => AggregateRootSet<Category>();

    public DbSet<Customer> Customers => AggregateRootSet<Customer>();

    public DbSet<Employee> Employees => AggregateRootSet<Employee>();

    public DbSet<EmployeeTerritory> EmployeeTerritories => Set<EmployeeTerritory>();

    public DbSet<OrderDetail> OrderDetails => Set<OrderDetail>();

    public DbSet<Order> Orders => AggregateRootSet<Order>();

    public DbSet<Product> Products => AggregateRootSet<Product>();

    public DbSet<Region> Region => AggregateRootSet<Region>();

    public DbSet<Shipper> Shippers => AggregateRootSet<Shipper>();

    public DbSet<Supplier> Suppliers => AggregateRootSet<Supplier>();

    public DbSet<Territory> Territories => AggregateRootSet<Territory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Only this context's configurations: the identity context lives in the same assembly
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NorthwindDbContext).Assembly,
            type => type.Namespace == typeof(CategoryConfiguration).Namespace);

        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        configurationBuilder.RegisterAllInVogenEfCoreConverters();
    }

    private DbSet<T> AggregateRootSet<T>() where T : class, IAggregateRoot => Set<T>();
}
