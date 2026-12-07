using Microsoft.Extensions.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

/// <summary>
/// Knows which option keys are pinned by configuration (appsettings, environment variables,
/// user-secrets, Key Vault …). Configuration always wins over backoffice-saved settings so
/// infrastructure-as-code stays authoritative, and the UI can explain why a field is read-only.
/// </summary>
public sealed class EnvironmentManagerConfiguredKeys
{
    private readonly IConfiguration _configuration;

    public EnvironmentManagerConfiguredKeys(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>True when <paramref name="key" /> (relative to the options section) has a configured value.</summary>
    public bool IsPinned(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        string? value = _configuration
            .GetSection(EnvironmentManagerOptions.SectionName)
            .GetSection(key)
            .Value;

        return !string.IsNullOrWhiteSpace(value);
    }
}
