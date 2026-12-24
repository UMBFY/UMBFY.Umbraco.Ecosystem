using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.ContentStudio.Apply;

/// <summary>
/// Production page creator over <see cref="IContentEditingService"/>, the service behind the backoffice's own Save.
/// </summary>
public sealed class UmbracoContentStudioPageCreator : IContentStudioPageCreator
{
    private readonly IContentEditingService _editing;
    private readonly IContentTypeService _contentTypes;

    public UmbracoContentStudioPageCreator(IContentEditingService editing, IContentTypeService contentTypes)
    {
        _editing = editing ?? throw new ArgumentNullException(nameof(editing));
        _contentTypes = contentTypes ?? throw new ArgumentNullException(nameof(contentTypes));
    }

    public bool VariesByCulture(Guid documentTypeKey) =>
        _contentTypes.Get(documentTypeKey)?.Variations.HasFlag(ContentVariation.Culture) == true;

    public async Task<ContentStudioPageCreateResult> CreateDraftAsync(
        ContentStudioPageCreateModel page,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        cancellationToken.ThrowIfCancellationRequested();

        IContentType? type = _contentTypes.Get(page.DocumentTypeKey);
        if (type is null)
            return Fail("The document type no longer exists.");

        // An earlier request may have created the page and stopped before recording it.
        IContent? existing = await _editing.GetAsync(page.Key).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing.ContentType.Key == page.DocumentTypeKey
                ? new ContentStudioPageCreateResult { Success = true }
                : Fail("Another document already uses this page's key.");
        }

        string? culture = type.Variations.HasFlag(ContentVariation.Culture) ? page.Culture : null;
        if (culture is { Length: 0 })
            return Fail("Select a language before creating this page.");

        var model = new ContentCreateModel
        {
            Key = page.Key,
            ContentTypeKey = type.Key,
            ParentKey = page.ParentKey,
            TemplateKey = type.DefaultTemplate?.Key,
            Variants = [new VariantModel { Culture = culture, Segment = null, Name = page.Name }],
            Properties =
            [
                .. page.Values.Select(v => new PropertyValueModel
                {
                    Alias = v.Alias,
                    Culture = v.VariesByCulture ? culture : null,
                    Segment = null,
                    Value = v.Value is JsonValue text ? text.GetValue<string>() : v.Value,
                }),
            ],
        };

        Attempt<ContentCreateResult, ContentEditingOperationStatus> attempt =
            await _editing.CreateAsync(model, userKey).ConfigureAwait(false);
        if (!attempt.Success || attempt.Result.Content is null)
            return Fail($"Umbraco did not create the page: {attempt.Status}.");

        return new ContentStudioPageCreateResult
        {
            Success = true,
            IncompleteFields =
                [.. attempt.Result.ValidationResult.ValidationErrors.Select(e => e.Alias).Distinct(StringComparer.Ordinal)],
        };
    }

    private static ContentStudioPageCreateResult Fail(string message) => new() { Success = false, FailureMessage = message };
}
