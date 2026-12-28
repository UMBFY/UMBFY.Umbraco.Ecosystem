namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Semantic color tokens. SK-00 surface properties are preserved; SK-01 adds optional
/// nested semantic groups that default from the SK-00 fields when omitted (JSON BC).
/// </summary>
public sealed record ColorPalette(
    string Background,
    string Surface,
    string Foreground,
    string Muted,
    string Border,
    string Accent,
    string AccentForeground,
    BrandColorTokens? Brand = null,
    SurfaceColorTokens? Surfaces = null,
    TextColorTokens? Text = null,
    BorderColorTokens? Borders = null,
    StatusColorTokens? Status = null,
    ButtonColorTokens? Buttons = null)
{
    public static ColorPalette NeutralDefaults { get; } = CreateNeutralLight();

    public static ColorPalette NeutralDarkDefaults { get; } = CreateNeutralDark();

    public BrandColorTokens ResolvedBrand => Brand ?? BrandColorTokens.FromAccent(Accent, AccentForeground);

    public SurfaceColorTokens ResolvedSurfaces => Surfaces ?? SurfaceColorTokens.FromLegacy(Background, Surface, Muted);

    public TextColorTokens ResolvedText => Text ?? TextColorTokens.FromLegacy(Foreground, Muted, Accent);

    public BorderColorTokens ResolvedBorders => Borders ?? BorderColorTokens.FromLegacy(Border, Accent);

    public StatusColorTokens ResolvedStatus => Status ?? StatusColorTokens.NeutralDefaults;

    public ButtonColorTokens ResolvedButtons =>
        Buttons ?? ButtonColorTokens.FromBrand(ResolvedBrand, ResolvedSurfaces, ResolvedText);

    public static ColorPalette CreateNeutralLight() =>
        new(
            Background: "#F7F7F5",
            Surface: "#FFFFFF",
            Foreground: "#1A1A1A",
            Muted: "#6B6B6B",
            Border: "#D9D9D4",
            Accent: "#2F5D50",
            AccentForeground: "#FFFFFF",
            Brand: new BrandColorTokens(
                Primary: "#2563EB",
                PrimaryHover: "#1D4ED8",
                PrimaryActive: "#1E40AF",
                Secondary: "#64748B",
                SecondaryHover: "#475569",
                Accent: "#2F5D50",
                AccentHover: "#244A40"),
            Surfaces: new SurfaceColorTokens(
                Page: "#F7F7F5",
                Primary: "#FFFFFF",
                Secondary: "#F1F5F9",
                Elevated: "#FFFFFF",
                Muted: "#E2E8F0",
                Inverse: "#0F172A"),
            Text: new TextColorTokens(
                Primary: "#0F172A",
                Secondary: "#334155",
                Muted: "#64748B",
                Inverse: "#F8FAFC",
                Link: "#2563EB",
                LinkHover: "#1D4ED8",
                Heading: "#0F172A"),
            Borders: new BorderColorTokens(
                Default: "#CBD5E1",
                Strong: "#64748B",
                Subtle: "#E2E8F0",
                Focus: "#2563EB"),
            Status: StatusColorTokens.NeutralDefaults,
            Buttons: null);

    public static ColorPalette CreateNeutralDark() =>
        new(
            Background: "#0F172A",
            Surface: "#1E293B",
            Foreground: "#F8FAFC",
            Muted: "#94A3B8",
            Border: "#334155",
            Accent: "#34D399",
            AccentForeground: "#0F172A",
            Brand: new BrandColorTokens(
                Primary: "#60A5FA",
                PrimaryHover: "#93C5FD",
                PrimaryActive: "#3B82F6",
                Secondary: "#94A3B8",
                SecondaryHover: "#CBD5E1",
                Accent: "#34D399",
                AccentHover: "#6EE7B7"),
            Surfaces: new SurfaceColorTokens(
                Page: "#0F172A",
                Primary: "#1E293B",
                Secondary: "#334155",
                Elevated: "#1E293B",
                Muted: "#334155",
                Inverse: "#F8FAFC"),
            Text: new TextColorTokens(
                Primary: "#F8FAFC",
                Secondary: "#CBD5E1",
                Muted: "#94A3B8",
                Inverse: "#0F172A",
                Link: "#93C5FD",
                LinkHover: "#BFDBFE",
                Heading: "#F8FAFC"),
            Borders: new BorderColorTokens(
                Default: "#334155",
                Strong: "#94A3B8",
                Subtle: "#1E293B",
                Focus: "#60A5FA"),
            Status: StatusColorTokens.NeutralDarkDefaults,
            Buttons: null);

    public IReadOnlyDictionary<string, string> ToTokenMap()
    {
        BrandColorTokens brand = ResolvedBrand;
        SurfaceColorTokens surfaces = ResolvedSurfaces;
        TextColorTokens text = ResolvedText;
        BorderColorTokens borders = ResolvedBorders;
        StatusColorTokens status = ResolvedStatus;
        ButtonColorTokens buttons = ResolvedButtons;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // SK-00
            [DesignTokenIds.ColorBackground] = Background,
            [DesignTokenIds.ColorSurface] = Surface,
            [DesignTokenIds.ColorForeground] = Foreground,
            [DesignTokenIds.ColorMuted] = Muted,
            [DesignTokenIds.ColorBorder] = Border,
            [DesignTokenIds.ColorAccent] = Accent,
            [DesignTokenIds.ColorAccentForeground] = AccentForeground,
            // Brand
            [DesignTokenIds.ColorPrimary] = brand.Primary,
            [DesignTokenIds.ColorPrimaryHover] = brand.PrimaryHover,
            [DesignTokenIds.ColorPrimaryActive] = brand.PrimaryActive,
            [DesignTokenIds.ColorSecondary] = brand.Secondary,
            [DesignTokenIds.ColorSecondaryHover] = brand.SecondaryHover,
            [DesignTokenIds.ColorAccentHover] = brand.AccentHover,
            // Surfaces
            [DesignTokenIds.ColorSurfacePage] = surfaces.Page,
            [DesignTokenIds.ColorSurfacePrimary] = surfaces.Primary,
            [DesignTokenIds.ColorSurfaceSecondary] = surfaces.Secondary,
            [DesignTokenIds.ColorSurfaceElevated] = surfaces.Elevated,
            [DesignTokenIds.ColorSurfaceMuted] = surfaces.Muted,
            [DesignTokenIds.ColorSurfaceInverse] = surfaces.Inverse,
            // Text
            [DesignTokenIds.ColorTextPrimary] = text.Primary,
            [DesignTokenIds.ColorTextSecondary] = text.Secondary,
            [DesignTokenIds.ColorTextMuted] = text.Muted,
            [DesignTokenIds.ColorTextInverse] = text.Inverse,
            [DesignTokenIds.ColorTextHeading] = text.ResolvedHeading,
            [DesignTokenIds.ColorTextLink] = text.Link,
            [DesignTokenIds.ColorTextLinkHover] = text.LinkHover,
            // Borders
            [DesignTokenIds.ColorBorderDefault] = borders.Default,
            [DesignTokenIds.ColorBorderStrong] = borders.Strong,
            [DesignTokenIds.ColorBorderSubtle] = borders.Subtle,
            [DesignTokenIds.ColorBorderFocus] = borders.Focus,
            // Status
            [DesignTokenIds.ColorStatusSuccess] = status.Success,
            [DesignTokenIds.ColorStatusWarning] = status.Warning,
            [DesignTokenIds.ColorStatusError] = status.Error,
            [DesignTokenIds.ColorStatusInfo] = status.Info,
            // Buttons
            [DesignTokenIds.ColorButtonPrimaryBg] = buttons.PrimaryBackground,
            [DesignTokenIds.ColorButtonPrimaryFg] = buttons.PrimaryForeground,
            [DesignTokenIds.ColorButtonPrimaryHover] = buttons.PrimaryHover,
            [DesignTokenIds.ColorButtonSecondaryBg] = buttons.SecondaryBackground,
            [DesignTokenIds.ColorButtonSecondaryFg] = buttons.SecondaryForeground,
            [DesignTokenIds.ColorButtonOutlineBorder] = buttons.OutlineBorder,
            [DesignTokenIds.ColorButtonOutlineFg] = buttons.OutlineForeground ?? text.Link,
            [DesignTokenIds.ColorButtonOutlineHover] = buttons.OutlineHover ?? text.LinkHover,
            [DesignTokenIds.ColorButtonDisabledBg] = buttons.DisabledBackground,
            [DesignTokenIds.ColorButtonDisabledFg] = buttons.DisabledForeground,
        };
    }
}

public sealed record BrandColorTokens(
    string Primary,
    string PrimaryHover,
    string PrimaryActive,
    string Secondary,
    string SecondaryHover,
    string Accent,
    string AccentHover)
{
    public static BrandColorTokens FromAccent(string accent, string accentForeground) =>
        new(
            Primary: accent,
            PrimaryHover: accent,
            PrimaryActive: accent,
            Secondary: "#64748B",
            SecondaryHover: "#475569",
            Accent: accent,
            AccentHover: accent);
}

public sealed record SurfaceColorTokens(
    string Page,
    string Primary,
    string Secondary,
    string Elevated,
    string Muted,
    string Inverse)
{
    public static SurfaceColorTokens FromLegacy(string background, string surface, string muted) =>
        new(
            Page: background,
            Primary: surface,
            Secondary: muted,
            Elevated: surface,
            Muted: muted,
            Inverse: "#0F172A");
}

public sealed record TextColorTokens(
    string Primary,
    string Secondary,
    string Muted,
    string Inverse,
    string Link,
    string LinkHover,
    string? Heading = null)
{
    /// <summary>Heading colour; falls back to body text when unset (JSON BC).</summary>
    public string ResolvedHeading => string.IsNullOrWhiteSpace(Heading) ? Primary : Heading;

    public static TextColorTokens FromLegacy(string foreground, string muted, string accent) =>
        new(
            Primary: foreground,
            Secondary: muted,
            Muted: muted,
            Inverse: "#FFFFFF",
            Link: accent,
            LinkHover: accent,
            Heading: foreground);
}

public sealed record BorderColorTokens(
    string Default,
    string Strong,
    string Subtle,
    string Focus)
{
    public static BorderColorTokens FromLegacy(string border, string accent) =>
        new(Default: border, Strong: border, Subtle: border, Focus: accent);
}

public sealed record StatusColorTokens(
    string Success,
    string Warning,
    string Error,
    string Info)
{
    public static StatusColorTokens NeutralDefaults { get; } = new(
        Success: "#15803D",
        Warning: "#B45309",
        Error: "#B91C1C",
        Info: "#1D4ED8");

    public static StatusColorTokens NeutralDarkDefaults { get; } = new(
        Success: "#4ADE80",
        Warning: "#FBBF24",
        Error: "#F87171",
        Info: "#93C5FD");
}

public sealed record ButtonColorTokens(
    string PrimaryBackground,
    string PrimaryForeground,
    string PrimaryHover,
    string SecondaryBackground,
    string SecondaryForeground,
    string OutlineBorder,
    string DisabledBackground,
    string DisabledForeground)
{
    /// <summary>
    /// Text of an outline button. Null takes the link colour: the primary colour, readable on light surfaces. A
    /// token of its own, because a dark section turns the link colour light and the button keeps its light surface.
    /// </summary>
    public string? OutlineForeground { get; init; }

    /// <summary>Text of a hovered outline button. Null takes the hovered link colour.</summary>
    public string? OutlineHover { get; init; }

    public static ButtonColorTokens FromBrand(
        BrandColorTokens brand,
        SurfaceColorTokens surfaces,
        TextColorTokens text) =>
        new(
            PrimaryBackground: brand.Primary,
            PrimaryForeground: "#FFFFFF",
            PrimaryHover: brand.PrimaryHover,
            SecondaryBackground: surfaces.Secondary,
            SecondaryForeground: text.Primary,
            OutlineBorder: brand.Primary,
            DisabledBackground: surfaces.Muted,
            DisabledForeground: text.Muted);
}
