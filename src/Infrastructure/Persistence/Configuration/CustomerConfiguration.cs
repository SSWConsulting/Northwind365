using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Customers;

namespace Northwind.Infrastructure.Persistence.Configuration;

public class CustomerConfiguration : AuditableConfiguration<Customer>
{
    public override void PostConfigure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(e => e.Id)
            .HasColumnName("CustomerID")
            .HasMaxLength(Customer.IdMaxLength)
            .ValueGeneratedNever();

        builder.ComplexProperty(e => e.Address, AddressConfiguration.BuildAction);

        builder.Property(e => e.CompanyName)
            .IsRequired()
            .HasMaxLength(Customer.CompanyNameMaxLength);

        builder.Property(e => e.ContactName).HasMaxLength(Customer.ContactNameMaxLength);

        builder.Property(e => e.ContactTitle).HasMaxLength(Customer.ContactTitleMaxLength);

        builder.ComplexProperty(e => e.Fax, faxBuilder => faxBuilder.Property(m => m.Number).HasMaxLength(Phone.NumberMaxLength));

        builder.ComplexProperty(e => e.Phone, phoneBuilder => phoneBuilder.Property(m => m.Number).HasMaxLength(Phone.NumberMaxLength));

        // The Customer-to-Orders relationship (foreign key Order.CustomerId) is configured once, in OrderConfiguration
    }
}
