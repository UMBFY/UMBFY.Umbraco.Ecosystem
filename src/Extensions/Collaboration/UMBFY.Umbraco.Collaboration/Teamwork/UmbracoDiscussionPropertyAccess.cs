using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Resolve only saved, top-level content/media properties. Block and segment anchors are not guessed.</summary>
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
            return new(anchor.PropertyKey, anchor.PropertyName, anchor.Culture, null, null, null, true);
        return await TargetAsync(actor, schema.Type!, schema.Cultures, property, anchor.Culture, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DiscussionActor?> FindAssigneeAsync(Guid actor, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IUser? user = await users.GetAsync(actor).ConfigureAwait(false);
        return user is { IsApproved: true, IsLockedOut: false }
            ? new(user.Key, CollaborationDisplayName.Sanitize(user.Name)) : null;
    }

    private (IContentTypeComposition? Type, string[] Cultures) Schema(DiscussionResource resource)
    {
        if (resource.Kind == "content" && UmbracoResourceEntityLookup.GetContentByKey(content, resource.Key) is { Trashed: false } document)
            return (contentTypes.Get(document.ContentType.Id), ((IContentBase)document).AvailableCultures?.ToArray() ?? []);
        if (resource.Kind == "media" && UmbracoResourceEntityLookup.GetMediaByKey(media, resource.Key) is { Trashed: false } item)
            return (mediaTypes.Get(item.ContentType.Id), []);
        return (null, []);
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
        return new(property.Key, label[..Math.Min(256, label.Length)], actualCulture, property.Alias, navigationCulture, tab?.Name);
    }
}
