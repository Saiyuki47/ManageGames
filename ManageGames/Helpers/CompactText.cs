using System.Globalization;
using System.Text;

namespace ManageGames.Helpers;

/// <summary>
/// The form in which names are compared: Unicode-normalized (NFKC, so the full-width "Ｍａｘ" counts as "Max"),
/// lower case and without any spaces or invisible characters, such as non-breaking or zero-width spaces.
/// "Max", "max", "m ax" and "ｍ​ａｘ" all become "max".
/// </summary>
public static class CompactText
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var text = value;
        // Unicode normalization refuses unpaired surrogates, which no valid text contains; like a decoder, take
        // them as U+FFFD.
        if (text.AsSpan().IndexOfAnyInRange('\uD800', '\uDFFF') >= 0)
        {
            text = string.Concat(text.EnumerateRunes().Select(rune => rune.ToString()));
        }

        var builder = new StringBuilder(text.Length);
        Span<char> buffer = stackalloc char[2];
        foreach (var rune in text.Normalize(NormalizationForm.FormKC).EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.Format or UnicodeCategory.Control)
            {
                continue;
            }
            var length = Rune.ToLowerInvariant(rune).EncodeToUtf16(buffer);
            builder.Append(buffer[..length]);
        }
        return builder.ToString();
    }
}
