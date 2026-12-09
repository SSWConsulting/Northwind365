using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Territories;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class TerritoryConfiguration : AuditableConfiguration<Territory>
{
    public override void PostConfigure(EntityTypeBuilder<Territory> builder)
    {
        builder.HasKey(e => e.Id)
            .IsClustered(false);

        builder.Property(e => e.Id)
            .HasColumnName("TerritoryID")
            .HasMaxLength(Territory.IdMaxLength)
            .ValueGeneratedNever();

        builder.Property(e => e.RegionId)
            .HasColumnName("RegionID");

        builder.Property(e => e.TerritoryDescription)
            .IsRequired()
            .HasMaxLength(Territory.TerritoryDescriptionMaxLength);

        builder.HasOne(d => d.Region)
            .WithMany(p => p.Territories)
            .HasForeignKey(d => d.RegionId)
            .OnDelete(DeleteBehavior.ClientSetNull)
            .HasConstraintName("FK_Territories_Region");
    }
}