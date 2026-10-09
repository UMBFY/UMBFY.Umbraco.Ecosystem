using Microsoft.Extensions.Options;

namespace UMBFY.Umbraco.StarterKit.Core;

/// <summary>
/// Validates <see cref="StarterKitOptions"/> at host start.
/// </summary>
public sealed class StarterKitOptionsValidator : IValidateOptions<StarterKitOptions>
{
    public ValidateOptionsResult Validate(string? name, StarterKitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.ActiveThemeId))
        {
            return ValidateOptionsResult.Fail("ActiveThemeId must be a non-empty theme identifier.");
        }

        if (options.ActiveThemeId.Length > 128)
        {
            return ValidateOptionsResult.Fail("ActiveThemeId must be 128 characters or fewer.");
        }

        if (!string.IsNullOrWhiteSpace(options.AssetPublicBaseUrl))
        {
            if (!Uri.TryCreate(options.AssetPublicBaseUrl, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return ValidateOptionsResult.Fail(
                    "AssetPublicBaseUrl must be an absolute http or https URL when provided.");
            }

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                return ValidateOptionsResult.Fail("AssetPublicBaseUrl must not include userinfo credentials.");
            }
        }

        if (!string.IsNullOrWhiteSpace(options.AssetStorageRoot))
        {
            string full = Path.GetFullPath(options.AssetStorageRoot);
            if (full.Contains("..", StringComparison.Ordinal))
            {
                return ValidateOptionsResult.Fail("AssetStorageRoot must not contain parent-segment traversal.");
            }
        }

        return ValidateOptionsResult.Success;
    }
}
