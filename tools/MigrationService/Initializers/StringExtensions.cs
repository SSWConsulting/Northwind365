namespace MigrationService.Initializers;

internal static class StringExtensions
{
    private const string Ellipsis = "…";

    /// <summary>
    /// Same result as Humanizer's default <c>Truncate(length)</c> (fixed length, '…' counted in the length),
    /// which the seed data used before Humanizer stopped arriving transitively.
    /// </summary>
    public static string Truncate(this string value, int length)
    {
        if (value.Length <= length)
            return value;

        return string.Concat(value.AsSpan(0, length - Ellipsis.Length), Ellipsis);
    }
}
