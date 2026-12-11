using System.Globalization;
using System.Text;

namespace ManageGames.Helpers;

/// <summary>
/// A text in a log message that may come from outside: names, request paths, and the titles, regions and
/// addresses that the cover sources send. Control characters (see <see cref="ControlCharacters"/>) and the
/// characters that change the direction of text are written as <c>\uXXXX</c>, so such a text can't fake log
/// lines, send escape sequences to a terminal or turn text around in a log viewer. Strings and addresses convert
/// to it on their own, so the log messages take it instead of <see cref="string"/>.
/// </summary>
public readonly record struct LogText(string? Value)
{
    public static implicit operator LogText(string? value)
    {
        return new LogText(value);
    }

    public static implicit operator LogText(Uri? value)
    {
        return new LogText(value?.ToString());
    }

    public override string ToString()
    {
        return Escape(Value);
    }

    /// <summary>The text as it goes into the log; null becomes "(null)", as the logging formatters write it.</summary>
    public static string Escape(string? text)
    {
        if (text is null)
        {
            return "(null)";
        }
        if (!text.Any(NeedsEscaping))
        {
            return text;
        }

        var escaped = new StringBuilder(text.Length + 16);
        foreach (var c in text)
        {
            if (NeedsEscaping(c))
            {
                escaped.Append('\\').Append('u').Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
            else
            {
                escaped.Append(c);
            }
        }
        return escaped.ToString();
    }

    private static bool NeedsEscaping(char c)
    {
        return ControlCharacters.Is(c) || IsBidiControl(c);
    }

    // The characters with the Unicode property Bidi_Control: marks, embeddings, overrides and isolates.
    private static bool IsBidiControl(char c)
    {
        return c is (char)0x061C or (char)0x200E or (char)0x200F
            or >= (char)0x202A and <= (char)0x202E
            or >= (char)0x2066 and <= (char)0x2069;
    }
}
