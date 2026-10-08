namespace UMBFY.Umbraco.EnvironmentManager.Security;

/// <summary>
/// Central sensitive-value policy for snapshot serialization.
/// Collectors must route configuration dictionaries through this filter.
/// </summary>
public interface ISensitiveConfigurationFilter
{
    IReadOnlyDictionary<string, object?> Filter(IReadOnlyDictionary<string, object?>? configuration);

    object? FilterValue(string key, object? value);

    bool IsSensitiveKey(string key);
}

public sealed class SensitiveConfigurationFilter : ISensitiveConfigurationFilter
{
    private static readonly string[] SensitiveFragments =
    [
        "password",
        "secret",
        "apikey",
        "api_key",
        "accessToken",
        "accesstoken",
        "clientsecret",
        "client_secret",
        "connectionstring",
        "connection_string",
        "privatekey",
        "private_key",
        "authToken",
        "authtoken",
        "bearer",
        "credential",
    ];

    public const string RedactedPlaceholder = "[REDACTED]";

    public bool IsSensitiveKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        string normalized = key.Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace(".", string.Empty, StringComparison.Ordinal)
            .ToLowerInvariant();

        return SensitiveFragments.Any(fragment =>
            normalized.Contains(fragment.Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant(), StringComparison.Ordinal));
    }

    public object? FilterValue(string key, object? value)
    {
        if (IsSensitiveKey(key))
        {
            return value is null ? null : RedactedPlaceholder;
        }

        if (value is IReadOnlyDictionary<string, object?> nested)
        {
            return Filter(nested);
        }

        if (value is IDictionary<string, object?> dict)
        {
            return Filter(dict.ToDictionary(k => k.Key, v => v.Value));
        }

        return value;
    }

    public IReadOnlyDictionary<string, object?> Filter(IReadOnlyDictionary<string, object?>? configuration)
    {
        if (configuration is null || configuration.Count == 0)
        {
            return new Dictionary<string, object?>(StringComparer.Ordinal);
        }

        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, object?> pair in configuration)
        {
            result[pair.Key] = FilterValue(pair.Key, pair.Value);
        }

        return result;
    }
}
