using Microsoft.Extensions.Caching.Memory;

namespace ManageGames.Services.Covers;

/// <summary>
/// The preview images of the cover selection page, downloaded through <see cref="CoverScraper"/> and kept in
/// memory for a while: reloading the page, searching again or another user searching the same game doesn't fetch
/// them from the source again.
/// </summary>
public sealed class CoverPreviewCache(CoverScraper scraper) : IDisposable
{
    // Previews are usually 20 to 100 KB, so this holds hundreds of them; each counts with its size.
    private const long SizeLimitBytes = 32 * 1024 * 1024;

    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    private readonly MemoryCache _images = new(new MemoryCacheOptions { SizeLimit = SizeLimitBytes });

    /// <summary>
    /// The image from memory, or downloaded (<see cref="CoverScraper.DownloadAsync"/>); null when it can't be
    /// downloaded, which isn't remembered. Callers check the address first (<see cref="CoverScraper.IsKnownImage"/>).
    /// </summary>
    public async Task<CoverImage?> GetAsync(Uri url, CancellationToken cancellationToken)
    {
        var key = url.AbsoluteUri;
        if (_images.TryGetValue(key, out CoverImage? image))
        {
            return image;
        }

        image = await scraper.DownloadAsync(url, cancellationToken);
        if (image != null)
        {
            _images.Set(key, image, new MemoryCacheEntryOptions
            {
                Size = image.Data.Length,
                AbsoluteExpirationRelativeToNow = Lifetime,
            });
        }
        return image;
    }

    public void Dispose()
    {
        _images.Dispose();
    }
}
