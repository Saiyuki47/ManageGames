using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ManageGames.Services.Covers;

public static class CoverServiceCollectionExtensions
{
    /// <summary>The cover search: settings, HTTP clients, the sources and the services using them.</summary>
    public static IServiceCollection AddCoverSearch(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CoverOptions>(configuration.GetSection(CoverOptions.SectionName));
        services.AddHttpClient(CoverHttpClients.Api, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(CoverHttpClients.UserAgent);
        });
        services.AddHttpClient(CoverHttpClients.Images, client =>
            {
                // The images are read after the response headers, which is where HttpClient's own timeout ends.
                // CoverScraper limits every whole download with CoverOptions.DownloadTimeout instead.
                client.Timeout = Timeout.InfiniteTimeSpan;
                client.DefaultRequestHeaders.UserAgent.ParseAdd(CoverHttpClients.UserAgent);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });

        services.TryAddSingleton(TimeProvider.System);
        // Singletons: IGDB keeps its access token and ScreenScraper its list of systems between requests.
        services.AddSingleton<ICoverProvider, IgdbCoverProvider>();
        services.AddSingleton<ICoverProvider, ScreenScraperCoverProvider>();
        services.AddSingleton<ICoverProvider, SteamGridDbCoverProvider>();
        services.AddSingleton<CoverScraper>();
        services.AddSingleton<CoverPreviewCache>();
        services.AddScoped<CoverService>();
        return services;
    }
}
