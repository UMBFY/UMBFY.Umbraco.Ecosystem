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

        return ValidateOptionsResult.Success;
    }
}
