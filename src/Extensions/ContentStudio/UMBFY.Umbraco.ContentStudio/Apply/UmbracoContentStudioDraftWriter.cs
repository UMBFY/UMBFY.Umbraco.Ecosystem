using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.ContentStudio.Apply;

/// <summary>
/// Draft-only writer via <see cref="IContentEditingService.UpdateAsync"/>. Never publishes,
/// schedules, or unpublishes content.
/// </summary>
public sealed class UmbracoContentStudioDraftWriter : IContentStudioDraftWriter
{
    private readonly IContentEditingService _editing;
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;

    public UmbracoContentStudioDraftWriter(
        IContentEditingService editing,
        IContentService content,
        IIdKeyMap idKeys)
    {
        _editing = editing ?? throw new ArgumentNullException(nameof(editing));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
    }

    public async Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
        Guid contentKey,
        ContentUpdateModel updateModel,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateModel);
        cancellationToken.ThrowIfCancellationRequested();

        ContentUpdateModel prepared = EnsureRequiredVariants(contentKey, updateModel);
        Attempt<ContentUpdateResult, ContentEditingOperationStatus> attempt = await _editing
            .UpdateAsync(contentKey, prepared, userKey)
            .ConfigureAwait(false);

        if (!attempt.Success || attempt.Result?.Content is null)
        {
            return new ContentStudioDraftWriteResult
            {
                Success = false,
                FailureKind = attempt.Status.ToString(),
                FailureMessage = Truncate($"Draft update failed: {attempt.Status}", 512),
            };
        }

        IContent content = attempt.Result.Content;
        return new ContentStudioDraftWriteResult
        {
            Success = true,
            AfterContentVersionId = content.VersionId.ToString(),
        };
    }

    /// <summary>
    /// Umbraco 17.6+/18 ContentEditingService requires an explicit "invariant variant"
    /// (<c>Culture=null</c>, <c>Segment=null</c>) for invariant documents (and matching culture
    /// variants when culture-varying). Omitting <see cref="ContentEditingModelBase.Variants"/>
    /// yields <c>ContentTypeCultureVarianceMismatch</c>. Property cultures that do not match the
    /// content type's variance (e.g. job culture <c>en-US</c> on an invariant Starter Kit page)
    /// are coerced before update.
    /// </summary>
    internal ContentUpdateModel EnsureRequiredVariants(Guid contentKey, ContentUpdateModel updateModel)
    {
        Attempt<int> id = _idKeys.GetIdForKey(contentKey, UmbracoObjectTypes.Document);
        IContent? content = id.Success ? _content.GetById(id.Result) : null;
        if (content is null)
            return updateModel;

        bool variesByCulture = content.ContentType.Variations.HasFlag(ContentVariation.Culture);
        string documentName = content.Name ?? string.Empty;
        if (string.IsNullOrWhiteSpace(documentName))
            documentName = content.ContentType.Name ?? content.ContentType.Alias;

        return NormalizeForContentType(
            updateModel,
            variesByCulture,
            documentName,
            culture => culture is null ? documentName : content.GetCultureName(culture) ?? documentName);
    }

    /// <summary>
    /// Pure culture/variant normalization used by <see cref="EnsureRequiredVariants"/>. Exposed for unit tests.
    /// </summary>
    internal static ContentUpdateModel NormalizeForContentType(
        ContentUpdateModel updateModel,
        bool variesByCulture,
        string documentName,
        Func<string?, string> resolveVariantName)
    {
        ArgumentNullException.ThrowIfNull(updateModel);
        ArgumentNullException.ThrowIfNull(resolveVariantName);

        if (!variesByCulture)
        {
            // Invariant documents: strip culture from properties and force a single invariant variant.
            // Pre-set Variants with a culture code also cause ContentTypeCultureVarianceMismatch.
            if (updateModel.Properties is not null)
            {
                updateModel.Properties = updateModel.Properties
                    .Select(p => new PropertyValueModel
                    {
                        Alias = p.Alias,
                        Value = p.Value,
                        Culture = null,
                        Segment = string.IsNullOrWhiteSpace(p.Segment) ? null : p.Segment,
                    })
                    .ToArray();
            }

            string invariantName = resolveVariantName(null);
            if (string.IsNullOrWhiteSpace(invariantName))
                invariantName = documentName;

            updateModel.Variants =
            [
                new VariantModel
                {
                    Culture = null,
                    Segment = null,
                    Name = invariantName,
                },
            ];
            return updateModel;
        }

        // Culture-variant documents: never rewrite caller-supplied Variants (avoids touching
        // unintended cultures). Only synthesize when omitted.
        if (updateModel.Variants is not null && updateModel.Variants.Any())
            return updateModel;

        IReadOnlyList<string?> cultures = (updateModel.Properties ?? [])
            .Select(p => string.IsNullOrWhiteSpace(p.Culture) ? null : p.Culture.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .DefaultIfEmpty(null)
            .ToArray();

        var variants = new List<VariantModel>(cultures.Count);
        foreach (string? culture in cultures)
        {
            string name = resolveVariantName(culture);
            if (string.IsNullOrWhiteSpace(name))
                name = documentName;

            variants.Add(new VariantModel
            {
                Culture = culture,
                Segment = null,
                Name = name,
            });
        }

        updateModel.Variants = variants;
        return updateModel;
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
