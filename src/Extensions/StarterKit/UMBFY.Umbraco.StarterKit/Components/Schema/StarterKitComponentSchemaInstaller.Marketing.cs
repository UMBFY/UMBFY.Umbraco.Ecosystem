using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// SK-09 marketing schema: the Newsletter Signup block, a Marketing tab on Site Settings / Global
/// Defaults (newsletter list and marketing pixels) and the contact form's "also subscribe" checkbox.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    /// <summary>Creates the newsletter data types and block elements; returns the Newsletter target data type.</summary>
    private async Task<IDataType> EnsureNewsletterElementsAsync(
        StarterKitDataTypeSet dts,
        SchemaPropertyDefinition[] layoutAppearance,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IDataType target = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.NewsletterTargetDataTypeKey,
                "UMBFY - Newsletter List",
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.NewsletterTarget,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        IDataType style = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.NewsletterStyleDataTypeKey, "UMBFY - Newsletter Style", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["stacked", "inline", "card", "banner"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "newsletter")
            .ConfigureAwait(false);
        IDataType nameFields = await _siteDataTypes.EnsureDropdownAsync(
                SiteBuilderAliases.NewsletterNameFieldsDataTypeKey, "UMBFY - Newsletter Name Fields", SchemaFolderCatalog.DtThemeAppearanceKey,
                ["No name", "First name", "First and last name"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "newsletter-names")
            .ConfigureAwait(false);

        await EnsureElementAsync(
                SiteBuilderAliases.NewsletterBlockKey, SiteBuilderAliases.NewsletterBlock, "Newsletter Signup",
                NewsletterDescription, "icon-message-unopened",
                SchemaFolderCatalog.DocFormsKey,
                [
                    Prop("heading", "Heading", dts.Heading, "content", "Content", 0, "Title text and the HTML tag (h1–h6 or paragraph)."),
                    Prop("description", "Intro Text", dts.Description, "content", "Content", 1, "Why subscribe, e.g. \"One email a month with our best tips. No spam.\""),
                    Prop("nameFields", "Ask for Name", nameFields, "fields", "Fields", 0, "Fewer fields means more signups. Leave on \"No name\" unless you personalise your emails."),
                    Prop("consentText", "Consent Checkbox Text", dts.TextBox, "fields", "Fields", 1, "Recommended (GDPR). When filled in, visitors must tick it, e.g. \"Yes, send me the newsletter. I can unsubscribe at any time.\""),
                    Prop("privacyLink", "Privacy Policy Link", dts.SingleLink, "fields", "Fields", 2, "Shown next to the consent checkbox."),
                    Prop("buttonLabel", "Button Text", dts.TextBox, "fields", "Fields", 3, "Defaults to \"Subscribe\"."),
                    Prop("successMessage", "Thank-you Message", dts.Description, "fields", "Fields", 4, "Shown after signing up when no confirmation email is needed."),
                    Prop("confirmMessage", "Check-your-inbox Message", dts.Description, "fields", "Fields", 5, "Shown when the subscriber must confirm by email (double opt-in)."),
                    Prop(SiteBuilderAliases.NewsletterTarget, "Use a Different List", target, "delivery", "Delivery", 0, "Optional. Leave empty to use the website's newsletter (Settings › Marketing), e.g. choose another list for a campaign page."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        await EnsureElementAsync(
                SiteBuilderAliases.NewsletterSettingsKey, SiteBuilderAliases.NewsletterSettings, "Newsletter Signup Settings",
                "Newsletter signup appearance.", "icon-settings", SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    Prop("variant", "Style", style, "layout", "Layout", 0, "Stacked: text above the form. Inline: email and button on one line. Card: in a raised card. Banner: a full-width coloured band."),
                    .. layoutAppearance,
                    Prop(SiteBuilderAliases.AnchorId, "Anchor Id", dts.TextBox, "advanced", "Advanced", 10, "Lets you link straight to the signup, e.g. \"newsletter\" → yoursite.com/page#newsletter."),
                    Prop(SiteBuilderAliases.HideBlock, "Hide This Block", dts.TrueFalse, "responsive", "Responsive", 2, "Temporarily hide the signup without deleting it."),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
        return target;
    }

    internal const string NewsletterDescription =
        "Collects newsletter signups for Mailchimp, Brevo, HubSpot, Klaviyo, Kit, ActiveCampaign or MailerLite.";

    /// <summary>The Marketing tab of the site configuration (Site Settings and Global Defaults).</summary>
    private static IEnumerable<SchemaPropertyDefinition> MarketingDefinitions(StarterKitDataTypeSet dts, IDataType newsletterTarget) =>
    [
        Prop(SiteBuilderAliases.NewsletterTarget, "Newsletter", newsletterTarget, "marketing", "Marketing", 0,
            "Pick a tool, enter its API key, then choose a list. Used by every Newsletter Signup block and by contact forms that offer the newsletter."),
        Prop(SiteBuilderAliases.MetaPixelId, "Meta (Facebook) Pixel ID", dts.TextBox, "marketing", "Marketing", 1,
            "Numbers only, e.g. 123456789012345. Loads only after a visitor accepts marketing cookies."),
        Prop(SiteBuilderAliases.GoogleAdsId, "Google Ads Tag ID", dts.TextBox, "marketing", "Marketing", 2,
            "AW-XXXXXXXXX. Loads only after a visitor accepts marketing cookies."),
        Prop(SiteBuilderAliases.LinkedInPartnerId, "LinkedIn Insight Partner ID", dts.TextBox, "marketing", "Marketing", 3,
            "Numbers only. Loads only after a visitor accepts marketing cookies."),
        Prop(SiteBuilderAliases.TikTokPixelId, "TikTok Pixel ID", dts.TextBox, "marketing", "Marketing", 4,
            "Letters and numbers, e.g. C4ABCDEFGHIJ1234567. Loads only after a visitor accepts marketing cookies."),
        Prop(SiteBuilderAliases.ClarityProjectId, "Microsoft Clarity Project ID", dts.TextBox, "marketing", "Marketing", 5,
            "Heatmaps and session recordings. Loads only after a visitor accepts analytics cookies."),
        Prop(SiteBuilderAliases.HotjarSiteId, "Hotjar Site ID", dts.TextBox, "marketing", "Marketing", 6,
            "Numbers only. Loads only after a visitor accepts analytics cookies."),
    ];
}
