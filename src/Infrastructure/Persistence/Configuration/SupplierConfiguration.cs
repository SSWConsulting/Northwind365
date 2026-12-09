using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Supplying;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class SupplierConfiguration : AuditableConfiguration<Supplier>
{
    public override void PostConfigure(EntityTypeBuilder<Supplier> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("SupplierID")
            .ValueGeneratedOnAdd();

        builder.ComplexProperty(e => e.Address, AddressConfiguration.BuildAction);

        builder.Property(e => e.CompanyName)
            .IsRequired()
            .HasMaxLength(Supplier.CompanyNameMaxLength);

        builder.Property(e => e.ContactName)
            .HasMaxLength(Supplier.ContactNameMaxLength);

        builder.Property(e => e.ContactTitle)
            .HasMaxLength(Supplier.ContactTitleMaxLength);

        builder.Property(e => e.Fax)
            .HasMaxLength(Supplier.FaxMaxLength);

        builder.Property(e => e.HomePage)
            .HasColumnType("ntext");

        builder.Property(e => e.Phone)
            .HasMaxLength(Supplier.PhoneMaxLength);

        // builder.HasMany(e => e.Products)
        //     .WithOne(p => p.Supplier)
        //     .HasForeignKey(fk => fk.Id)
        //     .IsRequired();
    }
}