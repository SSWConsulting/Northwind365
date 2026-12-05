using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Categories;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class CategoryConfiguration : AuditableConfiguration<Category>
{
    public override void PostConfigure(EntityTypeBuilder<Category> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("CategoryID")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.CategoryName)
            .IsRequired()
            .HasMaxLength(Category.CategoryNameMaxLength);

        builder.Property(e => e.Description)
            .HasColumnType("ntext");

        builder.Property(e => e.Picture)
            .HasColumnType("image");
    }
}
