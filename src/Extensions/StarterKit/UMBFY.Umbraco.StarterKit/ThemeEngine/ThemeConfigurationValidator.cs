using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Validates theme configuration documents.
/// </summary>
public sealed class ThemeConfigurationValidator
{
    private readonly DesignTokenValidator _tokenValidator;

    public ThemeConfigurationValidator(DesignTokenValidator tokenValidator)
    {
        _tokenValidator = tokenValidator;
    }

    public ThemeConfigurationValidationResult Validate(ThemeConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        List<string> errors = [];

        if (!string.Equals(configuration.SchemaVersion, StarterKitSchemaVersions.ThemeConfiguration, StringComparison.Ordinal))
        {
            errors.Add($"Unsupported theme configuration schema version '{configuration.SchemaVersion}'.");
        }

        if (string.IsNullOrWhiteSpace(configuration.ThemeId))
        {
            errors.Add("ThemeId must not be empty.");
        }

        if (configuration.PreferredColorScheme is not (
            ThemeConfiguration.ColorSchemeLight or
            ThemeConfiguration.ColorSchemeDark or
            ThemeConfiguration.ColorSchemeSystem))
        {
            errors.Add(
                $"PreferredColorScheme '{configuration.PreferredColorScheme}' is not supported. " +
                $"Use '{ThemeConfiguration.ColorSchemeLight}', '{ThemeConfiguration.ColorSchemeDark}', or '{ThemeConfiguration.ColorSchemeSystem}'.");
        }

        DesignTokenValidationResult tokenResult = _tokenValidator.Validate(configuration.Tokens);
        if (!tokenResult.IsValid)
        {
            errors.AddRange(tokenResult.Errors);
        }

        IReadOnlyDictionary<string, string> flat = configuration.Tokens.ToFlatTokenMap();

        if (configuration.SparseTokenOverrides is not null)
        {
            foreach (KeyValuePair<string, string> pair in configuration.SparseTokenOverrides)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    errors.Add("Sparse token override keys must not be empty.");
                    continue;
                }

                if (pair.Value is null)
                {
                    // null means inherit / clear — represented by omission; explicit null rejected at JSON layer.
                    errors.Add($"Sparse override '{pair.Key}' must not be null; omit the key to restore inheritance.");
                }
                else if (CssValueValidation.ContainsUnsafeCss(pair.Value))
                {
                    errors.Add($"Sparse override '{pair.Key}' contains unsafe CSS.");
                }
            }
        }

        foreach (KeyValuePair<string, ComponentAppearanceSettings> preset in configuration.ResolvedComponentPresets)
        {
            if (string.IsNullOrWhiteSpace(preset.Key))
            {
                errors.Add("Component preset id must not be empty.");
            }

            ValidateTokenRef(preset.Value.BackgroundTokenId, flat, "component preset background", errors);
            ValidateTokenRef(preset.Value.TextTokenId, flat, "component preset text", errors);
        }

        return errors.Count == 0
            ? ThemeConfigurationValidationResult.Success()
            : ThemeConfigurationValidationResult.Failure(errors);
    }

    private static void ValidateTokenRef(
        string? tokenId,
        IReadOnlyDictionary<string, string> flat,
        string label,
        List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(tokenId))
        {
            return;
        }

        if (!flat.ContainsKey(tokenId) && !DesignTokenIds.All.Contains(tokenId))
        {
            // Allow known catalog ids even when not present in flat map (optional tokens).
            if (!tokenId.StartsWith("color.", StringComparison.Ordinal) &&
                !tokenId.StartsWith("type.", StringComparison.Ordinal) &&
                !tokenId.StartsWith("space.", StringComparison.Ordinal) &&
                !tokenId.StartsWith("focus.", StringComparison.Ordinal) &&
                !tokenId.StartsWith("radius.", StringComparison.Ordinal) &&
                !tokenId.StartsWith("shadow.", StringComparison.Ordinal) &&
                !tokenId.StartsWith("motion.", StringComparison.Ordinal))
            {
                errors.Add($"Unknown token reference '{tokenId}' for {label}.");
            }
        }

        if (CssValueValidation.ContainsUnsafeCss(tokenId))
        {
            errors.Add($"Unsafe token id '{tokenId}' for {label}.");
        }
    }
}

public sealed class ThemeConfigurationValidationResult
{
    private ThemeConfigurationValidationResult(bool isValid, IReadOnlyList<string> errors)
    {
        IsValid = isValid;
        Errors = errors;
    }

    public bool IsValid { get; }

    public IReadOnlyList<string> Errors { get; }

    public static ThemeConfigurationValidationResult Success() => new(true, Array.Empty<string>());

    public static ThemeConfigurationValidationResult Failure(IReadOnlyList<string> errors) =>
        new(false, errors);
}
