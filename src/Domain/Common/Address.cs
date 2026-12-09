namespace Northwind.Domain.Common;

public record Address : IValueObject
{
    public const int Line1MaxLength = 60;
    public const int CityMaxLength = 50;
    public const int RegionMaxLength = 100;

    // NOTE: Need to use a static method as EF does not support complex type injection via constructors
    // https://github.com/dotnet/efcore/issues/31621
    public static Address Create(string line1, string city, string region, PostCode postalCode, Country country)
    {
        // Null is tolerated, as it was before the move to BCL guards
        if (line1 is not null)
            ThrowIfGreaterThan(line1.Length, Line1MaxLength, nameof(line1));

        if (city is not null)
            ThrowIfGreaterThan(city.Length, CityMaxLength, nameof(city));

        if (region is not null)
            ThrowIfGreaterThan(region.Length, RegionMaxLength, nameof(region));

        var address = new Address
        {
            Line1 = line1!,
            City = city!,
            Region = region!,
            PostalCode = postalCode,
            Country = country
        };

        return address;
    }

    private Address() { }

    public required string Line1 { get; init; }
    public required string City { get; init; }
    public required string Region { get; init; }
    public required PostCode PostalCode { get; init; }
    public required Country Country { get; init; }
}
