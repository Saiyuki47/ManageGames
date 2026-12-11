namespace ManageGames.Helpers;

/// <summary>
/// Characters that don't belong in a name or a log line: the control characters (tab, line breaks, the escape
/// character that starts terminal sequences, ...) and the Unicode line and paragraph separators.
/// </summary>
public static class ControlCharacters
{
    private const char LineSeparator = (char)0x2028;
    private const char ParagraphSeparator = (char)0x2029;

    public static bool Is(char c)
    {
        return char.IsControl(c) || c is LineSeparator or ParagraphSeparator;
    }

    public static bool AnyIn(string? text)
    {
        return text is not null && text.Any(Is);
    }
}
