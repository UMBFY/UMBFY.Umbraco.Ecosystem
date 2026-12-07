using UMBFY.Umbraco.StarterKit.Components;
using System.Globalization;
using System.Net.Mail;
using Microsoft.AspNetCore.DataProtection;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>Render model for the Contact Form block.</summary>
public sealed record ContactFormRenderModel(
    string? Heading,
    string? Description,
    bool ShowPhone,
    bool ShowCompany,
    bool ShowSubject,
    string? ConsentText,
    string? PrivacyUrl,
    string? PrivacyLabel,
    string SubmitLabel,
    string SuccessMessage,
    string ActionUrl,
    Guid PageKey,
    Guid BlockKey,
    string AntiforgeryFieldName,
    string AntiforgeryToken,
    string TimingToken,
    string VariantId,
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string InstanceId,
    bool ShowSuccess,
    bool ShowError,
    bool IsPreview,
    bool DeliveryConfigured,
    string? NewsletterOptIn = null,
    UmbfyTextStyle? HeadingStyle = null,
    HeadingValue? HeadingChrome = null,
    UmbfyTextStyle? LeadStyle = null,
    FormTexts? Texts = null,
    string? Culture = null,
    bool PhoneRequired = false,
    IReadOnlyList<string>? Topics = null,
    ContactDetails? Details = null);

/// <summary>
/// Contact details shown with the form (0.90): an email (mailto), a phone (tel), a postal address and opening hours.
/// Address and hours keep their line breaks.
/// </summary>
public sealed record ContactDetails(string? Email, string? Phone, string? Address, string? Hours)
{
    public bool Any => !string.IsNullOrWhiteSpace(Email) || !string.IsNullOrWhiteSpace(Phone) ||
                       !string.IsNullOrWhiteSpace(Address) || !string.IsNullOrWhiteSpace(Hours);

    /// <summary>The number for a tel: link: digits and a leading +, nothing else.</summary>
    public static string? TelHref(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        string trimmed = phone.Trim();
        string digits = new(trimmed.Where(char.IsAsciiDigit).ToArray());
        return digits.Length is < 3 or > 20 ? null : "tel:" + (trimmed.StartsWith('+') ? "+" : string.Empty) + digits;
    }
}

/// <summary>Posted contact form values (already trimmed).</summary>
public sealed record ContactFormInput(
    string Name,
    string Email,
    string? Phone,
    string? Company,
    string? Subject,
    string Message,
    bool Consent);

/// <summary>What a contact form asks for (0.90), for the server-side check of a submission.</summary>
public sealed record ContactFormRules(bool RequireConsent, bool PhoneRequired = false, IReadOnlyList<string>? Topics = null)
{
    /// <summary>Topic Options: one per line, trimmed, de-duplicated, at most 20 of up to 100 characters.</summary>
    public static IReadOnlyList<string> ParseTopics(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(t => t.Length is > 0 and <= 100)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(20)
                .ToArray();
}

public static class ContactFormFields
{
    public const string Name = "name";
    public const string Email = "email";
    public const string Phone = "phone";
    public const string Company = "company";
    public const string Subject = "subject";
    public const string Message = "message";
    public const string Consent = "consent";
    public const string Honeypot = "website";
    public const string Timing = "_ts";
    public const string Page = "_page";
    public const string Block = "_block";
    public const string Language = "_lang";

    public const string Endpoint = "/umbraco/umbfy/forms/contact";
    public const string ResultQuery = "umbfy-form";
}

/// <summary>Server-side validation. Never trusts anything about where the submission is delivered.</summary>
public static class ContactFormValidator
{
    public const int MaxName = 200;
    public const int MaxEmail = 320;
    public const int MaxPhone = 50;
    public const int MaxCompany = 200;
    public const int MaxSubject = 200;
    public const int MaxMessage = 5000;

    public static IReadOnlyDictionary<string, string> Validate(ContactFormInput input, bool requireConsent) =>
        Validate(input, new ContactFormRules(requireConsent), FormTexts.Default);

    /// <summary>Checks a submission against what the form asks for, with messages in the form's language.</summary>
    public static IReadOnlyDictionary<string, string> Validate(ContactFormInput input, ContactFormRules rules, FormTexts texts)
    {
        Dictionary<string, string> errors = new(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            errors[ContactFormFields.Name] = texts[FormTexts.NameRequired];
        }
        else if (input.Name.Length > MaxName)
        {
            errors[ContactFormFields.Name] = texts[FormTexts.TooLong];
        }

        if (!IsEmail(input.Email))
        {
            errors[ContactFormFields.Email] = texts[FormTexts.InvalidEmail];
        }

        if (input.Phone is { Length: > MaxPhone })
        {
            errors[ContactFormFields.Phone] = texts[FormTexts.TooLong];
        }
        else if (rules.PhoneRequired && string.IsNullOrWhiteSpace(input.Phone))
        {
            errors[ContactFormFields.Phone] = texts[FormTexts.Required];
        }

        if (input.Company is { Length: > MaxCompany })
        {
            errors[ContactFormFields.Company] = texts[FormTexts.TooLong];
        }

        if (rules.Topics is { Count: > 0 } topics)
        {
            // A topic list: the answer must be one of its options (never free text from a tampered post).
            if (string.IsNullOrWhiteSpace(input.Subject) || !topics.Contains(input.Subject, StringComparer.Ordinal))
            {
                errors[ContactFormFields.Subject] = texts[FormTexts.ChooseTopic];
            }
        }
        else if (input.Subject is { Length: > MaxSubject })
        {
            errors[ContactFormFields.Subject] = texts[FormTexts.TooLong];
        }

        if (string.IsNullOrWhiteSpace(input.Message))
        {
            errors[ContactFormFields.Message] = texts[FormTexts.MessageRequired];
        }
        else if (input.Message.Length > MaxMessage)
        {
            errors[ContactFormFields.Message] = texts[FormTexts.TooLong];
        }

        if (rules.RequireConsent && !input.Consent)
        {
            errors[ContactFormFields.Consent] = texts[FormTexts.TickBox];
        }

        return errors;
    }

    public static bool IsEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxEmail || value.Any(char.IsWhiteSpace))
        {
            return false;
        }

        try
        {
            MailAddress address = new(value);
            return string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase) &&
                   address.Host.Contains('.', StringComparison.Ordinal);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Splits "a@x.com; b@y.com" into valid addresses.</summary>
    public static string[] Recipients(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(IsEmail)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(10)
                .ToArray();
}

/// <summary>
/// Signed "form rendered at" token binding a submission to the page + block it was rendered for.
/// Rejects instant (bot) submissions and stale forms without any server-side session state.
/// </summary>
public sealed class ContactFormTimingTokens
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);
    private readonly IDataProtector _protector;
    private readonly TimeProvider _time;

    public ContactFormTimingTokens(IDataProtectionProvider provider, TimeProvider? time = null)
    {
        _protector = provider.CreateProtector("UMBFY.StarterKit.ContactForm.v1");
        _time = time ?? TimeProvider.System;
    }

    public string Issue(Guid pageKey, Guid blockKey) =>
        _protector.Protect(string.Join(
            '|',
            _time.GetUtcNow().UtcTicks.ToString(CultureInfo.InvariantCulture),
            pageKey.ToString("N"),
            blockKey.ToString("N")));

    public TimingTokenResult Validate(string? token, Guid pageKey, Guid blockKey, int minimumSeconds)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return TimingTokenResult.Invalid;
        }

        string raw;
        try
        {
            raw = _protector.Unprotect(token);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return TimingTokenResult.Invalid;
        }

        string[] parts = raw.Split('|');
        if (parts.Length != 3 ||
            !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks) ||
            !string.Equals(parts[1], pageKey.ToString("N"), StringComparison.Ordinal) ||
            !string.Equals(parts[2], blockKey.ToString("N"), StringComparison.Ordinal))
        {
            return TimingTokenResult.Invalid;
        }

        TimeSpan age = _time.GetUtcNow() - new DateTimeOffset(ticks, TimeSpan.Zero);
        if (age < TimeSpan.FromSeconds(Math.Max(0, minimumSeconds)))
        {
            return TimingTokenResult.TooFast;
        }

        return age > MaxAge ? TimingTokenResult.Expired : TimingTokenResult.Valid;
    }
}

public enum TimingTokenResult
{
    Valid,
    Invalid,
    TooFast,
    Expired,
}
