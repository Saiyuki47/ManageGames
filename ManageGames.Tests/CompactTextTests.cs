using ManageGames.Auth;
using ManageGames.Helpers;

namespace ManageGames.Tests;

public sealed class CompactTextTests
{
    [Theory]
    [InlineData("Max", "max")]
    [InlineData(" m ax ", "max")]
    [InlineData("\uFF2D\uFF41\uFF58", "max")]           // full-width
    [InlineData("m\u00A0a\u2003x", "max")]               // no-break and em space
    [InlineData("m\u200Ba\u200Dx\uFEFF", "max")]        // zero-width space and joiner, byte order mark
    [InlineData("\u202Emax\u202C", "max")]               // right-to-left override
    [InlineData("m\tax\n", "max")]
    [InlineData("\uFB01re", "fire")]                      // the ligature "fi"
    [InlineData("Cafe\u0301", "caf\u00E9")]              // e and a combining accent: é
    [InlineData("Ölfaß", "ölfaß")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_IgnoresCaseSpacesInvisibleCharactersAndOtherFormsOfALetter(string? value, string expected)
    {
        Assert.Equal(expected, CompactText.Normalize(value));
    }

    [Fact]
    public void Normalize_CopesWithUnpairedSurrogates()
    {
        Assert.Equal("a\uFFFDb", CompactText.Normalize("A\uD800B"));
        Assert.Equal("\U0001F3AEx", CompactText.Normalize("\U0001F3AE X"));
    }

    [Fact]
    public void UsernameNormalizer_UsesTheCompactForm()
    {
        var normalizer = new UsernameNormalizer();

        Assert.Equal("maxpower", normalizer.NormalizeName(" Max\u00A0Power\u200B"));
        Assert.Null(normalizer.NormalizeName(null));
    }
}
