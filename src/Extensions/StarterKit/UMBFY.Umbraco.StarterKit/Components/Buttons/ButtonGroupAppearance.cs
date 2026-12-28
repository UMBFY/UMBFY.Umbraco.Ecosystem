namespace UMBFY.Umbraco.StarterKit.Components.Buttons;

/// <summary>
/// Group-level appearance inherited by buttons unless overridden.
/// </summary>
public sealed record ButtonGroupAppearance(
    string Alignment = "start",
    string Gap = "medium",
    bool Wrap = true,
    bool StackOnMobile = true,
    string? DefaultSize = null,
    int MinItems = 0,
    int MaxItems = 8)
{
    public static ButtonGroupAppearance HeroDefaults { get; } =
        new(Alignment: "start", MaxItems: 3);

    public static ButtonGroupAppearance CtaDefaults { get; } =
        new(Alignment: "center", MinItems: 1, MaxItems: 3);

    public static ButtonGroupAppearance SectionDefaults { get; } =
        new(MaxItems: 5);
}

public sealed record UmbfyButtonGroupRenderModel(
    UmbfyButtonGroup Group,
    ButtonGroupAppearance Appearance,
    string CssClasses);
