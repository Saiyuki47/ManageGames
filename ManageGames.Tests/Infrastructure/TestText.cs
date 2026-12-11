namespace ManageGames.Tests.Infrastructure;

/// <summary>Other ways of writing the same text, for the look-alike checks.</summary>
public static class TestText
{
    /// <summary>The full-width forms of the ASCII letters, digits and signs, e.g. "ｕｓｅｒ-１" for "user-1".</summary>
    public static string ToFullWidth(string text)
    {
        return string.Concat(text.Select(c => c is > ' ' and <= '~' ? (char)(c - '!' + '\uFF01') : c));
    }
}
