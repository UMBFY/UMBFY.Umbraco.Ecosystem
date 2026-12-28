using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.90 forms: new Contact Form / Newsletter Signup fields (additive) and the visitor-facing form texts as Umbraco
/// Dictionary items, so every language can translate them in the Translation section.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string TopicOptionsHelp =
        "Optional. One topic per line, e.g. \"Sales\", \"Support\". Visitors must pick one; it is sent as the subject. Replaces the free-text Subject field.";

    internal const string ThankYouPageHelp =
        "Optional. After sending, visitors go to this page instead of seeing the thank-you message, e.g. for conversion tracking.";

    private async Task EnsureFormFieldsAsync(StarterKitDataTypeSet dts, List<string> created, CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(SiteBuilderAliases.ContactFormBlockKey) is { } contactForm)
        {
            await EnsureMissingPropertiesAsync(
                    contactForm,
                    [
                        Prop("phoneRequired", "Phone Number Is Required", dts.TrueFalse, "fields", "Fields", 8,
                            "Visitors must give a phone number. Turns on the phone field too."),
                        Prop("topicOptions", "Topic Options", dts.TextArea, "fields", "Fields", 9, TopicOptionsHelp),
                        Prop("contactEmail", "Email Address", dts.TextBox, "details", "Contact Details", 0,
                            "Optional. Shown with the form as a link that opens an email."),
                        Prop("contactPhone", "Phone Number", dts.TextBox, "details", "Contact Details", 1,
                            "Optional. Shown with the form; tapping it calls the number on phones."),
                        Prop("contactAddress", "Address", dts.TextArea, "details", "Contact Details", 2, "Optional. One line per address line."),
                        Prop("openingHours", "Opening Hours", dts.TextArea, "details", "Contact Details", 3, "Optional, e.g. \"Mon–Fri 9:00–17:00\"."),
                        Prop(SiteBuilderAliases.ThankYouPage, "Thank-you Page", dts.SingleLink, "delivery", "Delivery", 1, ThankYouPageHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(SiteBuilderAliases.NewsletterBlockKey) is { } newsletter)
        {
            await EnsureMissingPropertiesAsync(
                    newsletter,
                    [Prop(SiteBuilderAliases.ThankYouPage, "Thank-you Page", dts.SingleLink, "delivery", "Delivery", 1, ThankYouPageHelp)],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        await EnsureFormTextsAsync(created).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the <c>Umbfy.Forms.*</c> Dictionary items that are missing, under an <c>Umbfy.Forms</c> folder item, with
    /// the English text for the default language. Existing items and translations are never changed.
    /// </summary>
    private async Task EnsureFormTextsAsync(List<string> created)
    {
        if (_dictionary is null || _languages is null)
        {
            return;
        }

        try
        {
            ILanguage? language = await _languages.GetDefaultLanguageAsync().ConfigureAwait(false);
            if (language is null)
            {
                return;
            }

            const string folderKey = "Umbfy.Forms";
            IDictionaryItem? folder = await _dictionary.GetAsync(folderKey).ConfigureAwait(false);
            if (folder is null)
            {
                folder = new DictionaryItem(folderKey);
                if ((await CreateTextAsync(folder).ConfigureAwait(false)).Success)
                {
                    created.Add("dictionary:" + folderKey);
                }
                else
                {
                    return;
                }
            }

            foreach ((string key, string text) in FormTexts.Defaults)
            {
                if (await _dictionary.ExistsAsync(key).ConfigureAwait(false))
                {
                    continue;
                }

                DictionaryItem item = new(folder.Key, key);
                item.AddOrUpdateDictionaryValue(language, text);
                if ((await CreateTextAsync(item).ConfigureAwait(false)).Success)
                {
                    created.Add("dictionary:" + key);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Texts fall back to English without the items; never block the schema install.
            _logger.LogWarning(ex, "Could not create the Umbfy.Forms dictionary items");
        }
    }

    private Task<Attempt<IDictionaryItem, DictionaryItemOperationStatus>> CreateTextAsync(IDictionaryItem item) =>
        LockedAsync(Constants.Locks.Languages, () => _dictionary!.CreateAsync(item, Constants.Security.SuperUserKey));
}
