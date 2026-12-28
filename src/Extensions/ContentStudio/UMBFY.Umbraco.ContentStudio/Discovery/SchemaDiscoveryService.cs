using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

public sealed class SchemaDiscoveryService : ISchemaDiscoveryService
{
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly ILanguageService _languages;
    private readonly PropertyEditorCapabilityClassifier _classifier;
    private readonly BlockEditorIntrospector _blockEditors;
    private readonly SchemaSnapshotCache _cache;

    public SchemaDiscoveryService(
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        ILanguageService languages,
        PropertyEditorCapabilityClassifier classifier,
        BlockEditorIntrospector blockEditors,
        SchemaSnapshotCache cache)
    {
        _contentTypes = contentTypes ?? throw new ArgumentNullException(nameof(contentTypes));
        _dataTypes = dataTypes ?? throw new ArgumentNullException(nameof(dataTypes));
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
        _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
        _blockEditors = blockEditors ?? throw new ArgumentNullException(nameof(blockEditors));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    public async Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IContentType[] allTypes = _contentTypes.GetAll().ToArray();
        IDataType[] allDataTypes = (await _dataTypes.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false)).ToArray();
        string[] cultures = (await _languages.GetAllAsync().ConfigureAwait(false))
            .Select(l => l.IsoCode)
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        string fingerprint = SchemaFingerprint.Compute(allTypes, allDataTypes, cultures);
        if (_cache.TryGet(fingerprint) is { } cached)
        {
            return cached;
        }

        cancellationToken.ThrowIfCancellationRequested();

        Dictionary<Guid, IDataType> dataTypesByKey = allDataTypes.ToDictionary(d => d.Key);
        Dictionary<Guid, string> elementAliases = allTypes
            .Where(t => t.IsElement)
            .ToDictionary(t => t.Key, t => t.Alias);

        List<ContentTypeProfile> documents = [];
        List<ContentTypeProfile> elements = [];
        int supported = 0, unsupported = 0, unknown = 0, propertyCount = 0;

        foreach (IContentType type in allTypes.OrderBy(t => t.Alias, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ContentTypeProfile profile = MapType(type, dataTypesByKey, ref propertyCount, ref supported, ref unsupported, ref unknown);
            if (type.IsElement)
            {
                elements.Add(profile);
            }
            else
            {
                documents.Add(profile);
            }
        }

        List<BlockEditorProfile> blockEditors = [];
        foreach (IDataType dataType in allDataTypes.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            BlockEditorProfile? profile = _blockEditors.TryCreate(dataType, elementAliases);
            if (profile is not null)
            {
                blockEditors.Add(profile);
            }
        }

        var snapshot = new SchemaSnapshot
        {
            Fingerprint = fingerprint,
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = cultures,
            DocumentTypes = documents,
            ElementTypes = elements,
            BlockEditors = blockEditors,
            Coverage = new CapabilityCoverage
            {
                PropertyCount = propertyCount,
                SupportedCount = supported,
                UnsupportedCount = unsupported,
                UnknownCount = unknown,
            },
        };

        return _cache.Set(snapshot);
    }

    private ContentTypeProfile MapType(
        IContentType type,
        IReadOnlyDictionary<Guid, IDataType> dataTypesByKey,
        ref int propertyCount,
        ref int supported,
        ref int unsupported,
        ref int unknown)
    {
        List<PropertyCapability> properties = [];
        foreach (IPropertyType property in type.CompositionPropertyTypes.OrderBy(p => p.SortOrder).ThenBy(p => p.Alias))
        {
            dataTypesByKey.TryGetValue(property.DataTypeKey, out IDataType? dataType);
            PropertyCapability capability = _classifier.Classify(
                property.Alias,
                property.Name ?? property.Alias,
                property.DataTypeKey,
                property.PropertyEditorAlias,
                property.Mandatory,
                property.ValidationRegExp,
                property.Variations.ToString(),
                dataType?.ConfigurationObject,
                property.Key,
                dataType is null ? null : new DateTimeOffset(DateTime.SpecifyKind(dataType.UpdateDate, DateTimeKind.Utc)),
                property.Description);

            properties.Add(capability);
            propertyCount++;
            if (capability.Supported)
            {
                supported++;
            }
            else if (capability.Kind == PropertyEditorKind.Unknown)
            {
                unknown++;
            }
            else
            {
                unsupported++;
            }
        }

        return new ContentTypeProfile
        {
            Key = type.Key,
            Alias = type.Alias,
            Name = type.Name ?? type.Alias,
            IsElement = type.IsElement,
            AllowedAsRoot = type.AllowedAsRoot,
            Variations = type.Variations.ToString(),
            Icon = type.Icon,
            Compositions = type.ContentTypeComposition
                .Select(c => new CompositionRef { Key = c.Key, Alias = c.Alias })
                .OrderBy(c => c.Alias, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            AllowedChildAliases = (type.AllowedContentTypes ?? [])
                .Select(a => a.Alias)
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Cast<string>()
                .OrderBy(a => a, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            Properties = properties,
        };
    }
}
