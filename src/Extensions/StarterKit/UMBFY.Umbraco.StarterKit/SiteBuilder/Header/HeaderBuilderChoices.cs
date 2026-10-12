using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>
/// The stored values of the Header Builder dropdowns. Values are only ever added; anything unknown reads as the
/// first choice (see <see cref="FooterBuilderChoices.Pick"/>).
/// </summary>
public static class HeaderBuilderChoices
{
    /// <summary>Standard: a full-width bar. Floating: an inset rounded bar with a shadow.</summary>
    public static IReadOnlyList<string> Shapes { get; } = ["standard", "floating"];

    public static IReadOnlyList<string> Heights { get; } = ["standard", "compact", "tall"];

    public static IReadOnlyList<string> Edges { get; } = ["none", "line", "shadow"];

    /// <summary>"site" keeps the logo size chosen for the website.</summary>
    public static IReadOnlyList<string> LogoSizes { get; } = ["site", "small", "medium", "large"];

    public static IReadOnlyList<string> TextStyles { get; } = ["plain", "badge"];

    public static IReadOnlyList<string> SocialStyles { get; } = ["text", "outline"];

    public static string Pick(IReadOnlyList<string> choices, string? value) => FooterBuilderChoices.Pick(choices, value);
}
