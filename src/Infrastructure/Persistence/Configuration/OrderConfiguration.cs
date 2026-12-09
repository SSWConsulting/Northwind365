using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Customers;
using Northwind.Domain.Orders;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class OrderConfiguration : AuditableConfiguration<Order>
{
    public override void PostConfigure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("OrderID")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.CustomerId)
            .HasColumnName("CustomerID")
            .HasMaxLength(Customer.IdMaxLength);

        builder.Property(e => e.EmployeeId)
            .HasColumnName("EmployeeID");

        builder.Property(e => e.Freight)
            .HasColumnType("money")
            .HasDefaultValueSql("((0))");

        builder.Property(e => e.OrderDate).HasColumnType("datetime");

        builder.Property(e => e.RequiredDate).HasColumnType("datetime");

        builder.Property(e => e.ShipName).HasMaxLength(Order.ShipNameMaxLength);

        builder.ComplexProperty(e => e.ShipAddress, AddressConfiguration.BuildAction);

        builder.Property(e => e.ShippedDate).HasColumnType("datetime");

        builder.HasOne(e => e.Customer)
            .WithMany(p => p.Orders)
            .HasForeignKey(e => e.CustomerId)
            .IsRequired();

        builder.HasOne(e => e.Employee)
            .WithMany(p => p.Orders)
            .HasForeignKey(e => e.EmployeeId);

        builder.HasOne(d => d.Shipper)
            .WithMany(p => p.Orders)
            .HasForeignKey(d => d.ShipVia)
            .HasConstraintName("FK_Orders_Shippers");
    }
}