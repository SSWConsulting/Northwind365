using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Shipping;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class ShipperConfiguration : AuditableConfiguration<Shipper>
{
    public override void PostConfigure(EntityTypeBuilder<Shipper> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("ShipperID")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.CompanyName)
            .IsRequired()
            .HasMaxLength(Shipper.CompanyNameMaxLength);

        builder.Property(e => e.Phone)
            .HasMaxLength(Shipper.PhoneMaxLength);
    }
}