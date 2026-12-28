namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Extension boundary for future UMBFY Interaction Tracking (SK-03+).
/// Behavioral configuration — intentionally not part of visual theme styling.
/// </summary>
public interface IInteractionTrackingExtensionPoint
{
    /// <summary>Stable capability id advertised to Button Group / Link editors.</summary>
    string CapabilityId { get; }
}

/// <summary>
/// Contract shape for future interaction metadata. Not persisted by the Theme Engine.
/// </summary>
public sealed record InteractionTrackingDescriptor(
    string EventPresetId,
    string EventName,
    IReadOnlyDictionary<string, string> EventParameters,
    string TrackingProvider,
    string ConsentCategory,
    string ComponentPlacement,
    string InteractionId);

/// <summary>
/// Default no-op extension point so themes do not couple to analytics providers.
/// </summary>
public sealed class NullInteractionTrackingExtensionPoint : IInteractionTrackingExtensionPoint
{
    public string CapabilityId => "umbfy.interaction-tracking.none";
}
