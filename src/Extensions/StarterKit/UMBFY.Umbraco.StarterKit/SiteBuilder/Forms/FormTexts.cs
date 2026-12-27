using System.Globalization;
using Umbraco.Cms.Core.Dictionary;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>
/// Visitor-facing texts of the Contact Form and Newsletter Signup (0.90): labels, validation messages and status
/// messages. Each has an Umbraco Dictionary key (Translation section, <c>Umbfy.Forms.*</c>) so a site can translate
/// it per language; an empty or missing translation falls back to the English default.
/// </summary>
public sealed class FormTexts
{
    public const string Prefix = "Umbfy.Forms.";

    // Labels.
    public const string Name = Prefix + "Name";
    public const string Email = Prefix + "Email";
    public const string Phone = Prefix + "Phone";
    public const string Company = Prefix + "Company";
    public const string Subject = Prefix + "Subject";
    public const string Topic = Prefix + "Topic";
    public const string TopicPlaceholder = Prefix + "TopicPlaceholder";
    public const string Message = Prefix + "Message";
    public const string FirstName = Prefix + "FirstName";
    public const string LastName = Prefix + "LastName";
    public const string Send = Prefix + "Send";
    public const string Subscribe = Prefix + "Subscribe";
    public const string ContactSent = Prefix + "ContactSent";
    public const string NewsletterThanks = Prefix + "NewsletterThanks";
    public const string NewsletterConfirm = Prefix + "NewsletterConfirm";
    public const string PrivacyPolicy = Prefix + "PrivacyPolicy";
    public const string ContactDetails = Prefix + "ContactDetails";

    // Validation.
    public const string Required = Prefix + "Required";
    public const string NameRequired = Prefix + "NameRequired";
    public const string MessageRequired = Prefix + "MessageRequired";
    public const string InvalidEmail = Prefix + "InvalidEmail";
    public const string TooLong = Prefix + "TooLong";
    public const string TickBox = Prefix + "TickBox";
    public const string ChooseTopic = Prefix + "ChooseTopic";

    // Status.
    public const string SendFailed = Prefix + "SendFailed";
    public const string GenericError = Prefix + "GenericError";
    public const string NetworkError = Prefix + "NetworkError";
    public const string Expired = Prefix + "Expired";
    public const string SessionExpired = Prefix + "SessionExpired";
    public const string TooMany = Prefix + "TooMany";
    public const string Unavailable = Prefix + "Unavailable";
    public const string EmailUs = Prefix + "EmailUs";
    public const string NewsletterRejected = Prefix + "NewsletterRejected";
    public const string NewsletterError = Prefix + "NewsletterError";
    public const string NewsletterUnavailable = Prefix + "NewsletterUnavailable";

    // Map & Location (0.96): visitor texts of the map block, translated with the other visitor texts.
    public const string MapShow = Prefix + "MapShow";
    public const string MapNotice = Prefix + "MapNotice";
    public const string MapOpenIn = Prefix + "MapOpenIn";
    public const string MapDirections = Prefix + "MapDirections";
    public const string MapOpeningHours = Prefix + "MapOpeningHours";

    // Safe Embed and Code Block (0.97).
    public const string EmbedShow = Prefix + "EmbedShow";
    public const string EmbedNotice = Prefix + "EmbedNotice";
    public const string EmbedOpen = Prefix + "EmbedOpen";
    public const string CodeCopy = Prefix + "CodeCopy";
    public const string CodeCopied = Prefix + "CodeCopied";

    // Cookie banner.
    public const string CookieTitle = Prefix + "CookieTitle";
    public const string CookieText = Prefix + "CookieText";
    public const string CookiePolicy = Prefix + "CookiePolicy";
    public const string CookieCategories = Prefix + "CookieCategories";
    public const string CookieNecessary = Prefix + "CookieNecessary";
    public const string CookieNecessaryHelp = Prefix + "CookieNecessaryHelp";
    public const string CookieAnalytics = Prefix + "CookieAnalytics";
    public const string CookieAnalyticsHelp = Prefix + "CookieAnalyticsHelp";
    public const string CookieMarketing = Prefix + "CookieMarketing";
    public const string CookieMarketingHelp = Prefix + "CookieMarketingHelp";
    public const string CookieReject = Prefix + "CookieReject";
    public const string CookieAccept = Prefix + "CookieAccept";
    public const string CookieCustomise = Prefix + "CookieCustomise";
    public const string CookieSave = Prefix + "CookieSave";
    public const string CookieSettings = Prefix + "CookieSettings";

    /// <summary>Every key with its English default (also the value seeded into the Dictionary on install).</summary>
    public static readonly IReadOnlyDictionary<string, string> Defaults = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Name] = "Name",
        [Email] = "Email",
        [Phone] = "Phone",
        [Company] = "Company",
        [Subject] = "Subject",
        [Topic] = "Topic",
        [TopicPlaceholder] = "Choose a topic",
        [Message] = "Message",
        [FirstName] = "First name",
        [LastName] = "Last name",
        [Send] = "Send message",
        [Subscribe] = "Subscribe",
        [ContactSent] = "Thanks — we'll be in touch soon.",
        [NewsletterThanks] = "Thanks for subscribing!",
        [NewsletterConfirm] = "Almost done: please check your inbox and click the link to confirm.",
        [PrivacyPolicy] = "Privacy policy",
        [ContactDetails] = "Contact details",
        [Required] = "This field is required.",
        [NameRequired] = "Please enter your name.",
        [MessageRequired] = "Please enter a message.",
        [InvalidEmail] = "Please enter a valid email address.",
        [TooLong] = "This is too long.",
        [TickBox] = "Please tick the box to continue.",
        [ChooseTopic] = "Please choose a topic.",
        [SendFailed] = "Sorry, your message could not be sent. Please check the form and try again.",
        [GenericError] = "Sorry, something went wrong. Please try again.",
        [NetworkError] = "Network error — please check your connection and try again.",
        [Expired] = "This form has expired. Please reload the page and try again.",
        [SessionExpired] = "Your session expired. Please reload the page and try again.",
        [TooMany] = "Too many attempts. Please try again in a few minutes.",
        [Unavailable] = "This form is no longer available.",
        [EmailUs] = "Sorry, your message could not be sent right now. Please email us instead.",
        [NewsletterRejected] = "That email address can't be subscribed. Please check it or use another one.",
        [NewsletterError] = "Sorry, that didn't work. Please check the form and try again.",
        [NewsletterUnavailable] = "Sorry, signups are not working right now. Please try again later.",
        [MapShow] = "Show map",
        [MapNotice] = "The map loads from {0} when you choose to show it.",
        [MapOpenIn] = "Open in {0}",
        [MapDirections] = "Get directions",
        [MapOpeningHours] = "Opening hours",
        [EmbedShow] = "Show content",
        [EmbedNotice] = "This content loads from {0} when you choose to show it.",
        [EmbedOpen] = "Open in a new tab",
        [CodeCopy] = "Copy",
        [CodeCopied] = "Copied",
        [CookieTitle] = "Cookies",
        [CookieText] = Privacy.UmbfyConsentSettings.DefaultBannerText,
        [CookiePolicy] = "Cookie policy",
        [CookieCategories] = "Cookie categories",
        [CookieNecessary] = "Necessary",
        [CookieNecessaryHelp] = "Keeps the website working and secure. Always on.",
        [CookieAnalytics] = "Analytics",
        [CookieAnalyticsHelp] = "Statistics that help us improve the website.",
        [CookieMarketing] = "Marketing",
        [CookieMarketingHelp] = "Personalised advertising and content from other websites, such as videos.",
        [CookieReject] = "Reject all",
        [CookieAccept] = "Accept all",
        [CookieCustomise] = "Customise",
        [CookieSave] = "Save choices",
        [CookieSettings] = "Cookie settings",
    };

    /// <summary>The English texts (tests, and sites without translations).</summary>
    public static FormTexts Default { get; } = new(new Dictionary<string, string>(StringComparer.Ordinal));

    private readonly IReadOnlyDictionary<string, string> _values;

    public FormTexts(IReadOnlyDictionary<string, string> values) => _values = values;

    /// <summary>The site's text for a key, else the English default.</summary>
    public string this[string key] =>
        _values.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : Defaults.TryGetValue(key, out string? fallback) ? fallback : key;

    /// <summary>
    /// The site's own text for a key, or null when it is not translated or reads the same as the English default
    /// (the seeded value), so pages only carry texts that differ.
    /// </summary>
    public string? Own(string key) =>
        _values.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value) &&
        !(Defaults.TryGetValue(key, out string? fallback) && string.Equals(value, fallback, StringComparison.Ordinal))
            ? value
            : null;
}

/// <summary>Resolves <see cref="FormTexts"/> from the Umbraco Dictionary for a culture.</summary>
public interface IUmbfyFormTexts
{
    /// <summary>Texts in <paramref name="culture"/> (null: the current UI culture).</summary>
    FormTexts For(CultureInfo? culture = null);
}

public sealed class UmbfyFormTexts : IUmbfyFormTexts
{
    private readonly ICultureDictionaryFactory _dictionaries;

    public UmbfyFormTexts(ICultureDictionaryFactory dictionaries) => _dictionaries = dictionaries;

    public FormTexts For(CultureInfo? culture = null)
    {
        CultureInfo before = CultureInfo.CurrentUICulture;
        try
        {
            // The culture dictionary reads the current UI culture.
            if (culture is not null)
            {
                CultureInfo.CurrentUICulture = culture;
            }

            ICultureDictionary dictionary = _dictionaries.CreateDictionary();
            Dictionary<string, string> values = new(StringComparer.Ordinal);
            foreach (string key in FormTexts.Defaults.Keys)
            {
                string? value = dictionary[key];
                if (!string.IsNullOrWhiteSpace(value))
                {
                    values[key] = value.Trim();
                }
            }

            return values.Count == 0 ? FormTexts.Default : new FormTexts(values);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // No dictionary (e.g. during install): English texts.
            return FormTexts.Default;
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    /// <summary>The culture a form was rendered in (posted as <c>_lang</c>), or null when unknown.</summary>
    public static CultureInfo? Culture(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 20)
        {
            return null;
        }

        try
        {
            return CultureInfo.GetCultureInfo(name.Trim(), predefinedOnly: true);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
