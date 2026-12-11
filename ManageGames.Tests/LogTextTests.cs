using System.Globalization;
using ManageGames.Auth;
using ManageGames.Helpers;
using ManageGames.Services.Covers;
using ManageGames.Tests.Infrastructure;
using Microsoft.Extensions.Logging;

namespace ManageGames.Tests;

public sealed class LogTextTests
{
    [Theory]
    [InlineData(0x00)]   // null character
    [InlineData(0x09)]   // tab
    [InlineData(0x0A)]   // line feed
    [InlineData(0x0D)]   // carriage return
    [InlineData(0x1B)]   // escape, which starts terminal sequences
    [InlineData(0x7F)]   // delete
    [InlineData(0x85)]   // next line
    [InlineData(0x9B)]   // control sequence introducer
    [InlineData(0x2028)] // line separator
    [InlineData(0x2029)] // paragraph separator
    [InlineData(0x061C)] // Arabic letter mark
    [InlineData(0x200F)] // right-to-left mark
    [InlineData(0x202E)] // right-to-left override
    [InlineData(0x2066)] // left-to-right isolate
    [InlineData(0x2069)] // pop directional isolate
    public void Escape_WritesControlCharactersAsTheirCode(int character)
    {
        Assert.Equal($"a{Escaped(character)}b", LogText.Escape($"a{(char)character}b"));
    }

    [Fact]
    public void Escape_KeepsOrdinaryText()
    {
        string[] texts =
        [
            "Super Mario Bros. 3",
            "Pokémon Karmesin – ポケモン",
            @"C:\Games\Zelda <Ocarina> & ""Majora""",
            // A no-break space, a narrow no-break space and an emoji family joined by a zero-width joiner.
            $"Mario{(char)0x00A0}Kart{(char)0x202F}8 👨{(char)0x200D}👩",
        ];

        foreach (var text in texts)
        {
            Assert.Equal(text, LogText.Escape(text));
        }
    }

    [Fact]
    public void NullTexts_AreWrittenAsTheFormattersWriteThem()
    {
        Assert.Equal("(null)", LogText.Escape(null));
        Assert.Equal("(null)", default(LogText).ToString());
        Assert.Equal("(null)", ((LogText)(string?)null).ToString());
    }

    [Fact]
    public void StringsAndAddresses_ConvertToEscapedTexts()
    {
        LogText name = $"Zelda{(char)0x0A}";
        // Uri keeps raw control characters, and its ToString() returns them as they are.
        LogText address = new Uri($"https://example.com/a.png?x={(char)0x1B}[2J");

        Assert.Equal($"Zelda{Escaped(0x0A)}", name.ToString());
        Assert.Equal($"https://example.com/a.png?x={Escaped(0x1B)}[2J", address.ToString());
    }

    [Fact]
    public void LogMessages_WriteTheEscapedTexts()
    {
        var logs = new CapturingLoggerProvider();
        using (var loggers = LoggerFactory.Create(builder => builder.AddProvider(logs)))
        {
            var logger = loggers.CreateLogger("Test");
            logger.CoverSearchTimedOut($"Zelda{(char)0x0A}warn: forged");
            logger.LoginFailed($"eve{(char)0x1B}[2J", "192.0.2.1");
        }

        string[] expected =
        [
            $"The cover search for 'Zelda{Escaped(0x0A)}warn: forged' took too long and was stopped.",
            $"Failed login for 'eve{Escaped(0x1B)}[2J' from 192.0.2.1.",
        ];
        Assert.Equal(expected, logs.Messages);
    }

    // How LogText writes a character: a backslash, the letter u and four hexadecimal digits.
    private static string Escaped(int character)
    {
        return "\\u" + character.ToString("X4", CultureInfo.InvariantCulture);
    }
}
