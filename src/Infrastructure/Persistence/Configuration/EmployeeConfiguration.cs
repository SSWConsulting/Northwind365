using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Employees;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class EmployeeConfiguration : AuditableConfiguration<Employee>
{
    public override void PostConfigure(EntityTypeBuilder<Employee> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("EmployeeID")
            .ValueGeneratedOnAdd();

        builder.Property(e => e.BirthDate)
            .HasColumnType("datetime");

        builder.ComplexProperty(e => e.Address, AddressConfiguration.BuildAction);

        builder.Property(e => e.Extension)
            .HasMaxLength(Employee.ExtensionMaxLength);

        builder.Property(e => e.FirstName)
            .IsRequired()
            .HasMaxLength(Employee.FirstNameMaxLength);

        builder.Property(e => e.HireDate)
            .HasColumnType("datetime");

        builder.Property(e => e.HomePhone)
            .HasMaxLength(Employee.HomePhoneMaxLength);

        builder.Property(e => e.LastName)
            .IsRequired()
            .HasMaxLength(Employee.LastNameMaxLength);

        builder.Property(e => e.Notes)
            .HasColumnType("ntext");

        builder.Property(e => e.Photo)
            .HasColumnType("image");

        builder.Property(e => e.PhotoPath)
            .HasMaxLength(Employee.PhotoPathMaxLength);

        builder.Property(e => e.Title)
            .HasMaxLength(Employee.TitleMaxLength);

        builder.Property(e => e.TitleOfCourtesy)
            .HasMaxLength(Employee.TitleOfCourtesyMaxLength);

        builder.HasOne(d => d.Manager)
            .WithMany(p => p.DirectReports)
            .HasForeignKey(d => d.ReportsTo)
            .HasConstraintName("FK_Employees_Employees");

        builder.HasMany(e => e.Territories)
            .WithMany(e => e.Employees)
            .UsingEntity<EmployeeTerritory>();
    }
}