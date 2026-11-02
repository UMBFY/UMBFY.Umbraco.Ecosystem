using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Snapshots;

public sealed class DocumentTypeSnapshotCollector : ISnapshotCollector
{
    private readonly IContentTypeService _contentTypes;

    public DocumentTypeSnapshotCollector(IContentTypeService contentTypes) =>
        _contentTypes = contentTypes;

    public string Name => "DocumentTypes";

    public bool IsRequired => true;

    public Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<IContentType> all = _contentTypes.GetAll();
        var items = new List<SnapshotItem>();

        foreach (IContentType type in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (type.IsElement)
            {
                continue;
            }

            items.Add(MapContentType(type, SnapshotItemKind.DocumentType));
            items.AddRange(MapCompositions(type));
        }

        return Task.FromResult<IReadOnlyList<SnapshotItem>>(items);
    }

    internal static SnapshotItem MapContentType(IContentType type, SnapshotItemKind kind)
    {
        var groups = type.PropertyGroups.Select(g => new
        {
            key = g.Key,
            alias = g.Alias,
            name = g.Name,
            sortOrder = g.SortOrder,
            type = g.Type.ToString(),
            properties = (g.PropertyTypes ?? Enumerable.Empty<IPropertyType>()).Select(MapProperty).ToArray(),
        }).ToArray();

        var payload = new
        {
            key = type.Key,
            alias = type.Alias,
            name = type.Name,
            description = type.Description,
            icon = type.Icon,
            thumbnail = type.Thumbnail,
            isElement = type.IsElement,
            allowedAsRoot = type.AllowedAsRoot,
            variations = type.Variations.ToString(),
            allowedTemplates = type.AllowedTemplates?.Select(t => new { key = t.Key, alias = t.Alias }).ToArray() ?? Array.Empty<object>(),
            defaultTemplateAlias = type.DefaultTemplate?.Alias,
            compositions = type.ContentTypeComposition.Select(c => new { key = c.Key, alias = c.Alias }).ToArray(),
            propertyGroups = groups,
            orphanProperties = (type.NoGroupPropertyTypes ?? Enumerable.Empty<IPropertyType>()).Select(MapProperty).ToArray(),
        };

        return SnapshotItemFactory.Create(
            kind,
            type.Key,
            type.Name ?? type.Alias,
            payload,
            logicalAlias: type.Alias);
    }

    internal static IEnumerable<SnapshotItem> MapCompositions(IContentType type)
    {
        foreach (IContentTypeComposition composition in type.ContentTypeComposition)
        {
            string identity = $"composition:{type.Key:D}:{composition.Key:D}";
            var payload = new
            {
                ownerKey = type.Key,
                ownerAlias = type.Alias,
                compositionKey = composition.Key,
                compositionAlias = composition.Alias,
            };

            yield return SnapshotItemFactory.CreateWithIdentity(
                SnapshotItemKind.Composition,
                identity,
                $"{type.Alias} ← {composition.Alias}",
                payload,
                logicalAlias: $"{type.Alias}:{composition.Alias}",
                parentIdentity: SnapshotItemFactory.BuildKeyIdentity(
                    type.IsElement ? SnapshotItemKind.ElementType : SnapshotItemKind.DocumentType,
                    type.Key));
        }
    }

    private static object MapProperty(IPropertyType property) => new
    {
        key = property.Key,
        alias = property.Alias,
        name = property.Name,
        description = property.Description,
        dataTypeKey = property.DataTypeKey,
        propertyEditorAlias = property.PropertyEditorAlias,
        mandatory = property.Mandatory,
        mandatoryMessage = property.MandatoryMessage,
        validationRegExp = property.ValidationRegExp,
        validationRegExpMessage = property.ValidationRegExpMessage,
        labelOnTop = property.LabelOnTop,
        sortOrder = property.SortOrder,
        variations = property.Variations.ToString(),
        supportsPublishing = property.SupportsPublishing,
    };
}

public sealed class ElementTypeSnapshotCollector : ISnapshotCollector
{
    private readonly IContentTypeService _contentTypes;

    public ElementTypeSnapshotCollector(IContentTypeService contentTypes) =>
        _contentTypes = contentTypes;

    public string Name => "ElementTypes";

    public bool IsRequired => true;

    public Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var items = new List<SnapshotItem>();
        foreach (IContentType type in _contentTypes.GetAll())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!type.IsElement)
            {
                continue;
            }

            items.Add(DocumentTypeSnapshotCollector.MapContentType(type, SnapshotItemKind.ElementType));
            items.AddRange(DocumentTypeSnapshotCollector.MapCompositions(type));
        }

        return Task.FromResult<IReadOnlyList<SnapshotItem>>(items);
    }
}

public sealed class DataTypeSnapshotCollector : ISnapshotCollector
{
    private readonly IDataTypeService _dataTypes;
    private readonly ISensitiveConfigurationFilter _sensitiveFilter;

    public DataTypeSnapshotCollector(IDataTypeService dataTypes, ISensitiveConfigurationFilter sensitiveFilter)
    {
        _dataTypes = dataTypes;
        _sensitiveFilter = sensitiveFilter;
    }

    public string Name => "DataTypes";

    public bool IsRequired => true;

    public async Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<IDataType> all = await _dataTypes.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false);
        var items = new List<SnapshotItem>();
        foreach (IDataType dataType in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyDictionary<string, object?> configuration = _sensitiveFilter.Filter(
                dataType.ConfigurationData?.ToDictionary(
                    k => k.Key,
                    v => (object?)v.Value,
                    StringComparer.Ordinal) ?? new Dictionary<string, object?>(StringComparer.Ordinal));

            var payload = new
            {
                key = dataType.Key,
                name = dataType.Name,
                editorAlias = dataType.EditorAlias,
                editorUiAlias = dataType.EditorUiAlias,
                databaseType = dataType.DatabaseType.ToString(),
                configuration,
            };

            items.Add(SnapshotItemFactory.Create(
                SnapshotItemKind.DataType,
                dataType.Key,
                dataType.Name ?? dataType.EditorAlias,
                payload,
                logicalAlias: dataType.Name));
        }

        return items;
    }
}

public sealed class TemplateSnapshotCollector : ISnapshotCollector
{
    private readonly ITemplateService _templates;

    public TemplateSnapshotCollector(ITemplateService templates) => _templates = templates;

    public string Name => "Templates";

    public bool IsRequired => true;

    public async Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<ITemplate> all = await _templates.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false);
        var items = new List<SnapshotItem>();
        foreach (ITemplate template in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var payload = new
            {
                key = template.Key,
                alias = template.Alias,
                name = template.Name,
                masterTemplateAlias = template.MasterTemplateAlias,
                isMasterTemplate = template.IsMasterTemplate,
                // Umbraco may add a BOM or drop a trailing newline when it saves a template.
                content = NormalizeTemplateContent(template.Content),
            };

            items.Add(SnapshotItemFactory.Create(
                SnapshotItemKind.Template,
                template.Key,
                template.Name ?? template.Alias,
                payload,
                logicalAlias: template.Alias));
        }

        return items;
    }

    private static string? NormalizeTemplateContent(string? content)
    {
        if (string.IsNullOrEmpty(content))
        {
            return content;
        }

        return content.TrimStart('\uFEFF').TrimEnd('\r', '\n');
    }
}

public sealed class DictionarySnapshotCollector : ISnapshotCollector
{
    private readonly IDictionaryItemService _dictionary;

    public DictionarySnapshotCollector(IDictionaryItemService dictionary) => _dictionary = dictionary;

    public string Name => "DictionaryItems";

    public bool IsRequired => true;

    public async Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var items = new List<SnapshotItem>();
        IEnumerable<IDictionaryItem> roots = await _dictionary.GetAtRootAsync().ConfigureAwait(false);
        foreach (IDictionaryItem root in roots)
        {
            await CollectRecursiveAsync(root, parentIdentity: null, items, cancellationToken).ConfigureAwait(false);
        }

        return items;
    }

    private async Task CollectRecursiveAsync(
        IDictionaryItem item,
        string? parentIdentity,
        List<SnapshotItem> items,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var payload = new
        {
            key = item.Key,
            itemKey = item.ItemKey,
            parentId = item.ParentId,
            translations = item.Translations
                .Select(t => new { isoCode = t.LanguageIsoCode, value = t.Value })
                .ToArray(),
        };

        items.Add(SnapshotItemFactory.Create(
            SnapshotItemKind.DictionaryItem,
            item.Key,
            item.ItemKey,
            payload,
            logicalAlias: item.ItemKey,
            parentIdentity: parentIdentity));

        string identity = SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DictionaryItem, item.Key);
        IEnumerable<IDictionaryItem> children = await _dictionary.GetChildrenAsync(item.Key).ConfigureAwait(false);
        foreach (IDictionaryItem child in children)
        {
            await CollectRecursiveAsync(child, identity, items, cancellationToken).ConfigureAwait(false);
        }
    }
}

public sealed class LanguageSnapshotCollector : ISnapshotCollector
{
    private readonly ILanguageService _languages;

    public LanguageSnapshotCollector(ILanguageService languages) => _languages = languages;

    public string Name => "Languages";

    public bool IsRequired => true;

    public async Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<ILanguage> all = await _languages.GetAllAsync().ConfigureAwait(false);
        var items = new List<SnapshotItem>();
        foreach (ILanguage language in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // ILanguage.Key is not stored in umbracoLanguage, so each load mints a new GUID.
            Guid key = StableLanguageKey(language.IsoCode);
            var payload = new
            {
                key,
                isoCode = language.IsoCode,
                cultureName = language.CultureName,
                isDefault = language.IsDefault,
                isMandatory = language.IsMandatory,
                fallbackIsoCode = language.FallbackIsoCode,
            };

            items.Add(SnapshotItemFactory.Create(
                SnapshotItemKind.Language,
                key,
                language.IsoCode,
                payload,
                logicalAlias: language.IsoCode));
        }

        return items;
    }

    private static Guid StableLanguageKey(string isoCode)
    {
        byte[] hash = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes("language:" + isoCode.Trim().ToLowerInvariant()));
        Span<byte> bytes = hash.AsSpan(0, 16);
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }
}

public sealed class DomainSnapshotCollector : ISnapshotCollector
{
    private readonly IDomainService _domains;

    public DomainSnapshotCollector(IDomainService domains) => _domains = domains;

    public string Name => "Domains";

    public bool IsRequired => true;

    public async Task<IReadOnlyList<SnapshotItem>> CollectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<IDomain> all = await _domains.GetAllAsync(includeWildcards: true).ConfigureAwait(false);
        var items = new List<SnapshotItem>();
        foreach (IDomain domain in all)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Guid key = domain.Key != Guid.Empty
                ? domain.Key
                : CreateStableGuid($"domain:{domain.DomainName}:{domain.LanguageIsoCode}:{domain.RootContentId}");

            var payload = new
            {
                key,
                domainName = domain.DomainName,
                languageIsoCode = domain.LanguageIsoCode,
                rootContentId = domain.RootContentId,
                isWildcard = domain.IsWildcard,
                sortOrder = domain.SortOrder,
            };

            items.Add(SnapshotItemFactory.Create(
                SnapshotItemKind.Domain,
                key,
                domain.DomainName,
                payload,
                logicalAlias: domain.DomainName));
        }

        return items;
    }

    private static Guid CreateStableGuid(string input)
    {
        byte[] hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input));
        Span<byte> bytes = hash.AsSpan(0, 16);
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes);
    }
}
