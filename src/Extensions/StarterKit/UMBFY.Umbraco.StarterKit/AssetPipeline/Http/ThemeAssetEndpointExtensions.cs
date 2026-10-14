using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Http;

/// <summary>
/// Maps public immutable theme CSS delivery and guarded preview CSS endpoints.
/// </summary>
public static class ThemeAssetEndpointExtensions
{
    public const string ImmutableCacheControl = "public, max-age=31536000, immutable";
    public const string PreviewCacheControl = "private, no-store";

    public static IEndpointRouteBuilder MapUmbfyThemeAssets(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/assets/umbfy/themes/{fileName}", async (
            string fileName,
            HttpContext http,
            IAssetStorageProvider storage,
            CancellationToken cancellationToken) =>
        {
            if (!IsSafeCssFileName(fileName))
            {
                return Results.NotFound();
            }

            string relative = AssetPathValidation.ThemeCssRelativePath(fileName);
            return await ServeCssAsync(http, storage, relative, ImmutableCacheControl, cancellationToken)
                .ConfigureAwait(false);
        });

        // Self-hosted web fonts (immutable, content-addressed file names).
        endpoints.MapGet("/assets/umbfy/fonts/{fileName}", async (
            string fileName,
            HttpContext http,
            IAssetStorageProvider storage,
            CancellationToken cancellationToken) =>
        {
            if (!IsSafeFontFileName(fileName))
            {
                return Results.NotFound();
            }

            await using Stream? stream = await storage.OpenReadAsync(AssetPathValidation.FontRelativePath(fileName), cancellationToken)
                .ConfigureAwait(false);
            if (stream is null)
            {
                return Results.NotFound();
            }

            await using MemoryStream buffer = new();
            await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            http.Response.Headers.CacheControl = ImmutableCacheControl;
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            http.Response.Headers.AccessControlAllowOrigin = "*";
            return Results.Bytes(buffer.ToArray(), fileName.EndsWith(".woff2", StringComparison.Ordinal) ? "font/woff2" : "font/woff");
        });

        endpoints.MapGet("/assets/umbfy/previews/{previewId}/{fileName}", async (
            string previewId,
            string fileName,
            HttpContext http,
            IAssetStorageProvider storage,
            PreviewAssetAccessPolicy previewPolicy,
            CancellationToken cancellationToken) =>
        {
            if (!previewPolicy.CanAccessPreview())
            {
                return Results.Unauthorized();
            }

            if (!IsSafeCssFileName(fileName) || string.IsNullOrWhiteSpace(previewId))
            {
                return Results.NotFound();
            }

            string relative = AssetPathValidation.PreviewCssRelativePath(previewId, fileName);
            return await ServeCssAsync(http, storage, relative, PreviewCacheControl, cancellationToken)
                .ConfigureAwait(false);
        });

        return endpoints;
    }

    private static async Task<IResult> ServeCssAsync(
        HttpContext http,
        IAssetStorageProvider storage,
        string relativePath,
        string cacheControl,
        CancellationToken cancellationToken)
    {
        await using Stream? stream = await storage.OpenReadAsync(relativePath, cancellationToken)
            .ConfigureAwait(false);
        if (stream is null)
        {
            return Results.NotFound();
        }

        await using MemoryStream buffer = new();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        byte[] bytes = buffer.ToArray();
        string etag = "\"" + Convert.ToHexString(SHA256.HashData(bytes))[..16].ToLowerInvariant() + "\"";

        if (http.Request.Headers.TryGetValue("If-None-Match", out var inm) &&
            string.Equals(inm.ToString(), etag, StringComparison.Ordinal))
        {
            http.Response.Headers.ETag = etag;
            http.Response.Headers.CacheControl = cacheControl;
            return Results.StatusCode(StatusCodes.Status304NotModified);
        }

        http.Response.Headers.CacheControl = cacheControl;
        http.Response.Headers.ETag = etag;
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (cacheControl.Contains("no-store", StringComparison.Ordinal))
        {
            http.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        }

        return Results.Bytes(bytes, "text/css; charset=utf-8");
    }

    private static bool IsSafeFontFileName(string fileName) =>
        fileName.Length is > 6 and < 80 &&
        (fileName.EndsWith(".woff2", StringComparison.Ordinal) || fileName.EndsWith(".woff", StringComparison.Ordinal)) &&
        fileName[..fileName.LastIndexOf('.')].All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    private static bool IsSafeCssFileName(string fileName) =>
        !string.IsNullOrWhiteSpace(fileName) &&
        fileName.StartsWith("umbfy-theme.", StringComparison.Ordinal) &&
        fileName.EndsWith(".css", StringComparison.OrdinalIgnoreCase) &&
        !fileName.Contains("..", StringComparison.Ordinal) &&
        !fileName.Contains('/', StringComparison.Ordinal) &&
        !fileName.Contains('\\', StringComparison.Ordinal);
}
