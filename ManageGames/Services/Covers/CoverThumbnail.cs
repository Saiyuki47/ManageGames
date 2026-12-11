using SkiaSharp;

namespace ManageGames.Services.Covers;

/// <summary>
/// Small versions of the covers for the game lists: a few kilobytes instead of the full image, which can be
/// hundreds. Twice the displayed size (45 × 64), so they stay sharp on high-resolution screens.
/// </summary>
public static class CoverThumbnail
{
    public const int MaxWidth = 90;
    public const int MaxHeight = 128;
    public const string ContentType = "image/webp";

    /// <summary>
    /// The most pixels an image may take up once decoded: 64 MB. Covers are a few hundred pixels wide; anything
    /// far larger is refused before decoding, so a small but huge-dimensioned file can't take up gigabytes of
    /// memory. JPEG and WebP decode at a reduced size right away, so they may have more pixels to begin with.
    /// </summary>
    public const long MaxPixels = 16_000_000;

    // How many images are converted at once (CreateAsync), so several large uploads at the same time can't add up.
    private const int ParallelConversions = 2;

    private const int WebpQuality = 80;

    private static readonly SKSamplingOptions Sampling = new(SKCubicResampler.Mitchell);

    private static readonly SemaphoreSlim ConversionSlots = new(ParallelConversions);

    /// <summary>
    /// <see cref="Create"/> for requests and other code that may run several times at once: waits while two
    /// other images are being converted, so the memory they need stays bounded.
    /// </summary>
    public static async Task<byte[]?> CreateAsync(byte[] data, CancellationToken cancellationToken = default)
    {
        await ConversionSlots.WaitAsync(cancellationToken);
        try
        {
            return Create(data);
        }
        finally
        {
            ConversionSlots.Release();
        }
    }

    /// <summary>
    /// The thumbnail as WebP, or null when the data can't be decoded as an image or would take up more than
    /// <paramref name="maxPixels"/> once decoded.
    /// </summary>
    public static byte[]? Create(byte[] data, long maxPixels = MaxPixels)
    {
        using var encoded = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(encoded);
        if (codec == null || codec.Info.Width <= 0 || codec.Info.Height <= 0)
        {
            return null;
        }

        // JPEG and WebP can decode at a reduced size right away; the resize below does the rest.
        var scale = Math.Min(1f, Math.Max(2f * MaxWidth / codec.Info.Width, 2f * MaxHeight / codec.Info.Height));
        var decodeSize = codec.GetScaledDimensions(scale);
        if (decodeSize.Width <= 0 || decodeSize.Height <= 0 || (long)decodeSize.Width * decodeSize.Height > maxPixels)
        {
            return null;
        }
        using var decoded = new SKBitmap(new SKImageInfo(decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) != SKCodecResult.Success)
        {
            return null;
        }

        var ratio = Math.Min(1.0, Math.Min((double)MaxWidth / decoded.Width, (double)MaxHeight / decoded.Height));
        var size = new SKImageInfo(
            Math.Max(1, (int)Math.Round(decoded.Width * ratio)),
            Math.Max(1, (int)Math.Round(decoded.Height * ratio)),
            SKColorType.Rgba8888,
            SKAlphaType.Premul);
        using var resized = decoded.Resize(size, Sampling);
        using var image = resized == null ? null : SKImage.FromBitmap(resized);
        using var webp = image?.Encode(SKEncodedImageFormat.Webp, WebpQuality);
        return webp?.ToArray();
    }
}
