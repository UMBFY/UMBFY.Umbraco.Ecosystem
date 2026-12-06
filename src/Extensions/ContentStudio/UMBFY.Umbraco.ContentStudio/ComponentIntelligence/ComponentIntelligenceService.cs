using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Builds a normalized Component Intelligence catalogue from <see cref="ISchemaDiscoveryService"/>.
/// M4.1 is read-only: no AI calls, no content writes, no document-type creation.
/// </summary>
public sealed class ComponentIntelligenceService : IComponentIntelligenceService
{
    public const int MaxCatalogueRecursionDepth = BlockEditorIntrospector.MaxAreaNestingDepth;

    private readonly ISchemaDiscoveryService _schema;
    private readonly ComponentIntelligenceCatalogueCache _cache;

    public ComponentIntelligenceService(
        ISchemaDiscoveryService schema,
        ComponentIntelligenceCatalogueCache cache)
    {
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    public async Task<ComponentIntelligenceCatalogue> GetCatalogueAsync(CancellationToken cancellationToken = default)
    {
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ComponentIntelligenceCatalogue? cached = _cache.TryGet(snapshot.Fingerprint);
        if (cached is not null)
            return cached;

        ComponentIntelligenceCatalogue catalogue = Build(snapshot);
        return _cache.Set(catalogue);
    }

    public async Task<ComponentIntelligenceEntry?> GetEntryAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        ComponentIntelligenceCatalogue catalogue = await GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        return catalogue.DocumentTypes.FirstOrDefault(e => e.Key == contentTypeKey)
            ?? catalogue.ElementTypes.FirstOrDefault(e => e.Key == contentTypeKey);
    }

    /// <summary>Clears catalogue cache. Schema fingerprint mismatch also rebuilds on next read.</summary>
    public void Invalidate() => _cache.Invalidate();

    internal static ComponentIntelligenceCatalogue Build(SchemaSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Dictionary<Guid, List<ComponentPlacementConstraint>> placements = BuildPlacements(snapshot.BlockEditors);
        IReadOnlyList<ComponentIntelligenceEntry> documents = snapshot.DocumentTypes
            .Select(t => MapEntry(t, placements, isElement: false))
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        IReadOnlyList<ComponentIntelligenceEntry> elements = snapshot.ElementTypes
            .Select(t => MapEntry(t, placements, isElement: true))
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        IReadOnlyList<BlockEditorIntelligence> editors = snapshot.BlockEditors
            .Select(MapBlockEditor)
            .OrderBy(e => e.DataTypeName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int ready = documents.Concat(elements).Count(e => e.GenerationReadiness == GenerationReadiness.Ready);
        int partial = documents.Concat(elements).Count(e => e.GenerationReadiness == GenerationReadiness.Partial);
        int notReady = documents.Concat(elements).Count(e => e.GenerationReadiness == GenerationReadiness.NotReady);

        return new ComponentIntelligenceCatalogue
        {
            SchemaFingerprint = snapshot.Fingerprint,
            GeneratedUtc = DateTimeOffset.UtcNow,
            Cultures = snapshot.Cultures,
            DocumentTypes = documents,
            ElementTypes = elements,
            BlockEditors = editors,
            Coverage = new ComponentIntelligenceCoverage
            {
                DocumentTypeCount = documents.Count,
                ElementTypeCount = elements.Count,
                BlockEditorCount = editors.Count,
                ReadyCount = ready,
                PartialCount = partial,
                NotReadyCount = notReady,
            },
        };
    }

    private static ComponentIntelligenceEntry MapEntry(
        ContentTypeProfile type,
        IReadOnlyDictionary<Guid, List<ComponentPlacementConstraint>> placements,
        bool isElement)
    {
        bool nested = type.Properties.Any(p =>
            p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList);
        ComponentPurposeSuggestion purpose = ComponentPurposeSuggestor.Suggest(type, nested);

        var properties = type.Properties.Select(MapProperty).ToArray();
        (string readiness, string[] notes) = EvaluateReadiness(properties);

        placements.TryGetValue(type.Key, out List<ComponentPlacementConstraint>? place);
        return new ComponentIntelligenceEntry
        {
            Key = type.Key,
            Alias = type.Alias,
            Name = type.Name,
            IsElement = isElement || type.IsElement,
            AllowedAsRoot = type.AllowedAsRoot,
            Variations = type.Variations,
            Icon = type.Icon,
            Compositions = type.Compositions,
            AllowedChildAliases = type.AllowedChildAliases,
            Properties = properties,
            Purpose = purpose,
            GenerationReadiness = readiness,
            ReadinessNotes = notes,
            Placement = place ?? [],
        };
    }

    private static ComponentPropertyIntelligence MapProperty(PropertyCapability property)
    {
        (string generationClass, string reason) = PropertyGenerationClassifier.Classify(property);
        return new ComponentPropertyIntelligence
        {
            Key = property.Key,
            Alias = property.Alias,
            Name = property.Name,
            PropertyEditorAlias = property.PropertyEditorAlias,
            Kind = property.Kind,
            Supported = property.Supported,
            UnsupportedReason = property.UnsupportedReason,
            Mandatory = property.Mandatory,
            ValidationRegExp = property.ValidationRegExp,
            Variations = property.Variations,
            Constraints = property.Constraints,
            GenerationClass = generationClass,
            GenerationClassReason = reason,
            // Defaults are not always exposed on IPropertyType across channels; flag remains false until discovered.
            HasDefaultValueHint = false,
        };
    }

    private static (string Readiness, string[] Notes) EvaluateReadiness(
        IReadOnlyList<ComponentPropertyIntelligence> properties)
    {
        if (properties.Count == 0)
            return (GenerationReadiness.NotReady, ["No properties discovered on this type."]);

        int ai = properties.Count(p => p.GenerationClass == PropertyGenerationClass.AiGeneratable);
        int unsupportedMandatory = properties.Count(p =>
            p.Mandatory && p.GenerationClass == PropertyGenerationClass.Unsupported);
        int referenceMandatory = properties.Count(p =>
            p.Mandatory && p.GenerationClass == PropertyGenerationClass.ReferenceSelectionRequired);
        int nested = properties.Count(p =>
            p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList);

        var notes = new List<string>();
        if (unsupportedMandatory > 0)
            notes.Add($"{unsupportedMandatory} mandatory unsupported editor(s) block automatic generation.");
        if (referenceMandatory > 0)
            notes.Add($"{referenceMandatory} mandatory reference field(s) require human selection.");
        if (nested > 0)
            notes.Add("Nested Block Grid/List structure is catalogued; composition generation is a later M4 milestone.");
        if (ai == 0)
            notes.Add("No AI-generatable text properties.");

        if (unsupportedMandatory > 0 || (ai == 0 && referenceMandatory > 0))
            return (GenerationReadiness.NotReady, notes.ToArray());
        if (ai > 0 && (referenceMandatory > 0 || nested > 0 || properties.Any(p =>
                p.GenerationClass is PropertyGenerationClass.HumanInputRequired
                    or PropertyGenerationClass.Unsupported)))
            return (GenerationReadiness.Partial, notes.Count > 0 ? notes.ToArray() : ["Mix of AI-generatable and human/reference fields."]);
        if (ai > 0)
            return (GenerationReadiness.Ready, ["All discovered fields are AI-generatable or deterministically configurable."]);

        return (GenerationReadiness.NotReady, notes.Count > 0 ? notes.ToArray() : ["No generatable fields."]);
    }

    private static Dictionary<Guid, List<ComponentPlacementConstraint>> BuildPlacements(
        IReadOnlyList<BlockEditorProfile> editors)
    {
        var map = new Dictionary<Guid, List<ComponentPlacementConstraint>>();
        foreach (BlockEditorProfile editor in editors)
        {
            foreach (BlockTypeCapability block in editor.Blocks)
            {
                if (block.ContentElementTypeKey == Guid.Empty)
                    continue;

                if (!map.TryGetValue(block.ContentElementTypeKey, out List<ComponentPlacementConstraint>? list))
                {
                    list = [];
                    map[block.ContentElementTypeKey] = list;
                }

                list.Add(new ComponentPlacementConstraint
                {
                    DataTypeKey = editor.DataTypeKey,
                    DataTypeName = editor.DataTypeName,
                    EditorKind = editor.Kind,
                    AllowAtRoot = block.AllowAtRoot,
                    AllowInAreas = block.AllowInAreas,
                    AreaAliases = block.Areas.Select(a => a.Alias).Where(a => !string.IsNullOrWhiteSpace(a)).ToArray(),
                    GridColumns = editor.GridColumns,
                    MinBlocks = editor.MinBlocks,
                    MaxBlocks = editor.MaxBlocks,
                });
            }
        }

        return map;
    }

    private static BlockEditorIntelligence MapBlockEditor(BlockEditorProfile editor) =>
        new()
        {
            DataTypeKey = editor.DataTypeKey,
            DataTypeName = editor.DataTypeName,
            PropertyEditorAlias = editor.PropertyEditorAlias,
            Kind = editor.Kind,
            GridColumns = editor.GridColumns,
            MinBlocks = editor.MinBlocks,
            MaxBlocks = editor.MaxBlocks,
            Blocks = editor.Blocks.Select(b => new BlockTypeIntelligence
            {
                ContentElementTypeKey = b.ContentElementTypeKey,
                ContentElementTypeAlias = b.ContentElementTypeAlias,
                SettingsElementTypeKey = b.SettingsElementTypeKey,
                SettingsElementTypeAlias = b.SettingsElementTypeAlias,
                Label = b.Label,
                AllowAtRoot = b.AllowAtRoot,
                AllowInAreas = b.AllowInAreas,
                Areas = b.Areas,
                SuggestedPurpose = ComponentPurposeSuggestor.SuggestForBlockLabel(
                    b.Label,
                    b.ContentElementTypeAlias,
                    hasAreas: b.Areas.Count > 0),
            }).ToArray(),
        };
}
