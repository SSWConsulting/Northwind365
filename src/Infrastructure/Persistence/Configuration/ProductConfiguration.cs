using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Products;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class ProductConfiguration : AuditableConfiguration<Product>
{
    public override void PostConfigure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("ProductID")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.CategoryId)
            .HasColumnName("CategoryID");

        builder.Property(e => e.ProductName)
            .IsRequired()
            .HasMaxLength(Product.ProductNameMaxLength);

        builder.Property(e => e.QuantityPerUnit)
            .HasMaxLength(Product.QuantityPerUnitMaxLength);

        builder.Property(e => e.ReorderLevel)
            .HasDefaultValueSql("((0))");

        builder.Property(e => e.SupplierId)
            .HasColumnName("SupplierID");

        builder.Property(e => e.UnitPrice)
            .HasColumnType("money")
            .HasDefaultValueSql("((0))");

        builder.Property(e => e.UnitsInStock)
            .HasDefaultValueSql("((0))");

        builder.Property(e => e.UnitsOnOrder)
            .HasDefaultValueSql("((0))");

        builder.HasOne(e => e.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(d => d.CategoryId);

        builder.HasOne(e => e.Supplier)
            .WithMany(s => s.Products)
            .HasForeignKey(e => e.SupplierId);
    }
}