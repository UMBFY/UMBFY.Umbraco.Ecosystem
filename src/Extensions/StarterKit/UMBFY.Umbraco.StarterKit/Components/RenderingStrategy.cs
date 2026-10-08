namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// How a component is rendered by the host.
/// </summary>
public enum RenderingStrategy
{
    /// <summary>Razor partial or view component (default for SK-00 demo).</summary>
    RazorPartial = 0,

    /// <summary>Block Grid element type mapping (future).</summary>
    BlockGridElement = 1,

    /// <summary>Headless JSON payload only (future).</summary>
    HeadlessPayload = 2,
}
