namespace Boards.Api.Domain;

internal static class Guard
{
    public static string RequiredText(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{field} is required.");

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException($"{field} must be at most {maxLength} characters.");

        return trimmed;
    }

    public static string? OptionalText(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException($"{field} must be at most {maxLength} characters.");

        return trimmed;
    }

    /// <summary>
    /// Moves <paramref name="item"/> to <paramref name="position"/> inside <paramref name="items"/>
    /// (already ordered, without the item) and renumbers positions 0..n-1.
    /// </summary>
    public static void InsertAt<T>(List<T> items, T item, int position, Action<T, int> setPosition)
    {
        if (position < 0 || position > items.Count)
            throw new DomainException($"Position must be between 0 and {items.Count}.");

        items.Insert(position, item);
        Renumber(items, setPosition);
    }

    public static void Renumber<T>(IEnumerable<T> items, Action<T, int> setPosition)
    {
        var index = 0;
        foreach (var item in items)
            setPosition(item, index++);
    }
}
