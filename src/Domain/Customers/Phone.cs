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

    /// <summary>
    /// False when there is no number: null, empty or white space. A customer may have no phone or fax, so rules
    /// about the number apply only when this is true.
    /// </summary>
    public bool HasNumber => !string.IsNullOrWhiteSpace(Number);

    public bool IsQueenslandLandLine => Number?.StartsWith("07", StringComparison.Ordinal) ?? false;
    public string Number { get; } = null!;

    public void Deconstruct(out string number)
    {
        number = Number;
    }
}
