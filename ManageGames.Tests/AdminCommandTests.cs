namespace ManageGames.Tests;

public sealed class AdminCommandTests
{
    [Theory]
    [InlineData]
    [InlineData("--urls=http://localhost:5000")]
    [InlineData("--environment", "Development")]
    [InlineData("/ConnectionStrings:ManageGames=Host=db")]
    [InlineData("Logging:LogLevel:Default=Debug")]
    public void SettingsAlone_StartTheWebServer(params string[] args)
    {
        Assert.True(AdminCommand.TryParse(args, out var command));
        Assert.Null(command);
    }

    [Fact]
    public void ResetPassword_TakesExactlyOneUsername()
    {
        Assert.True(AdminCommand.TryParse(["reset-password", "admin"], out var command));
        Assert.Equal(new AdminCommand(AdminCommandKind.ResetPassword, "admin", Refresh: false), command);

        Assert.True(AdminCommand.TryParse(["reset-password", "admin", "--ConnectionStrings:ManageGames=Host=db"], out var withSetting));
        Assert.Equal(command, withSetting);

        Assert.False(AdminCommand.TryParse(["reset-password"], out _));
        Assert.False(AdminCommand.TryParse(["reset-password", "admin", "other"], out _));
        Assert.False(AdminCommand.TryParse(["reset-password", "--refresh"], out _));
    }

    [Fact]
    public void ScrapeCovers_TakesRefreshAndAtMostOneUsername()
    {
        Assert.True(AdminCommand.TryParse(["scrape-covers"], out var all));
        Assert.True(AdminCommand.TryParse(["scrape-covers", "--refresh", "max"], out var refresh));
        Assert.True(AdminCommand.TryParse(["scrape-covers", "max", "--Covers:Regions=de"], out var withSetting));

        Assert.Equal(new AdminCommand(AdminCommandKind.ScrapeCovers, null, Refresh: false), all);
        Assert.Equal(new AdminCommand(AdminCommandKind.ScrapeCovers, "max", Refresh: true), refresh);
        Assert.Equal(new AdminCommand(AdminCommandKind.ScrapeCovers, "max", Refresh: false), withSetting);
        Assert.False(AdminCommand.TryParse(["scrape-covers", "max", "moritz"], out _));
        Assert.False(AdminCommand.TryParse(["scrape-covers", "--refrsh"], out _));
    }

    [Theory]
    [InlineData("reset-pasword", "admin")]
    [InlineData("scrape")]
    [InlineData("help")]
    public void UnknownCommands_AreRefused(params string[] args)
    {
        Assert.False(AdminCommand.TryParse(args, out var command));
        Assert.Null(command);
    }
}
