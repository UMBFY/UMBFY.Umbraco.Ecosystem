namespace UMBFY.Umbraco.Shared.Feedback;

/// <summary>Non-secret environment summary attached to feedback. Never includes credentials.</summary>
public sealed class UmbfyFeedbackEnvironmentMetadata
{
    public string? UmbracoVersion { get; init; }

    public string? DotnetVersion { get; init; }

    public string? HubVersion { get; init; }

    public string? OsDescription { get; init; }

    /// <summary>Installed package id+version summary strings (no secrets).</summary>
    public IReadOnlyList<string> InstalledPackages { get; init; } = [];
}
