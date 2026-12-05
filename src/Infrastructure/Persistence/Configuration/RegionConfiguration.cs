using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Employees;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class RegionConfiguration : AuditableConfiguration<Region>
{
    public override void PostConfigure(EntityTypeBuilder<Region> builder)
    {
        builder.HasKey(e => e.Id)
            .IsClustered(false);

        builder.Property(e => e.Id)
            .HasColumnName("RegionID")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.RegionDescription)
            .IsRequired()
            .HasMaxLength(50);
    }
}