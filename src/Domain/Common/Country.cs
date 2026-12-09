namespace Northwind.Domain.Common;

public record Country : IValueObject
{
    public const int NameMaxLength = 100;

    public Country(string countryName)
    {
        // Null is tolerated, as it was before the move to BCL guards
        if (countryName is not null)
            ThrowIfGreaterThan(countryName.Length, NameMaxLength, nameof(countryName));

        Name = countryName!;
    }

    // Needed for EF Core
    // ReSharper disable once UnusedMember.Local
    private Country() { }

    public bool IsAustralia => Name.Equals("Australia", StringComparison.OrdinalIgnoreCase);
    public string Name { get; } = null!;

    public void Deconstruct(out string name)
    {
        name = Name;
    }
}
