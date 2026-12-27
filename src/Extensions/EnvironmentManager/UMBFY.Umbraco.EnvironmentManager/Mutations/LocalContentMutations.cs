using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;
using UMBFY.Umbraco.EnvironmentManager.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Mutations;

/// <summary>
/// Applies a <see cref="ContentPayload"/> to this site through Umbraco's own services, so that notifications,
/// versions and the audit trail work as for an edit. One item is applied completely or not at all.
/// </summary>
public sealed class LocalContentMutations(
    IContentService contents,
    IMediaService medias,
    IContentTypeService contentTypes,
    IMediaTypeService mediaTypes,
    ITemplateService templates,
    ContentFileStore files,
    ICoreScopeProvider scopes)
{
    // The services below still take the id; Constants.Security.SuperUserId is marked obsolete.
    private const int UserId = -1;

    /// <summary>Creates or updates. An item in the recycle bin is taken out of it.</summary>
    public async Task ApplyAsync(SnapshotItemKind kind, string canonicalData)
    {
        ContentPayload payload = ContentPayload.Parse(canonicalData);
        foreach (ContentPayloadFile file in payload.Files)
        {
            if (!files.Ensure(file))
            {
                throw new InvalidOperationException($"This site does not have the file {file.Path} as it should be. Nothing was changed.");
            }
        }

        using ICoreScope scope = scopes.CreateCoreScope();
        if (kind == SnapshotItemKind.Media)
        {
            ApplyMedia(payload);
        }
        else
        {
            await ApplyDocumentAsync(payload).ConfigureAwait(false);
        }

        scope.Complete();
    }

    /// <summary>Moves to the recycle bin, where an editor can take it back.</summary>
    public void Delete(SnapshotItemKind kind, Guid key)
    {
        using ICoreScope scope = scopes.CreateCoreScope();
        if (kind == SnapshotItemKind.Media)
        {
            if (medias.ByKey(key) is { Trashed: false } media)
            {
                EnsureDone(medias.MoveToRecycleBin(media, UserId), "moved to the recycle bin");
            }
        }
        else if (contents.ByKey(key) is { Trashed: false } document)
        {
            EnsureDone(contents.MoveToRecycleBin(document, UserId), "moved to the recycle bin");
        }

        scope.Complete();
    }

    private async Task ApplyDocumentAsync(ContentPayload payload)
    {
        IContentType type = contentTypes.Get(payload.TypeKey) ?? contentTypes.Get(payload.TypeAlias)
            ?? throw new InvalidOperationException($"This site has no document type '{payload.TypeAlias}'. Deploy it as well.");
        int parentId = ParentId(payload, key => contents.ByKey(key));
        string firstName = payload.Name ?? payload.Cultures.Select(c => c.Name).FirstOrDefault(n => n.Length > 0) ?? type.Alias;

        IContent? document = contents.ByKey(payload.Key);
        bool isNew = document is null;
        if (document is null)
        {
            document = contents.Create(firstName, parentId, type.Alias, UserId);
            document.Key = payload.Key;
        }
        else
        {
            EnsureSameType(document.ContentType.Key, type.Key, type.Alias);
            if (document.ParentId != parentId || document.Trashed)
            {
                EnsureDone(contents.Move(document, parentId, UserId), "moved");
                document = contents.ByKey(payload.Key)!;
            }
        }

        if (type.VariesByCulture())
        {
            foreach (ContentPayloadCulture culture in payload.Cultures)
            {
                document.SetCultureName(culture.Name, culture.Culture);
            }

            foreach (string gone in document.AvailableCultures.Except(payload.Cultures.Select(c => c.Culture), StringComparer.OrdinalIgnoreCase).ToArray())
            {
                document.SetCultureName(null, gone);
            }
        }
        else
        {
            document.Name = firstName;
        }

        ((Content)document).TemplateId = await TemplateIdAsync(payload).ConfigureAwait(false);
        SetValues(document, payload, type.Alias);
        document.SortOrder = payload.SortOrder;
        EnsureDone(contents.Save(document, UserId), "saved");
        if (isNew && document.SortOrder != payload.SortOrder)
        {
            // Umbraco puts a new item last, whatever its sort order says.
            document.SortOrder = payload.SortOrder;
            EnsureDone(contents.Save(document, UserId), "saved");
        }

        Publish((Content)document, payload, type.VariesByCulture());
    }

    private void Publish(Content document, ContentPayload payload, bool varies)
    {
        if (!payload.Published)
        {
            if (document.Published)
            {
                EnsurePublished(contents.UnpublishCulture(document, "*", UserId));
            }

            return;
        }

        string[] cultures = varies
            ? payload.Cultures.Where(c => c.Published).Select(c => c.Culture).ToArray()
            : ["*"];
        EnsurePublished(contents.Publish(document, cultures, UserId));
        foreach (string culture in document.PublishedCultures.Except(cultures, StringComparer.OrdinalIgnoreCase).Where(_ => varies).ToArray())
        {
            EnsurePublished(contents.UnpublishCulture(document, culture, UserId));
        }
    }

    private void ApplyMedia(ContentPayload payload)
    {
        IMediaType type = mediaTypes.Get(payload.TypeKey) ?? mediaTypes.Get(payload.TypeAlias)
            ?? throw new InvalidOperationException($"This site has no media type '{payload.TypeAlias}'. Create it here first.");
        int parentId = ParentId(payload, key => medias.ByKey(key));
        string name = payload.Name ?? type.Alias;

        IMedia? media = medias.ByKey(payload.Key);
        bool isNew = media is null;
        if (media is null)
        {
            media = medias.CreateMedia(name, parentId, type.Alias, UserId);
            media.Key = payload.Key;
        }
        else
        {
            EnsureSameType(media.ContentType.Key, type.Key, type.Alias);
            if (media.ParentId != parentId || media.Trashed)
            {
                EnsureDone(medias.Move(media, parentId, UserId), "moved");
                media = medias.ByKey(payload.Key)!;
            }
        }

        media.Name = name;
        SetValues(media, payload, type.Alias);
        media.SortOrder = payload.SortOrder;
        EnsureDone(medias.Save(media, UserId), "saved");
        if (isNew && media.SortOrder != payload.SortOrder)
        {
            media.SortOrder = payload.SortOrder;
            EnsureDone(medias.Save(media, UserId), "saved");
        }
    }

    private static void SetValues(IContentBase entity, ContentPayload payload, string typeAlias)
    {
        string? missing = payload.Values.Select(v => v.Alias).FirstOrDefault(alias => !entity.Properties.Contains(alias));
        if (missing is not null)
        {
            throw new InvalidOperationException($"'{typeAlias}' has no property '{missing}' on this site. Deploy the type as well.");
        }

        HashSet<(string, string?, string?)> sent = payload.Values.Select(v => (v.Alias, v.Culture, v.Segment)).ToHashSet();
        foreach (IProperty property in entity.Properties)
        {
            foreach (IPropertyValue old in property.Values.ToArray())
            {
                string? culture = string.IsNullOrEmpty(old.Culture) ? null : old.Culture.ToLowerInvariant();
                string? segment = string.IsNullOrEmpty(old.Segment) ? null : old.Segment;
                if (!sent.Contains((property.Alias, culture, segment)))
                {
                    property.SetValue(null, culture, segment);
                }
            }
        }

        foreach (ContentPayloadValue value in payload.Values)
        {
            IProperty property = entity.Properties[value.Alias]!;
            property.SetValue(
                ContentValue.FromText(value.Value, property.PropertyType.ValueStorageType),
                value.Culture,
                value.Segment);
        }
    }

    private async Task<int?> TemplateIdAsync(ContentPayload payload)
    {
        if (payload.TemplateKey is not Guid key)
        {
            return null;
        }

        ITemplate? template = await templates.GetAsync(key).ConfigureAwait(false);
        if (template is null && payload.TemplateAlias is not null)
        {
            template = await templates.GetAsync(payload.TemplateAlias).ConfigureAwait(false);
        }

        return template?.Id
            ?? throw new InvalidOperationException($"This site has no template '{payload.TemplateAlias}'. Deploy it as well.");
    }

    private static int ParentId(ContentPayload payload, Func<Guid, IContentBase?> get)
    {
        if (payload.ParentKey is not Guid key)
        {
            return Constants.System.Root;
        }

        return get(key) is { Trashed: false } parent
            ? parent.Id
            : throw new InvalidOperationException("The item it belongs under is not on this site. Deploy that first.");
    }

    private static void EnsureSameType(Guid existing, Guid sent, string alias)
    {
        if (existing != sent)
        {
            throw new InvalidOperationException($"The item on this site has another type than '{alias}'. Umbraco cannot change that.");
        }
    }

    private static void EnsureDone(Attempt<OperationResult?> attempt, string what)
    {
        if (!attempt.Success)
        {
            throw attempt.Exception ?? new InvalidOperationException(Refusal(attempt.Result?.EventMessages, what));
        }
    }

    private static void EnsureDone(OperationResult result, string what)
    {
        if (!result.Success)
        {
            throw new InvalidOperationException(Refusal(result.EventMessages, what));
        }
    }

    private static void EnsurePublished(PublishResult result)
    {
        if (!result.Success)
        {
            string invalid = string.Join(", ", result.InvalidProperties?.Select(p => p.Alias) ?? []);
            throw new InvalidOperationException(invalid.Length > 0
                ? $"It cannot be published on this site. Check: {invalid}."
                : Refusal(result.EventMessages, $"published or unpublished ({result.Result})"));
        }
    }

    private static string Refusal(EventMessages? messages, string what)
    {
        string reason = string.Join(" ", messages?.GetAll().Select(m => m.Message) ?? []);
        return $"It could not be {what} on this site.{(reason.Length > 0 ? " " + reason : string.Empty)}";
    }
}
