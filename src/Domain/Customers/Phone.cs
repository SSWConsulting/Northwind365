namespace Northwind.Domain.Customers;

public record Phone : IValueObject
{
    public const int NumberMaxLength = 24;

    public Phone(string phoneNumber)
    {
        // Null is tolerated, as it was before the move to BCL guards
        if (phoneNumber is not null)
            ThrowIfGreaterThan(phoneNumber.Length, NumberMaxLength, nameof(phoneNumber));

        Number = phoneNumber!;
    }

    // Needed for EF Core
    // ReSharper disable once UnusedMember.Local
    private Phone() { }

    public bool IsQueenslandLandLine => Number.StartsWith("07", StringComparison.Ordinal);
    public string Number { get; } = null!;

    public void Deconstruct(out string number)
    {
        number = Number;
    }
}
