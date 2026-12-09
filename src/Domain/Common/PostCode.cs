namespace Northwind.Domain.Common;

public record PostCode : IValueObject
{
    public const int NumberMaxLength = 10;

    public PostCode(string postCode)
    {
        // Null is tolerated, as it was before the move to BCL guards
        if (postCode is not null)
            ThrowIfGreaterThan(postCode.Length, NumberMaxLength, nameof(postCode));

        Number = postCode!;
    }

    // Needed for EF Core
    // ReSharper disable once UnusedMember.Local
    private PostCode() { }

    public bool IsQueenslandPostCode => Number.StartsWith('4');
    public string Number { get; } = null!;

    public void Deconstruct(out string number)
    {
        number = Number;
    }
}
