namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Named variant of a component.
/// </summary>
public sealed record ComponentVariant(
    string Id,
    string Name,
    string Description);
