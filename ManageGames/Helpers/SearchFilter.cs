namespace ManageGames.Helpers;

/// <summary>The search of the list pages (games, wishlist, consoles, companies): a substring filter that ignores case and spaces.</summary>
public static class SearchFilter
{
    /// <summary>
    /// Returns the items whose selected text contains <paramref name="term"/>, ignoring case
    /// and spaces. An empty/whitespace term matches everything (returns all items).
    /// </summary>
    public static IReadOnlyList<T> Filter<T>(IEnumerable<T> items, string? term, Func<T, string> selector)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return items.ToList();
        }

        var normalizedTerm = Normalize(term);
        return items.Where(item => Normalize(selector(item)).Contains(normalizedTerm, StringComparison.Ordinal)).ToList();
    }

    private static string Normalize(string? value)
    {
        return (value ?? string.Empty).ToLowerInvariant().Replace(" ", string.Empty, StringComparison.Ordinal);
    }
}
