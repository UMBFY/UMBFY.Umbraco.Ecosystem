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
/// <remarks>
/// Umbraco 15+/17/18 <see cref="IContentEditingService.UpdateAsync"/> treats
/// <see cref="ContentEditingModelBase.Properties"/> as the authoritative property set for the
/// save. Callers may pass a partial patch (apply/revert); this writer merges live property values
/// (and culture variant names) before update so unrelated fields are preserved.
/// </remarks>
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

        ContentUpdateModel merged = MergeWithLiveContent(contentKey, updateModel);
        ContentUpdateModel prepared = EnsureRequiredVariants(contentKey, merged);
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
    /// Per-property culture/segment variance used to normalize patch keys before merge.
    /// </summary>
    internal readonly record struct PropertyVariance(bool VariesByCulture, bool VariesBySegment);

    /// <summary>
    /// Merges a partial patch onto the live draft property set so ContentEditingService does not
    /// clear omitted aliases/cultures/segments.
    /// </summary>
    internal ContentUpdateModel MergeWithLiveContent(Guid contentKey, ContentUpdateModel patch)
    {
        Attempt<int> id = _idKeys.GetIdForKey(contentKey, UmbracoObjectTypes.Document);
        IContent? content = id.Success ? _content.GetById(id.Result) : null;
        if (content is null)
            return patch;

        bool variesByCulture = content.ContentType.Variations.HasFlag(ContentVariation.Culture);
        var propertyVariances = new Dictionary<string, PropertyVariance>(StringComparer.OrdinalIgnoreCase);
        var existing = new List<(string Alias, string? Culture, string? Segment, object? Value)>();
        foreach (IProperty property in content.Properties)
        {
            propertyVariances[property.Alias] = new PropertyVariance(
                property.PropertyType.Variations.HasFlag(ContentVariation.Culture),
                property.PropertyType.Variations.HasFlag(ContentVariation.Segment));

            foreach (IPropertyValue value in property.Values)
            {
                string? culture = NullIfEmpty(value.Culture);
                string? segment = NullIfEmpty(value.Segment);
                object? edited = value.EditedValue;
                existing.Add((property.Alias, culture, segment, edited));
            }
        }

        IReadOnlyList<(string? Culture, string Name)> liveVariants = CaptureLiveVariants(content, variesByCulture);

        return MergePatchWithExisting(patch, existing, liveVariants, variesByCulture, propertyVariances);
    }

    /// <summary>
    /// Pure merge used by <see cref="MergeWithLiveContent"/> and unit tests.
    /// Patch entries win over existing values for the same alias/culture/segment key after variance
    /// normalization. The resulting <see cref="ContentEditingModelBase.Properties"/> list has unique
    /// alias/culture/segment combinations.
    /// </summary>
    internal static ContentUpdateModel MergePatchWithExisting(
        ContentUpdateModel patch,
        IEnumerable<(string Alias, string? Culture, string? Segment, object? Value)> existingValues,
        IReadOnlyList<(string? Culture, string Name)>? liveVariants = null,
        bool variesByCulture = false,
        IReadOnlyDictionary<string, PropertyVariance>? propertyVariances = null)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(existingValues);

        var merged = new Dictionary<(string Alias, string? Culture, string? Segment), PropertyValueModel>(
            PropertyKeyComparer.Instance);

        foreach ((string alias, string? culture, string? segment, object? value) in existingValues)
        {
            if (string.IsNullOrWhiteSpace(alias))
                continue;

            (string? cultureKey, string? segmentKey) = NormalizePropertyKeys(
                alias,
                culture,
                segment,
                variesByCulture,
                propertyVariances);
            merged[(alias, cultureKey, segmentKey)] = new PropertyValueModel
            {
                Alias = alias,
                Value = value,
                Culture = cultureKey,
                Segment = segmentKey,
            };
        }

        foreach (PropertyValueModel property in patch.Properties ?? [])
        {
            if (string.IsNullOrWhiteSpace(property.Alias))
                continue;

            (string? cultureKey, string? segmentKey) = NormalizePropertyKeys(
                property.Alias,
                property.Culture,
                property.Segment,
                variesByCulture,
                propertyVariances);
            merged[(property.Alias, cultureKey, segmentKey)] = new PropertyValueModel
            {
                Alias = property.Alias,
                Value = property.Value,
                Culture = cultureKey,
                Segment = segmentKey,
            };
        }

        patch.Properties = merged.Values.ToArray();

        if (variesByCulture && liveVariants is { Count: > 0 })
        {
            patch.Variants = MergeVariants(patch.Variants, liveVariants);
        }

        return patch;
    }

    /// <summary>
    /// Clears culture/segment codes that the property (or document) does not vary by so patch keys
    /// collide with live invariant values instead of creating duplicate authoritative entries.
    /// </summary>
    internal static (string? Culture, string? Segment) NormalizePropertyKeys(
        string alias,
        string? culture,
        string? segment,
        bool documentVariesByCulture,
        IReadOnlyDictionary<string, PropertyVariance>? propertyVariances)
    {
        string? cultureKey = NullIfEmpty(culture);
        string? segmentKey = NullIfEmpty(segment);

        PropertyVariance? variance = null;
        if (propertyVariances is not null
            && propertyVariances.TryGetValue(alias, out PropertyVariance resolved))
        {
            variance = resolved;
        }

        if (!documentVariesByCulture || variance is { VariesByCulture: false })
            cultureKey = null;

        if (variance is { VariesBySegment: false })
            segmentKey = null;

        return (cultureKey, segmentKey);
    }

    private static IReadOnlyList<VariantModel> MergeVariants(
        IEnumerable<VariantModel>? patchVariants,
        IReadOnlyList<(string? Culture, string Name)> liveVariants)
    {
        var byCulture = new Dictionary<string, VariantModel>(StringComparer.OrdinalIgnoreCase);
        foreach ((string? culture, string name) in liveVariants)
        {
            string key = culture ?? string.Empty;
            byCulture[key] = new VariantModel
            {
                Culture = culture,
                Segment = null,
                Name = name,
            };
        }

        foreach (VariantModel variant in patchVariants ?? [])
        {
            string key = variant.Culture ?? string.Empty;
            byCulture[key] = variant;
        }

        return byCulture.Values.ToArray();
    }

    private static IReadOnlyList<(string? Culture, string Name)> CaptureLiveVariants(
        IContent content,
        bool variesByCulture)
    {
        string documentName = content.Name ?? content.ContentType.Name ?? content.ContentType.Alias;
        if (string.IsNullOrWhiteSpace(documentName))
            documentName = content.ContentType.Alias;

        if (!variesByCulture)
        {
            return [(null, documentName)];
        }

        // Umbraco rejects a variant without a culture on a document that varies by culture.
        var list = new List<(string? Culture, string Name)>();
        foreach (string culture in content.AvailableCultures)
        {
            if (string.IsNullOrWhiteSpace(culture))
                continue;
            string name = content.GetCultureName(culture) ?? documentName;
            list.Add((culture, name));
        }

        return list;
    }

    /// <summary>
    /// Umbraco 17.6+/18 ContentEditingService requires an explicit "invariant variant"
    /// (<c>Culture=null</c>, <c>Segment=null</c>) for invariant documents, and only variants with a
    /// culture for culture-varying ones. Omitting <see cref="ContentEditingModelBase.Variants"/>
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

        var propertyVariances = new Dictionary<string, PropertyVariance>(StringComparer.OrdinalIgnoreCase);
        foreach (IProperty property in content.Properties)
        {
            propertyVariances[property.Alias] = new PropertyVariance(
                property.PropertyType.Variations.HasFlag(ContentVariation.Culture),
                property.PropertyType.Variations.HasFlag(ContentVariation.Segment));
        }

        return NormalizeForContentType(
            updateModel,
            variesByCulture,
            documentName,
            culture => culture is null ? documentName : content.GetCultureName(culture) ?? documentName,
            propertyVariances);
    }

    /// <summary>
    /// Pure culture/variant normalization used by <see cref="EnsureRequiredVariants"/>. Exposed for unit tests.
    /// Normalizes property culture/segment keys by document and property variance, then deduplicates.
    /// </summary>
    internal static ContentUpdateModel NormalizeForContentType(
        ContentUpdateModel updateModel,
        bool variesByCulture,
        string documentName,
        Func<string?, string> resolveVariantName,
        IReadOnlyDictionary<string, PropertyVariance>? propertyVariances = null)
    {
        ArgumentNullException.ThrowIfNull(updateModel);
        ArgumentNullException.ThrowIfNull(resolveVariantName);

        if (updateModel.Properties is not null)
        {
            var deduped = new Dictionary<(string Alias, string? Culture, string? Segment), PropertyValueModel>(
                PropertyKeyComparer.Instance);

            foreach (PropertyValueModel property in updateModel.Properties)
            {
                if (string.IsNullOrWhiteSpace(property.Alias))
                    continue;

                (string? cultureKey, string? segmentKey) = NormalizePropertyKeys(
                    property.Alias,
                    property.Culture,
                    property.Segment,
                    variesByCulture,
                    propertyVariances);

                deduped[(property.Alias, cultureKey, segmentKey)] = new PropertyValueModel
                {
                    Alias = property.Alias,
                    Value = property.Value,
                    Culture = cultureKey,
                    Segment = segmentKey,
                };
            }

            updateModel.Properties = deduped.Values.ToArray();
        }

        if (!variesByCulture)
        {
            // Invariant documents: force a single invariant variant.
            // Pre-set Variants with a culture code also cause ContentTypeCultureVarianceMismatch.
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

        // Shared properties have no culture of their own and must not add a variant without one.
        IReadOnlyList<string> cultures = (updateModel.Properties ?? [])
            .Select(p => NullIfEmpty(p.Culture))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var variants = new List<VariantModel>(cultures.Count);
        foreach (string culture in cultures)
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

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private sealed class PropertyKeyComparer : IEqualityComparer<(string Alias, string? Culture, string? Segment)>
    {
        public static PropertyKeyComparer Instance { get; } = new();

        public bool Equals(
            (string Alias, string? Culture, string? Segment) x,
            (string Alias, string? Culture, string? Segment) y) =>
            string.Equals(x.Alias, y.Alias, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Culture, y.Culture, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Segment, y.Segment, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Alias, string? Culture, string? Segment) obj)
        {
            var hash = new HashCode();
            hash.Add(obj.Alias, StringComparer.OrdinalIgnoreCase);
            hash.Add(obj.Culture, StringComparer.OrdinalIgnoreCase);
            hash.Add(obj.Segment, StringComparer.OrdinalIgnoreCase);
            return hash.ToHashCode();
        }
    }
}
