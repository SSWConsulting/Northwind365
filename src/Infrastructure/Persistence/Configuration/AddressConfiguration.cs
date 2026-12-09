using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Northwind.Domain.Common;

namespace Northwind.Infrastructure.Persistence.Configuration;

internal static class AddressConfiguration
{
    internal static void BuildAction(ComplexPropertyBuilder<Address> addressBuilder)
    {
        addressBuilder.Property(m => m.Line1).HasMaxLength(Address.Line1MaxLength);
        // The city, region and country columns are wider than the domain limits (Address.CityMaxLength,
        // Address.RegionMaxLength, Country.NameMaxLength). They stay as they are, so no migration is needed
        addressBuilder.Property(m => m.City).HasMaxLength(50);
        addressBuilder.Property(m => m.Region).HasMaxLength(100);

        addressBuilder.ComplexProperty(m => m.PostalCode,
            builder => builder.Property(m => m.Number).HasMaxLength(PostCode.NumberMaxLength));
        addressBuilder.ComplexProperty(m => m.Country, builder => builder.Property(m => m.Name).HasMaxLength(100));
    }
}
