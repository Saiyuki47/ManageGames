namespace ManageGames.Helpers;

/// <summary>
/// The search of the list pages (games, wishlist, consoles, companies): a substring filter that ignores case and
/// spaces (<see cref="CompactText"/>).
/// </summary>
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

        var normalizedTerm = CompactText.Normalize(term);
        return items.Where(item => CompactText.Normalize(selector(item)).Contains(normalizedTerm, StringComparison.Ordinal)).ToList();
    }
}
