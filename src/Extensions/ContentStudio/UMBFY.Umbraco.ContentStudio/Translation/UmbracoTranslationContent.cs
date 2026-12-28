using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

namespace UMBFY.Umbraco.ContentStudio.Translation;

public sealed record TranslationPage
{
    public required Guid Key { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required ComponentIntelligenceEntry Type { get; init; }
    public required bool VariesByCulture { get; init; }

    /// <summary>The page's name in the source language, or null when it does not exist in that language.</summary>
    public required string? SourceName { get; init; }
    public required string? TargetName { get; init; }
    public required IReadOnlyList<StoredProperty> Properties { get; init; }
}

/// <summary>Reads a page in two languages and saves the draft of one. Never publishes.</summary>
public interface ITranslationContent
{
    TranslationPage? Read(Guid contentKey, string source, string target, ComponentIntelligenceCatalogue catalogue);

    /// <summary>Saves the values as a draft. Without a name the page keeps its own. False when Umbraco or a notification handler refused.</summary>
    bool SaveDraft(Guid contentKey, string target, string? name, IReadOnlyList<StoredWrite> writes, IUser user);
}

/// <summary>
/// Works on stored values through <see cref="IContentService"/>. Only the changed properties are touched, so nothing else
/// on the page has to survive a conversion to the editor format and back.
/// </summary>
public sealed class UmbracoTranslationContent : ITranslationContent
{
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;

    public UmbracoTranslationContent(IContentService content, IIdKeyMap idKeys)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
    }

    public TranslationPage? Read(Guid contentKey, string source, string target, ComponentIntelligenceCatalogue catalogue)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        if (Find(contentKey) is not { Trashed: false } content
            || catalogue.DocumentTypes.FirstOrDefault(d => d.Key == content.ContentType.Key) is not { } type)
        {
            return null;
        }

        string[] path = content.Path.Split(',');
        Attempt<Guid> root = path.Length > 1 && int.TryParse(path[1], out int rootId)
            ? _idKeys.GetKeyForId(rootId, UmbracoObjectTypes.Document)
            : Attempt<Guid>.Fail();
        return new TranslationPage
        {
            Key = content.Key,
            SiteRootKey = root.Success ? root.Result : Guid.Empty,
            Type = type,
            VariesByCulture = content.ContentType.Variations.HasFlag(ContentVariation.Culture),
            SourceName = content.GetCultureName(source),
            TargetName = content.GetCultureName(target),
            Properties =
            [
                .. type.Properties.Where(p => content.Properties.Contains(p.Alias)).Select(p =>
                {
                    IProperty property = content.Properties[p.Alias]!;
                    bool varies = content.ContentType.Variations.HasFlag(ContentVariation.Culture)
                        && property.PropertyType.Variations.HasFlag(ContentVariation.Culture);
                    object? value = varies ? property.GetValue(source) : property.GetValue();
                    return new StoredProperty(p, varies, value, varies ? property.GetValue(target) : value);
                }),
            ],
        };
    }

    public bool SaveDraft(Guid contentKey, string target, string? name, IReadOnlyList<StoredWrite> writes, IUser user)
    {
        ArgumentNullException.ThrowIfNull(writes);
        ArgumentNullException.ThrowIfNull(user);
        if (Find(contentKey) is not { } content)
            return false;

        if (name is not null)
            content.SetCultureName(name, target);
        foreach (StoredWrite write in writes)
            content.SetValue(write.Alias, write.Value, write.Shared ? null : target);
        return _content.Save(content, user.Id).Success;
    }

    private IContent? Find(Guid key)
    {
        // Looking up by key moved to another interface in Umbraco 18, so go through the id on both versions.
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }
}
