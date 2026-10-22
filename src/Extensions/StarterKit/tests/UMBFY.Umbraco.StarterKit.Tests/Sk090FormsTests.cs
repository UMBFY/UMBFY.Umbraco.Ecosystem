using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.90: translatable form texts, topic select, required phone, contact details and thank-you pages.</summary>
public sealed class Sk090FormsTests
{
    private static readonly SiteBuilderMarkupRenderer Renderer = new();
    private static readonly string Root = FindRoot();
    private static readonly string Package = Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit");

    private static ContactFormRenderModel Contact(
        FormTexts? texts = null,
        string? culture = null,
        bool showPhone = false,
        bool phoneRequired = false,
        bool showSubject = true,
        IReadOnlyList<string>? topics = null,
        ContactDetails? details = null,
        string? heading = "Talk to us") =>
        new(heading, null, showPhone, false, showSubject, null, null, null, "Send message", "Thanks!", ContactFormFields.Endpoint,
            Guid.NewGuid(), Guid.NewGuid(), "__RequestVerificationToken", "tok", "ts", "stacked", "umbfy-block umbfy-contact-form", null, null,
            "cf1", false, false, false, true, Texts: texts, Culture: culture, PhoneRequired: phoneRequired, Topics: topics, Details: details);

    private static NewsletterRenderModel Newsletter(FormTexts? texts = null, string? culture = null, string? result = null) =>
        new("Join", null, "none", null, null, null, "Subscribe", "Thanks!", "/umbraco/umbfy/forms/newsletter", Guid.NewGuid(), Guid.NewGuid(),
            "ts", "inline", "umbfy-block umbfy-newsletter", null, null, "nl1", result, false, null, Texts: texts, Culture: culture);

    private static FormTexts Dutch() => new(new Dictionary<string, string>
    {
        [FormTexts.Name] = "Naam",
        [FormTexts.Required] = "Dit veld is verplicht.",
        [FormTexts.InvalidEmail] = FormTexts.Defaults[FormTexts.InvalidEmail],
        [FormTexts.NameRequired] = "Vul je naam in.",
        [FormTexts.NewsletterError] = "Dat lukte niet.",
        [FormTexts.Topic] = "  ",
    });

    [Fact]
    public void Texts_FallBackToEnglish_AndOwnOnlyReturnsRealTranslations()
    {
        FormTexts nl = Dutch();
        Assert.Equal("Naam", nl[FormTexts.Name]);
        Assert.Equal("Email", nl[FormTexts.Email]);
        Assert.Equal("Topic", nl[FormTexts.Topic]); // whitespace = not translated
        Assert.Equal("Dit veld is verplicht.", nl.Own(FormTexts.Required));
        Assert.Null(nl.Own(FormTexts.InvalidEmail)); // equals the seeded English value
        Assert.Null(nl.Own(FormTexts.TooLong));
        Assert.Null(FormTexts.Default.Own(FormTexts.Name));
        Assert.Equal("Umbfy.Forms.Unknown", FormTexts.Default["Umbfy.Forms.Unknown"]);
    }

    [Fact]
    public void EveryKey_IsUnderThePrefix_AndHasAnEnglishDefault()
    {
        string[] constants = typeof(FormTexts).GetFields()
            .Where(f => f.IsLiteral && f.Name != nameof(FormTexts.Prefix))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToArray();
        Assert.NotEmpty(constants);
        Assert.All(constants, key =>
        {
            Assert.StartsWith(FormTexts.Prefix, key);
            Assert.False(string.IsNullOrWhiteSpace(FormTexts.Defaults[key]));
        });
        Assert.Equal(constants.Length, FormTexts.Defaults.Count);
    }

    [Theory]
    [InlineData("nl-NL", "nl-NL")]
    [InlineData("en", "en")]
    [InlineData("xx-not-a-culture", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void PostedCulture_IsOnlyAcceptedWhenItIsReal(string? posted, string? expected) =>
        Assert.Equal(expected, UmbfyFormTexts.Culture(posted)?.Name);

    [Fact]
    public void DefaultMarkup_HasNoMessageAttributesOrLanguage_AndEnglishLabels()
    {
        string html = Renderer.RenderContactForm(Contact());
        Assert.DoesNotContain("data-msg-", html);
        Assert.DoesNotContain("name=\"_lang\"", html);
        Assert.Contains(">Name <span", html);
        Assert.Contains("name=\"subject\" type=\"text\"", html);
        Assert.DoesNotContain("<select", html);
        Assert.DoesNotContain("umbfy-contact-form__details", html);
    }

    [Fact]
    public void TranslatedForm_UsesTheTexts_CarriesOnlyOwnMessages_AndPostsItsCulture()
    {
        string html = Renderer.RenderContactForm(Contact(Dutch(), "nl-NL"));
        Assert.Contains(">Naam <span", html);
        Assert.Contains("data-msg-required=\"Dit veld is verplicht.\"", html);
        Assert.DoesNotContain("data-msg-email", html);
        Assert.Contains("<input type=\"hidden\" name=\"_lang\" value=\"nl-NL\"", html);
    }

    [Fact]
    public void Topics_RenderARequiredSelect_InsteadOfTheSubjectField()
    {
        string html = Renderer.RenderContactForm(Contact(topics: ["Sales", "Support & billing"]));
        Assert.Contains("<select id=\"cf1-subject\" name=\"subject\" required", html);
        Assert.Contains("<option value=\"\">Choose a topic</option><option>Sales</option><option>Support &amp; billing</option>", html);
        Assert.Contains("id=\"cf1-subject-error\"", html);
        Assert.DoesNotContain("name=\"subject\" type=\"text\"", html);
    }

    [Fact]
    public void PhoneRequired_ShowsARequiredPhoneField_EvenWhenShowPhoneIsOff()
    {
        Assert.DoesNotContain("name=\"phone\"", Renderer.RenderContactForm(Contact()));
        string optional = Renderer.RenderContactForm(Contact(showPhone: true));
        Assert.Matches("<input[^>]*name=\"phone\"(?![^>]*required)[^>]*>", optional);
        string required = Renderer.RenderContactForm(Contact(phoneRequired: true));
        Assert.Matches("<input[^>]*name=\"phone\"[^>]*required", required);
    }

    [Fact]
    public void ContactDetails_RenderLinksAndKeepLineBreaks()
    {
        string html = Renderer.RenderContactForm(Contact(
            details: new ContactDetails(" hello@example.com ", "+44 (0)20 1234 5678", "1 High Street\nLondon", "Mon–Fri 9–17"), heading: null));
        Assert.Contains("<ul class=\"umbfy-contact-form__details\" aria-label=\"Contact details\">", html);
        Assert.Contains("<a href=\"mailto:hello@example.com\">hello@example.com</a>", html);
        Assert.Contains("<a href=\"tel:+4402012345678\">+44 (0)20 1234 5678</a>", html);
        Assert.Contains("1 High Street<br>London", html);
        Assert.Contains("data-icon=\"clock\"", html);
        Assert.Contains("umbfy-contact-form__intro", html); // details alone still render the intro column
    }

    [Fact]
    public void ContactDetails_DropAnInvalidEmail_AndEscapeEverything()
    {
        string html = Renderer.RenderContactForm(Contact(details: new ContactDetails("not an email", "call <me>", "<b>x</b>", null)));
        Assert.DoesNotContain("mailto:", html);
        Assert.DoesNotContain("tel:", html);
        Assert.Contains("<span>call &lt;me&gt;</span>", html);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>x</b>", html);
    }

    [Theory]
    [InlineData("+1 555 0100", "tel:+15550100")]
    [InlineData("020 7946 0958", "tel:02079460958")]
    [InlineData("12", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void TelHref_KeepsDigitsAndALeadingPlus(string? phone, string? expected) =>
        Assert.Equal(expected, ContactDetails.TelHref(phone));

    [Fact]
    public void ParseTopics_TrimsDeDuplicatesAndCaps()
    {
        Assert.Empty(ContactFormRules.ParseTopics(null));
        Assert.Equal(["Sales", "Support"], ContactFormRules.ParseTopics(" Sales \r\n\r\nsales\nSupport\n" + new string('x', 101)));
        Assert.Equal(20, ContactFormRules.ParseTopics(string.Join('\n', Enumerable.Range(1, 30).Select(i => "T" + i))).Count);
    }

    private static ContactFormInput Input(string? phone = null, string? subject = null) =>
        new("Ada", "ada@example.com", phone, null, subject, "Hello", false);

    [Fact]
    public void Validator_EnforcesTopicsAndRequiredPhone_InTheFormsLanguage()
    {
        ContactFormRules rules = new(false, PhoneRequired: true, Topics: ["Sales", "Support"]);
        IReadOnlyDictionary<string, string> errors = ContactFormValidator.Validate(Input(subject: "Hacked"), rules, Dutch());
        Assert.Equal("Dit veld is verplicht.", errors[ContactFormFields.Phone]);
        Assert.Equal("Please choose a topic.", errors[ContactFormFields.Subject]);

        Assert.Empty(ContactFormValidator.Validate(Input("+1 555 0100", "Sales"), rules, FormTexts.Default));
        Assert.Contains(ContactFormFields.Subject, ContactFormValidator.Validate(Input("1", "sales"), rules, FormTexts.Default).Keys);
    }

    [Fact]
    public void Validator_WithoutRules_BehavesAsBefore()
    {
        Assert.Empty(ContactFormValidator.Validate(Input(subject: "Anything"), requireConsent: false));
        Assert.Equal("Please enter your name.",
            ContactFormValidator.Validate(Input() with { Name = "" }, requireConsent: false)[ContactFormFields.Name]);
        Assert.Equal("Vul je naam in.",
            ContactFormValidator.Validate(Input() with { Name = "" }, new ContactFormRules(false), Dutch())[ContactFormFields.Name]);
    }

    [Fact]
    public void Newsletter_UsesTexts_AndPostsItsCulture()
    {
        string english = Renderer.RenderNewsletter(Newsletter(result: "error"));
        Assert.Contains("Sorry, that didn", english); // the apostrophe is HTML-encoded
        Assert.DoesNotContain("name=\"_lang\"", english);

        string dutch = Renderer.RenderNewsletter(Newsletter(Dutch(), "nl-NL", "error"));
        Assert.Contains("Dat lukte niet.", dutch);
        Assert.Contains("data-msg-required=\"Dit veld is verplicht.\"", dutch);
        Assert.Contains("name=\"_lang\" value=\"nl-NL\"", dutch);
    }

    [Fact]
    public void Script_ReadsMessagesFromTheForm_AndFollowsOnlySafeRedirects()
    {
        string js = File.ReadAllText(Path.Combine(Package, "Client/public/umbfy-forms.js"));
        Assert.Contains("form.getAttribute(\"data-msg-\" + key)", js);
        Assert.Contains("/^(\\/(?!\\/)|https?:\\/\\/)/.test(data.redirect)", js);

        // The script's built-in messages are the English defaults the server renders.
        (string Js, string Key)[] pairs =
        [
            ("required", FormTexts.Required), ("email", FormTexts.InvalidEmail), ("long", FormTexts.TooLong),
            ("tick", FormTexts.TickBox), ("choose", FormTexts.ChooseTopic), ("error", FormTexts.GenericError), ("network", FormTexts.NetworkError),
        ];
        foreach ((string jsKey, string key) in pairs)
        {
            Assert.Contains("    " + jsKey + ": \"" + FormTexts.Defaults[key] + "\",", js);
        }

        Regex redirect = new("^(\\/(?!\\/)|https?:\\/\\/)");
        Assert.Matches(redirect, "/thank-you/");
        Assert.Matches(redirect, "https://example.com/thanks");
        Assert.DoesNotMatch(redirect, "//evil.example");
        Assert.DoesNotMatch(redirect, "javascript:alert(1)");
    }

    [Fact]
    public void Schema_AddsTheNewFieldsAdditively_AndSeedsTheDictionary()
    {
        string schema = File.ReadAllText(Path.Combine(Package, "Components/Schema/StarterKitComponentSchemaInstaller.Forms.cs"));
        foreach (string alias in new[] { "phoneRequired", "topicOptions", "contactEmail", "contactPhone", "contactAddress", "openingHours" })
        {
            Assert.Contains("Prop(\"" + alias + "\"", schema);
        }

        Assert.Contains("Prop(SiteBuilderAliases.ThankYouPage", schema);
        Assert.Contains("EnsureMissingPropertiesAsync", schema);
        Assert.Contains("\"Umbfy.Forms\"", schema);
        Assert.Equal("thankYouPage", UMBFY.Umbraco.StarterKit.SiteBuilder.SiteBuilderAliases.ThankYouPage);

        string design = File.ReadAllText(Path.Combine(Package, "Components/Schema/StarterKitComponentSchemaInstaller.Design.cs"));
        Assert.Contains("await EnsureFormFieldsAsync(", design);
    }

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
