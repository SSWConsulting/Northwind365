using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Common;

namespace Northwind.Infrastructure.Persistence.Configuration;

internal static class AddressConfiguration
{
    internal static void BuildAction(ComplexPropertyBuilder<Address> addressBuilder)
    {
        addressBuilder.Property(m => m.Line1).HasMaxLength(Address.Line1MaxLength);
        addressBuilder.Property(m => m.City).HasMaxLength(Address.CityMaxLength);
        addressBuilder.Property(m => m.Region).HasMaxLength(Address.RegionMaxLength);

        addressBuilder.ComplexProperty(m => m.PostalCode,
            builder => builder.Property(m => m.Number).HasMaxLength(PostCode.NumberMaxLength));
        addressBuilder.ComplexProperty(m => m.Country, builder => builder.Property(m => m.Name).HasMaxLength(Country.NameMaxLength));
    }
}
