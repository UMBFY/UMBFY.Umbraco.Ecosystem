using UMBFY.Umbraco.StarterKit.PropertyEditors;

namespace UMBFY.Umbraco.StarterKit.Components.Tracking;

/// <summary>
/// Validated tracking metadata for components/links. Does not dispatch analytics.
/// </summary>
public sealed record ComponentTrackingMetadata(
    bool Enabled,
    string? EventPresetId,
    string? EventName,
    IReadOnlyDictionary<string, string> EventParameters,
    string? ConsentCategory,
    string? TrackingPlacement,
    string? InteractionId)
{
    public static ComponentTrackingMetadata Disabled { get; } =
        new(false, null, null, new Dictionary<string, string>(), null, null, null);

    public static ComponentTrackingMetadata FromValue(TrackingSettingsValue? value)
    {
        if (value is null || !value.Enabled)
        {
            return Disabled;
        }

        // Never emit raw PII / sensitive content into HTML attributes.
        Dictionary<string, string> safeParams = new(StringComparer.Ordinal);
        if (value.EventParameters is not null)
        {
            foreach ((string key, string paramValue) in value.EventParameters)
            {
                if (string.IsNullOrWhiteSpace(key) || key.Length > 64)
                {
                    continue;
                }

                if (LooksSensitive(key) || LooksSensitive(paramValue))
                {
                    continue;
                }

                safeParams[key] = paramValue.Length > 128 ? paramValue[..128] : paramValue;
            }
        }

        return new ComponentTrackingMetadata(
            Enabled: true,
            EventPresetId: value.EventPresetId,
            EventName: value.EventName,
            EventParameters: safeParams,
            ConsentCategory: value.ConsentCategory,
            TrackingPlacement: value.TrackingPlacement,
            InteractionId: value.InteractionId);
    }

    private static bool LooksSensitive(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string lower = value.ToLowerInvariant();
        return lower.Contains("password") ||
               lower.Contains("email") ||
               lower.Contains("token") ||
               lower.Contains("secret") ||
               lower.Contains("ssn") ||
               lower.Contains("credit");
    }
}
