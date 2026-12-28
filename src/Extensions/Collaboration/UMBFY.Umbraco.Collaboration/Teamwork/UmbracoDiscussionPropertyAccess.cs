using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Resolve saved top-level properties and native Block Grid/List entries without guessing anchors.</summary>
public sealed class UmbracoDiscussionPropertyAccess(IContentService content, IMediaService media,
    IUserService users, ILanguageService languages, IContentTypeService contentTypes, IMediaTypeService mediaTypes) : IDiscussionPropertyAccess
{
    public async Task<PropertyDiscussionTarget?> ResolveAsync(Guid actor, DiscussionResource resource, string alias,
        string? culture, CancellationToken cancellationToken)
    {
        var schema = Schema(resource);
        IPropertyType? property = schema.Type?.CompositionPropertyTypes
            .FirstOrDefault(p => string.Equals(p.Alias, alias, StringComparison.Ordinal));
        if (property is null || property.Key == Guid.Empty || !ValidVariant(property, schema.Cultures, culture)
            || !await CanReadAsync(actor, culture, cancellationToken).ConfigureAwait(false))
            return null;

        return await TargetAsync(actor, schema.Type!, schema.Cultures, property, culture, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DiscussionBlock>?> ListBlocksAsync(Guid actor, DiscussionResource resource,
        string alias, string? culture, CancellationToken cancellationToken, Guid? expectedPropertyKey = null)
    {
        var schema = Schema(resource);
        IPropertyType? property = schema.Type?.CompositionPropertyTypes
            .FirstOrDefault(p => string.Equals(p.Alias, alias, StringComparison.Ordinal));
        if (property is null || (expectedPropertyKey.HasValue && property.Key != expectedPropertyKey.Value) ||
            !SavedDiscussionBlocks.Supports(property.PropertyEditorAlias) ||
            !ValidVariant(property, schema.Cultures, culture) ||
            !await CanReadAsync(actor, culture, cancellationToken).ConfigureAwait(false)) return null;
        string? actualCulture = culture is null ? null : schema.Cultures.First(c => string.Equals(c, culture, StringComparison.OrdinalIgnoreCase));
        return ReadBlocks(schema.Entity!, property, actualCulture, cancellationToken);
    }

    private IReadOnlyList<DiscussionBlock> ReadBlocks(IContentBase entity, IPropertyType property, string? culture,
        CancellationToken cancellationToken)
    {
        string? value = entity.GetValue(property.Alias, culture, null, false) as string;
        List<DiscussionBlock> result = [];
        Dictionary<Guid, IContentType?> elementTypes = [];
        foreach (SavedDiscussionBlocks.Entry block in SavedDiscussionBlocks.Read(value, property.PropertyEditorAlias, culture))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!elementTypes.TryGetValue(block.TypeKey, out IContentType? type))
                elementTypes[block.TypeKey] = type = contentTypes.Get(block.TypeKey);
            if (type is null || !type.IsElement || type.Variations.HasFlag(ContentVariation.Segment)) continue;
            // Invariant root properties never expose a culture-specific element; variant roots can include shared elements.
            bool varies = type.Variations.HasFlag(ContentVariation.Culture);
            if (varies ? culture is null || !block.CultureExposure : !block.InvariantExposure) continue;
            string label = $"Block {block.Position} · {type.Name}";
            result.Add(new(block.Key, block.TypeKey, label[..Math.Min(256, label.Length)]));
        }
        return result;
    }

    public async Task<bool> CanReadAsync(Guid actor, string? culture, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (culture is null)
            return true; // Only called following native resource authorization.

        IUser? user = await users.GetAsync(actor).ConfigureAwait(false);
        if (user is null || !user.IsApproved || user.IsLockedOut)
            return false;
        ILanguage? language = (await languages.GetAllAsync().ConfigureAwait(false))
            .FirstOrDefault(l => string.Equals(l.IsoCode, culture, StringComparison.OrdinalIgnoreCase));
        return language is not null && (user.Groups?.Any(g =>
            g.HasAccessToAllLanguages || (g.AllowedLanguages?.Contains(language.Id) ?? false)) ?? false);
    }

    public async Task<DiscussionResourceLanguages?> ResourceLanguagesAsync(Guid actor, DiscussionResource resource,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var schema = Schema(resource);
        if (schema.Type is null) return null;
        bool varies = resource.Kind == "content" && schema.Type.Variations.HasFlag(ContentVariation.Culture);
        if (!varies) return new(false, []);
        List<string> allowed = [];
        foreach (string culture in schema.Cultures.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await CanReadAsync(actor, culture, cancellationToken).ConfigureAwait(false))
                allowed.Add(culture);
        }
        return new(true, allowed);
    }

    public async Task<PropertyDiscussionTarget> DescribeAsync(Guid actor, DiscussionResource resource,
        PropertyDiscussion anchor, CancellationToken cancellationToken)
    {
        var schema = Schema(resource);
        IPropertyType? property = schema.Type?.CompositionPropertyTypes.FirstOrDefault(p => p.Key == anchor.PropertyKey);
        // A deleted property, changed variation policy or missing culture is an orphan, not a different field
        // that happens to have the same alias.
        if (property is null || !ValidVariant(property, schema.Cultures, anchor.Culture))
            return Orphan(anchor);
        PropertyDiscussionTarget target = await TargetAsync(actor, schema.Type!, schema.Cultures, property, anchor.Culture, cancellationToken).ConfigureAwait(false);
        if (anchor.BlockKey is not Guid blockKey) return target;
        DiscussionBlock? block = SavedDiscussionBlocks.Supports(property.PropertyEditorAlias)
            ? ReadBlocks(schema.Entity!, property, target.Culture, cancellationToken).FirstOrDefault(candidate =>
                candidate.Key == blockKey && candidate.TypeKey == anchor.BlockTypeKey)
            : null;
        return block is null ? Orphan(anchor) : target with
        {
            BlockKey = block.Key, BlockTypeKey = block.TypeKey, BlockName = block.Name,
        };
    }

    private static PropertyDiscussionTarget Orphan(PropertyDiscussion anchor) =>
        new(anchor.PropertyKey, anchor.PropertyName, anchor.Culture, null, null, null, true,
            anchor.BlockKey, anchor.BlockTypeKey, anchor.BlockName);

    public async Task<DiscussionActor?> FindAssigneeAsync(Guid actor, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IUser? user = await users.GetAsync(actor).ConfigureAwait(false);
        return user is { IsApproved: true, IsLockedOut: false }
            ? new(user.Key, CollaborationDisplayName.Sanitize(user.Name)) : null;
    }

    private (IContentTypeComposition? Type, string[] Cultures, IContentBase? Entity) Schema(DiscussionResource resource)
    {
        if (resource.Kind == "content" && UmbracoResourceEntityLookup.GetContentByKey(content, resource.Key) is { Trashed: false } document)
            return (contentTypes.Get(document.ContentType.Id), ((IContentBase)document).AvailableCultures?.ToArray() ?? [], document);
        if (resource.Kind == "media" && UmbracoResourceEntityLookup.GetMediaByKey(media, resource.Key) is { Trashed: false } item)
            return (mediaTypes.Get(item.ContentType.Id), [], item);
        return (null, [], null);
    }

    internal static bool ValidVariant(IPropertyType property, IReadOnlyList<string> cultures, string? culture) =>
        !property.Variations.HasFlag(ContentVariation.Segment) &&
        (property.Variations.HasFlag(ContentVariation.Culture)
            ? culture is not null && cultures.Contains(culture, StringComparer.OrdinalIgnoreCase)
            : culture is null);

    private async Task<PropertyDiscussionTarget> TargetAsync(Guid actor, IContentTypeComposition type,
        string[] cultures, IPropertyType property, string? culture, CancellationToken cancellationToken)
    {
        string? actualCulture = culture is null ? null : cultures.First(c => string.Equals(c, culture, StringComparison.OrdinalIgnoreCase));
        string? navigationCulture = actualCulture;
        if (navigationCulture is null && type.Variations.HasFlag(ContentVariation.Culture))
        {
            foreach (string available in cultures)
            {
                if (await CanReadAsync(actor, available, cancellationToken).ConfigureAwait(false))
                {
                    navigationCulture = available;
                    break;
                }
            }
        }

        PropertyGroup[] groups = type.CompositionPropertyGroups.ToArray();
        PropertyGroup? group = property.PropertyGroupId?.Value is int id ? groups.FirstOrDefault(g => g.Id == id) : null;
        PropertyGroup? tab = group?.Type == PropertyGroupType.Tab ? group : groups.FirstOrDefault(g =>
            g.Type == PropertyGroupType.Tab && group?.Alias?.StartsWith(g.Alias + "/", StringComparison.OrdinalIgnoreCase) == true);
        string label = string.IsNullOrWhiteSpace(property.Name) ? property.Alias : property.Name;
        return new(property.Key, label[..Math.Min(256, label.Length)], actualCulture, property.Alias, navigationCulture, tab?.Name, CanSelectBlocks: SavedDiscussionBlocks.Supports(property.PropertyEditorAlias));
    }
}
