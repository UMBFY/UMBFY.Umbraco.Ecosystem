namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Precedence for design appearance resolution (SK-01 foundation).
/// Full theme inheritance persistence belongs to SK-02; visual section editors to SK-03.
/// </summary>
public enum AppearanceSource
{
    CoreDefaults = 0,
    ThemeTokens = 1,
    ComponentVariant = 2,
    SectionSettings = 3,
    ResponsiveOverride = 4,
}

/// <summary>
/// Resolved appearance with provenance for debugging.
/// </summary>
public sealed record ResolvedAppearance(
    string PaddingTokenId,
    string BackgroundTokenId,
    string TextTokenId,
    ContainerWidthPreset ContainerWidth,
    SpacingPreset SpacingPreset,
    string Alignment,
    BorderRadiusPreset BorderRadius,
    ShadowPreset Shadow,
    string ResolvedPaddingCss,
    string ResolvedBackgroundCss,
    string ResolvedTextCss,
    string ResolvedContainerCss,
    string ResolvedRadiusCss,
    string ResolvedShadowCss,
    IReadOnlyDictionary<string, AppearanceSource> Sources);

/// <summary>
/// Deterministic appearance merge: unspecified values inherit; unknown token ids rejected.
/// </summary>
public sealed class AppearanceResolver
{
    private readonly DesignTokenValidator _validator;

    public AppearanceResolver(DesignTokenValidator validator)
    {
        _validator = validator;
    }

    public ResolvedAppearance Resolve(
        DesignTokens tokens,
        ComponentAppearanceSettings? component = null,
        ComponentAppearanceSettings? section = null,
        string? breakpointId = null)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        ComponentAppearanceSettings baseAppearance = component ?? ComponentAppearanceSettings.TextSectionDefaults;
        ComponentAppearanceSettings effective = Merge(baseAppearance, section);

        if (!string.IsNullOrWhiteSpace(breakpointId) &&
            effective.ResponsiveOverrides is not null &&
            effective.ResponsiveOverrides.TryGetValue(breakpointId, out ComponentAppearanceOverride? responsive))
        {
            effective = ApplyOverride(effective, responsive);
        }

        IReadOnlyDictionary<string, string> flat = tokens.ToFlatTokenMap();
        Dictionary<string, AppearanceSource> sources = new(StringComparer.Ordinal)
        {
            ["padding"] = section is null ? AppearanceSource.ComponentVariant : AppearanceSource.SectionSettings,
            ["background"] = section is null ? AppearanceSource.ComponentVariant : AppearanceSource.SectionSettings,
            ["text"] = section is null ? AppearanceSource.ComponentVariant : AppearanceSource.SectionSettings,
        };

        if (!string.IsNullOrWhiteSpace(breakpointId))
        {
            sources["responsive"] = AppearanceSource.ResponsiveOverride;
        }

        ValidateTokenId(effective.PaddingTokenId, flat, "padding");
        ValidateTokenId(effective.BackgroundTokenId, flat, "background");
        ValidateTokenId(effective.TextTokenId, flat, "text");

        SpacingPreset spacing = effective.SpacingPreset ?? SpacingPreset.Comfortable;
        ContainerWidthPreset width = effective.ContainerWidth ?? ContainerWidthPreset.Standard;
        BorderRadiusPreset radius = effective.BorderRadius ?? BorderRadiusPreset.None;
        ShadowPreset shadow = effective.Shadow ?? ShadowPreset.None;
        string alignment = string.IsNullOrWhiteSpace(effective.Alignment) ? "start" : effective.Alignment!;

        return new ResolvedAppearance(
            PaddingTokenId: effective.PaddingTokenId,
            BackgroundTokenId: effective.BackgroundTokenId,
            TextTokenId: effective.TextTokenId,
            ContainerWidth: width,
            SpacingPreset: spacing,
            Alignment: alignment,
            BorderRadius: radius,
            Shadow: shadow,
            ResolvedPaddingCss: SpacingPresetMap.Resolve(tokens.Spacing, spacing),
            ResolvedBackgroundCss: flat[effective.BackgroundTokenId],
            ResolvedTextCss: flat[effective.TextTokenId],
            ResolvedContainerCss: ResolveContainer(tokens.Containers, width),
            ResolvedRadiusCss: ResolveRadius(tokens.ResolvedRadii, radius),
            ResolvedShadowCss: ResolveShadow(tokens.ResolvedShadows, shadow),
            Sources: sources);
    }

    public static ComponentAppearanceSettings Merge(
        ComponentAppearanceSettings parent,
        ComponentAppearanceSettings? child)
    {
        if (child is null)
        {
            return parent;
        }

        return parent with
        {
            SchemaId = string.IsNullOrWhiteSpace(child.SchemaId) ? parent.SchemaId : child.SchemaId,
            PaddingTokenId = string.IsNullOrWhiteSpace(child.PaddingTokenId) ? parent.PaddingTokenId : child.PaddingTokenId,
            BackgroundTokenId = string.IsNullOrWhiteSpace(child.BackgroundTokenId) ? parent.BackgroundTokenId : child.BackgroundTokenId,
            TextTokenId = string.IsNullOrWhiteSpace(child.TextTokenId) ? parent.TextTokenId : child.TextTokenId,
            LayoutPreset = child.LayoutPreset ?? parent.LayoutPreset,
            BackgroundPreset = child.BackgroundPreset ?? parent.BackgroundPreset,
            TextColorPreset = child.TextColorPreset ?? parent.TextColorPreset,
            ContainerWidth = child.ContainerWidth ?? parent.ContainerWidth,
            SpacingPreset = child.SpacingPreset ?? parent.SpacingPreset,
            Alignment = child.Alignment ?? parent.Alignment,
            BorderRadius = child.BorderRadius ?? parent.BorderRadius,
            Shadow = child.Shadow ?? parent.Shadow,
            ResponsiveOverrides = child.ResponsiveOverrides ?? parent.ResponsiveOverrides,
        };
    }

    private static ComponentAppearanceSettings ApplyOverride(
        ComponentAppearanceSettings current,
        ComponentAppearanceOverride overlay) =>
        current with
        {
            PaddingTokenId = overlay.PaddingTokenId ?? current.PaddingTokenId,
            BackgroundTokenId = overlay.BackgroundTokenId ?? current.BackgroundTokenId,
            TextTokenId = overlay.TextTokenId ?? current.TextTokenId,
            ContainerWidth = overlay.ContainerWidth ?? current.ContainerWidth,
            SpacingPreset = overlay.SpacingPreset ?? current.SpacingPreset,
            Alignment = overlay.Alignment ?? current.Alignment,
            BorderRadius = overlay.BorderRadius ?? current.BorderRadius,
            Shadow = overlay.Shadow ?? current.Shadow,
        };

    private static void ValidateTokenId(string tokenId, IReadOnlyDictionary<string, string> flat, string field)
    {
        if (string.IsNullOrWhiteSpace(tokenId) || !flat.ContainsKey(tokenId))
        {
            throw new InvalidOperationException($"Unknown or missing {field} token id '{tokenId}'.");
        }
    }

    private static string ResolveContainer(ContainerSettings containers, ContainerWidthPreset preset) =>
        preset switch
        {
            ContainerWidthPreset.Narrow => containers.Narrow,
            ContainerWidthPreset.Standard => containers.ResolvedStandard,
            ContainerWidthPreset.Wide => containers.Wide,
            ContainerWidthPreset.ExtraWide => containers.ResolvedExtraWide,
            ContainerWidthPreset.FullWidth => containers.ResolvedFull,
            _ => containers.ResolvedStandard,
        };

    private static string ResolveRadius(BorderRadiusScale radii, BorderRadiusPreset preset) =>
        preset switch
        {
            BorderRadiusPreset.None => radii.None,
            BorderRadiusPreset.Small => radii.Small,
            BorderRadiusPreset.Medium => radii.Medium,
            BorderRadiusPreset.Large => radii.Large,
            BorderRadiusPreset.ExtraLarge => radii.ExtraLarge,
            BorderRadiusPreset.Pill => radii.Pill,
            _ => radii.None,
        };

    private static string ResolveShadow(ShadowScale shadows, ShadowPreset preset) =>
        preset switch
        {
            ShadowPreset.None => shadows.None,
            ShadowPreset.Small => shadows.Small,
            ShadowPreset.Medium => shadows.Medium,
            ShadowPreset.Large => shadows.Large,
            ShadowPreset.Elevated => shadows.Elevated,
            _ => shadows.None,
        };
}
