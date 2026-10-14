namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

/// <summary>
/// Which shared footer parts a Footer Style (SK-08.4.5) shows. Every layout renders from the same
/// footer content (columns, contact, social, legal, call to action), so switching layouts never needs
/// content to be re-entered. The four original styles show everything, as before.
/// </summary>
public static class FooterLayouts
{
    public const string Corporate = "corporate";
    public const string Agency = "agency";
    public const string Minimal = "minimal";
    public const string Product = "product";
    public const string Campaign = "campaign";

    /// <summary>Legal links kept by the Campaign layout (compact legal information).</summary>
    public const int CampaignLegalLinks = 3;

    /// <summary>Links kept by the Minimal layout (essential links).</summary>
    public const int MinimalLinks = 5;

    public static bool IsSmall(string variant) => variant is Minimal or Campaign;

    public static bool ShowsBrand(string variant) => variant != Minimal;

    public static bool ShowsColumns(string variant) => !IsSmall(variant);

    /// <summary>Contact details as a column; Agency shows them as a prominent action instead.</summary>
    public static bool ShowsContactColumn(string variant) => !IsSmall(variant) && variant != Agency;

    public static bool ShowsContactAction(string variant) => variant == Agency;

    public static bool ShowsSocial(string variant) => variant != Campaign;

    /// <summary>The call to action: everywhere except the Minimal layout.</summary>
    public static bool ShowsCta(string variant) => variant != Minimal;

    /// <summary>The optional newsletter area: not in the small layouts or the original Compact style.</summary>
    public static bool ShowsNewsletter(string variant) => !IsSmall(variant) && variant != "compact";

    /// <summary>Where the call to action goes unless Footer Design chooses: inside the footer for Agency.</summary>
    public static string DefaultCta(string variant) => variant == Agency ? "inline" : "band";
}
