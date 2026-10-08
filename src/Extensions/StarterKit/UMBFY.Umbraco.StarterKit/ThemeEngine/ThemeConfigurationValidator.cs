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

        return errors.Count == 0
            ? ThemeConfigurationValidationResult.Success()
            : ThemeConfigurationValidationResult.Failure(errors);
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
