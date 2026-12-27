using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Snapshots;

/// <summary>Reads the documents and media of a <see cref="ContentScope"/> from this site. Changes nothing.</summary>
public sealed class ContentSnapshotReader(
    IContentService contents,
    IMediaService medias,
    ITemplateService templates,
    IIdKeyMap ids,
    MediaFileManager files)
{
    private const int PageSize = 500;

    private static readonly IReadOnlySet<string> KeepOrder = new HashSet<string>(StringComparer.Ordinal);

    public async Task<IReadOnlyList<SnapshotItem>> ReadAsync(ContentScope scope, CancellationToken cancellationToken = default)
    {
        Dictionary<Guid, IContent> documents = Collect(
            scope.Documents,
            scope.AlsoDocuments,
            scope.Descendants,
            contents.ByKey,
            contents.GetRootContent,
            (id, page) => contents.GetPagedDescendants(id, page, PageSize, out _),
            cancellationToken);
        var items = new List<SnapshotItem>();
        var linked = new HashSet<Guid>();
        foreach (IContent document in documents.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ContentPayload payload = await ToPayloadAsync(document).ConfigureAwait(false);
            items.Add(ToItem(document, payload, isContext: false));
            if (scope.LinkedMedia)
            {
                linked.UnionWith(payload.Values.SelectMany(v => ContentReferences.Media(v.Value)));
            }
        }

        foreach (IContent ancestor in Ancestors(documents, contents.GetAncestors))
        {
            items.Add(ToItem(ancestor, await ToPayloadAsync(ancestor).ConfigureAwait(false), isContext: true));
        }

        Dictionary<Guid, IMedia> media = Collect(
            scope.Media,
            scope.AlsoMedia.Concat(linked),
            scope.Descendants,
            medias.ByKey,
            medias.GetRootMedia,
            (id, page) => medias.GetPagedDescendants(id, page, PageSize, out _),
            cancellationToken);
        items.AddRange(media.Values.Select(m => ToItem(m, ToPayload(m), isContext: false)));
        items.AddRange(Ancestors(media, medias.GetAncestors).Select(m => ToItem(m, ToPayload(m), isContext: true)));

        EnsureNotTooMany(items.Count);
        return items;
    }

    public async Task<SnapshotItem?> ReadDocumentAsync(Guid key) =>
        contents.ByKey(key) is { Trashed: false } document
            ? ToItem(document, await ToPayloadAsync(document).ConfigureAwait(false), isContext: false)
            : null;

    public SnapshotItem? ReadMedia(Guid key) =>
        medias.ByKey(key) is { Trashed: false } media ? ToItem(media, ToPayload(media), isContext: false) : null;

    /// <summary>Opens a file, if the item uses it. Null for any other path, so that nothing else can be read.</summary>
    public async Task<Stream?> OpenFileAsync(SnapshotItemKind kind, Guid key, string path)
    {
        SnapshotItem? item = kind == SnapshotItemKind.Media ? ReadMedia(key) : await ReadDocumentAsync(key).ConfigureAwait(false);
        return item is not null
            && ContentPayload.Parse(item.CanonicalData).Files.Any(f => string.Equals(f.Path, path, StringComparison.Ordinal))
                ? files.FileSystem.OpenFile(path)
                : null;
    }

    private static Dictionary<Guid, T> Collect<T>(
        IEnumerable<Guid> picked,
        IEnumerable<Guid> also,
        bool descendants,
        Func<Guid, T?> get,
        Func<IEnumerable<T>> getRoots,
        Func<int, long, IEnumerable<T>> getDescendants,
        CancellationToken cancellationToken)
        where T : class, IContentBase
    {
        var found = new Dictionary<Guid, T>();
        foreach (T root in picked.SelectMany(key => key == ContentScope.Root ? getRoots() : One(get(key))))
        {
            if (root.Trashed)
            {
                continue;
            }

            found[root.Key] = root;
            for (long page = 0; descendants; page++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                T[] batch = getDescendants(root.Id, page).ToArray();
                foreach (T item in batch)
                {
                    found[item.Key] = item;
                }

                EnsureNotTooMany(found.Count);
                if (batch.Length < PageSize)
                {
                    break;
                }
            }
        }

        foreach (Guid key in also.Where(k => k != ContentScope.Root && !found.ContainsKey(k)).ToArray())
        {
            if (get(key) is { Trashed: false } item)
            {
                found[key] = item;
            }
        }

        return found;
    }

    private static IEnumerable<T> One<T>(T? item) where T : class => item is null ? [] : [item];

    private static T[] Ancestors<T>(IReadOnlyDictionary<Guid, T> items, Func<T, IEnumerable<T>> getAncestors)
        where T : IContentBase
    {
        HashSet<int> known = items.Values.Select(i => i.Id).ToHashSet();

        // Siblings have the same ancestors, so asking once per parent is enough.
        return items.Values
            .Where(i => i.ParentId > 0 && !known.Contains(i.ParentId))
            .DistinctBy(i => i.ParentId)
            .SelectMany(getAncestors)
            .Where(a => a.Id > 0 && !items.ContainsKey(a.Key))
            .DistinctBy(a => a.Key)
            .ToArray();
    }

    private static void EnsureNotTooMany(int count)
    {
        if (count > ContentScope.MaxItems)
        {
            throw new InvalidOperationException(
                $"This is more than {ContentScope.MaxItems} items. Deploy a smaller part of the tree.");
        }
    }

    private async Task<ContentPayload> ToPayloadAsync(IContent content)
    {
        var document = (Content)content;
        ITemplate? template = document.TemplateId is int id ? await templates.GetAsync(id).ConfigureAwait(false) : null;
        bool varies = document.ContentType.VariesByCulture();
        ContentPayloadValue[] values = Values(
            document,
            culture => culture is null ? document.Published : document.IsCulturePublished(culture));
        return new ContentPayload
        {
            Key = document.Key,
            TypeKey = document.ContentType.Key,
            TypeAlias = document.ContentType.Alias,
            ParentKey = ParentOf(document, UmbracoObjectTypes.Document),
            SortOrder = document.SortOrder,
            TemplateKey = template?.Key,
            TemplateAlias = template?.Alias,
            Name = varies ? null : (document.Published ? document.PublishName : null) ?? document.Name,
            Cultures = !varies
                ? []
                : document.AvailableCultures
                    .Select(c => c.ToLowerInvariant())
                    .Order(StringComparer.Ordinal)
                    .Select(c => new ContentPayloadCulture(
                        c,
                        (document.IsCulturePublished(c) ? document.GetPublishName(c) : null) ?? document.GetCultureName(c) ?? string.Empty,
                        document.IsCulturePublished(c)))
                    .ToArray(),
            Published = document.Published,
            Values = values,
            Files = FilesOf(document, values),
        };
    }

    private ContentPayload ToPayload(IMedia media)
    {
        ContentPayloadValue[] values = Values(media, _ => false);
        return new ContentPayload
        {
            Key = media.Key,
            TypeKey = media.ContentType.Key,
            TypeAlias = media.ContentType.Alias,
            ParentKey = ParentOf(media, UmbracoObjectTypes.Media),
            SortOrder = media.SortOrder,
            Name = media.Name,
            Values = values,
            Files = FilesOf(media, values),
        };
    }

    private static SnapshotItem ToItem(IContentBase entity, ContentPayload payload, bool isContext)
    {
        SnapshotItemKind kind = entity is IMedia ? SnapshotItemKind.Media : SnapshotItemKind.Content;
        var attributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ContentAttributes.Updated] = entity.UpdateDate.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
        };
        if (isContext)
        {
            attributes[ContentAttributes.Context] = "true";
        }

        if (entity is Content { Published: true, Edited: true })
        {
            attributes[ContentAttributes.PendingEdits] = "true";
        }

        string name = payload.Name ?? entity.Name ?? payload.Cultures.FirstOrDefault(c => c.Name.Length > 0)?.Name ?? string.Empty;
        return SnapshotItemFactory.Create(
            kind,
            entity.Key,
            name.Length == 0 ? payload.Key.ToString("D") : name,
            payload.ToCanonical(),
            parentIdentity: payload.ParentKey is Guid parent ? SnapshotItemFactory.BuildKeyIdentity(kind, parent) : null,
            attributes: attributes,
            sortArrayKeys: KeepOrder);
    }

    private static ContentPayloadValue[] Values(IContentBase entity, Func<string?, bool> usePublished) =>
        entity.Properties
            .SelectMany(property => property.Values.Select(value => (property.Alias, Value: value)))
            .Select(p => (
                p.Alias,
                Culture: Blank(p.Value.Culture)?.ToLowerInvariant(),
                Segment: Blank(p.Value.Segment),
                p.Value))
            .Select(p => (p.Alias, p.Culture, p.Segment, Raw: usePublished(p.Culture) ? p.Value.PublishedValue : p.Value.EditedValue))
            .Where(p => p.Raw is not null)
            .Select(p => new ContentPayloadValue(p.Alias, p.Culture, p.Segment, ContentValue.ToText(p.Raw!)))
            .OrderBy(v => v.Alias, StringComparer.Ordinal)
            .ThenBy(v => v.Culture, StringComparer.Ordinal)
            .ThenBy(v => v.Segment, StringComparer.Ordinal)
            .ToArray();

    private ContentPayloadFile[] FilesOf(IContentBase entity, IEnumerable<ContentPayloadValue> values)
    {
        HashSet<string> withFile = entity.Properties
            .Where(p => p.PropertyType.PropertyEditorAlias
                is Constants.PropertyEditors.Aliases.UploadField or Constants.PropertyEditors.Aliases.ImageCropper)
            .Select(p => p.Alias)
            .ToHashSet(StringComparer.Ordinal);
        return values
            .Where(v => withFile.Contains(v.Alias))
            .Select(v => PathIn(v.Value))
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => files.FileSystem.GetRelativePath(path!))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Where(files.FileSystem.FileExists)
            .Select(Describe)
            .ToArray();
    }

    private ContentPayloadFile Describe(string path)
    {
        using Stream stream = files.FileSystem.OpenFile(path);
        return new ContentPayloadFile(path, Convert.ToHexStringLower(SHA256.HashData(stream)), files.FileSystem.GetSize(path));
    }

    /// <summary>An upload field stores the path, an image cropper stores JSON with the path as <c>src</c>.</summary>
    private static string? PathIn(string value)
    {
        if (!value.TrimStart().StartsWith('{'))
        {
            return value;
        }

        try
        {
            using JsonDocument json = JsonDocument.Parse(value);
            return json.RootElement.TryGetProperty("src", out JsonElement src) && src.ValueKind == JsonValueKind.String
                ? src.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Guid? ParentOf(IContentBase entity, UmbracoObjectTypes type)
    {
        Attempt<Guid> parent = entity.ParentId > 0 ? ids.GetKeyForId(entity.ParentId, type) : Attempt<Guid>.Fail();
        return parent.Success ? parent.Result : null;
    }

    private static string? Blank(string? value) => string.IsNullOrEmpty(value) ? null : value;
}

/// <summary>Stored property values as text that reads the same on every site.</summary>
public static class ContentValue
{
    // SQL Server may round fractions of a second, which would look like a change.
    private const string DateFormat = "yyyy-MM-ddTHH:mm:ss";

    public static string ToText(object value) => value switch
    {
        string text => text,
        DateTime date => date.ToString(DateFormat, CultureInfo.InvariantCulture),
        decimal number => number.ToString("0.#############################", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    public static object FromText(string text, ValueStorageType storage) => storage switch
    {
        ValueStorageType.Integer => int.Parse(text, CultureInfo.InvariantCulture),
        ValueStorageType.Decimal => decimal.Parse(text, CultureInfo.InvariantCulture),
        ValueStorageType.Date => DateTime.ParseExact(text, DateFormat, CultureInfo.InvariantCulture),
        _ => text,
    };
}
