using ManageGames.Helpers;

namespace ManageGames.Tests;

public sealed class SearchFilterTests
{
    private static readonly string[] Titles = ["Super Mario 64", "Mario Kart", "Zelda"];

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyTerm_ReturnsEverything(string? term)
    {
        Assert.Equal(Titles, SearchFilter.Filter(Titles, term, t => t));
    }

    [Fact]
    public void Term_MatchesIgnoringCaseAndSpaces()
    {
        Assert.Equal(["Super Mario 64", "Mario Kart"], SearchFilter.Filter(Titles, "MARIO", t => t));
        Assert.Equal(["Mario Kart"], SearchFilter.Filter(Titles, "mariokart", t => t));
    }

    [Fact]
    public void NullValues_NeverMatch_AndDoNotThrow()
    {
        string?[] values = [null, "Metroid"];

        Assert.Equal(["Metroid"], SearchFilter.Filter(values, "metroid", v => v!));
    }
}
