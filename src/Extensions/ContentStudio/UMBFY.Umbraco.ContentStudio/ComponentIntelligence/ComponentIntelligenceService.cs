using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Builds a normalized Component Intelligence catalogue from <see cref="ISchemaDiscoveryService"/>.
/// M4.1 is read-only: no AI calls, no content writes, no document-type creation.
/// </summary>
public sealed class ComponentIntelligenceService : IComponentIntelligenceService
{
    public const int MaxCatalogueRecursionDepth = ComponentDependencyWalker.MaxDepth;
    public const int MaxDependencyNodes = ComponentDependencyWalker.MaxNodes;

    private readonly ISchemaDiscoveryService _schema;
    private readonly ComponentIntelligenceCatalogueCache _cache;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessKnowledgeContentValidator _contentScope;
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IBlockSettingsStore _settings;

    public ComponentIntelligenceService(
        ISchemaDiscoveryService schema,
        ComponentIntelligenceCatalogueCache cache,
        IContentStudioAccessService access,
        IBusinessCultureCatalog cultures,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessKnowledgeContentValidator contentScope,
        IContentService content,
        IIdKeyMap idKeys,
        IBlockSettingsStore settings)
    {
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _contentScope = contentScope ?? throw new ArgumentNullException(nameof(contentScope));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<ComponentIntelligenceCatalogue> GetCatalogueAsync(CancellationToken cancellationToken = default)
    {
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ComponentIntelligenceCatalogue catalogue = _cache.TryGet(snapshot.Fingerprint) ?? _cache.Set(Build(snapshot));

        // Read every time, so a change made on another server counts here at once.
        IReadOnlyList<BlockSettingsDto> settings = await _settings.ListAsync(cancellationToken).ConfigureAwait(false);
        return settings.Count == 0
            ? catalogue
            : _cache.WithSettings(catalogue, BlockSettings.Stamp(settings), () => BlockSettings.Apply(catalogue, settings));
    }

    public async Task<ComponentIntelligenceEntry?> GetEntryAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        ComponentIntelligenceCatalogue catalogue = await GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        return catalogue.DocumentTypes.FirstOrDefault(e => e.Key == contentTypeKey)
            ?? catalogue.ElementTypes.FirstOrDefault(e => e.Key == contentTypeKey);
    }

    public async Task<ScopedComponentIntelligenceCatalogue> GetScopedCatalogueAsync(
        IUser user,
        ScopedComponentIntelligenceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(request);

        if (request.SiteRootKey == Guid.Empty)
            throw new ComponentIntelligenceValidationException("siteRootKey is required.");

        string cultureKey = string.IsNullOrWhiteSpace(request.Culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : request.Culture.Trim();
        try
        {
            // Match sibling Content Studio APIs: only true website roots may authorize scoped composition.
            await _websiteRoots.EnsureWebsiteRootAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);

            if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
                throw new ComponentIntelligenceForbiddenException("Browse permission is required on the website root.");

            if (!string.Equals(cultureKey, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
                cultureKey = await _cultures.NormalizeConfiguredCultureAsync(cultureKey, cancellationToken).ConfigureAwait(false);
            await _cultures.EnsureUserMayAccessCultureAsync(user, cultureKey, cancellationToken).ConfigureAwait(false);
            await _cultures.EnsureCultureAllowedForSiteAsync(request.SiteRootKey, cultureKey, cancellationToken)
                .ConfigureAwait(false);

            if (request.ParentDocumentKey is Guid parentKey && parentKey != Guid.Empty)
            {
                await _contentScope
                    .EnsureContentScopedToSiteAsync(user, parentKey, request.SiteRootKey, cultureKey, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (ComponentIntelligenceForbiddenException)
        {
            throw;
        }
        catch (ComponentIntelligenceValidationException)
        {
            throw;
        }
        catch (BusinessProfileForbiddenException ex)
        {
            throw new ComponentIntelligenceForbiddenException(ex.Message);
        }
        catch (BusinessProfileValidationException ex)
        {
            throw new ComponentIntelligenceValidationException(ex.Message);
        }

        // Permission-sensitive results are never stored in the global schema cache.
        ComponentIntelligenceCatalogue catalogue = await GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        return await BuildScopedAsync(catalogue, user, request, cultureKey, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Clears catalogue cache. Schema fingerprint mismatch also rebuilds on next read.</summary>
    public void Invalidate() => _cache.Invalidate();

    internal static ComponentIntelligenceCatalogue Build(SchemaSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Dictionary<Guid, BlockEditorProfile> editorsByKey = snapshot.BlockEditors
            .ToDictionary(e => e.DataTypeKey);
        Dictionary<Guid, ContentTypeProfile> typesByKey = snapshot.DocumentTypes
            .Concat(snapshot.ElementTypes)
            .GroupBy(t => t.Key)
            .ToDictionary(g => g.Key, g => g.First());

        Dictionary<Guid, List<ComponentPlacementConstraint>> placements = BuildPlacements(snapshot.BlockEditors);
        IReadOnlyList<ComponentIntelligenceEntry> documents = snapshot.DocumentTypes
            .Select(t => MapEntry(t, placements, editorsByKey, typesByKey, isElement: false))
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        IReadOnlyList<ComponentIntelligenceEntry> elements = snapshot.ElementTypes
            .Select(t => MapEntry(t, placements, editorsByKey, typesByKey, isElement: true))
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Dictionary<(Guid ContentKey, Guid DataTypeKey), ComponentGenerationReadiness> registrationReadiness =
            documents.Concat(elements)
                .SelectMany(e => e.Placement
                    .Where(p => p.Readiness is not null)
                    .Select(p => (Key: (e.Key, p.DataTypeKey), Readiness: p.Readiness!)))
                .GroupBy(x => x.Key)
                .ToDictionary(g => g.Key, g => g.First().Readiness);
        IReadOnlyList<BlockEditorIntelligence> editors = snapshot.BlockEditors
            .Select(e => MapBlockEditor(e, registrationReadiness))
            .OrderBy(e => e.DataTypeName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int ready = documents.Concat(elements).Count(e => e.GenerationReadiness == GenerationReadiness.Ready);
        int partial = documents.Concat(elements).Count(e => e.GenerationReadiness == GenerationReadiness.Partial);
        int notReady = documents.Concat(elements).Count(e => e.GenerationReadiness == GenerationReadiness.NotReady);

        var catalogue = new ComponentIntelligenceCatalogue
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
        return catalogue with { ElementTypes = [.. elements.Select(e => WithUses(BlockFieldFiller.Describe(e, catalogue)))] };

        static ComponentIntelligenceEntry WithUses(ComponentIntelligenceEntry element) =>
            element with { Properties = [.. element.Properties.Select(p => p with { Uses = BlockFieldFiller.Uses(p) })] };
    }

    private async Task<ScopedComponentIntelligenceCatalogue> BuildScopedAsync(
        ComponentIntelligenceCatalogue catalogue,
        IUser user,
        ScopedComponentIntelligenceRequest request,
        string cultureKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var allowedChildren = new List<AllowedChildDocumentType>();
        bool parentTypeResolved = false;
        if (request.ParentDocumentKey is Guid parentKey && parentKey != Guid.Empty)
        {
            // Browse on parent for future page creation discovery (read-only; no writes).
            if (!await _access.CanBrowseAsync(user, parentKey, cancellationToken).ConfigureAwait(false))
                throw new ComponentIntelligenceForbiddenException("Browse permission is required on the parent document.");

            Attempt<int> id = _idKeys.GetIdForKey(parentKey, UmbracoObjectTypes.Document);
            IContent? parent = id.Success ? _content.GetById(id.Result) : null;
            if (parent is null)
                throw new ComponentIntelligenceValidationException("Parent document was not found.");

            ComponentIntelligenceEntry? parentType = catalogue.DocumentTypes
                .FirstOrDefault(d => d.Key == parent.ContentType.Key);
            if (parentType is not null)
            {
                parentTypeResolved = true;
                foreach (string childAlias in parentType.AllowedChildAliases)
                {
                    ComponentIntelligenceEntry? child = catalogue.DocumentTypes
                        .FirstOrDefault(d => string.Equals(d.Alias, childAlias, StringComparison.OrdinalIgnoreCase));
                    if (child is not null)
                    {
                        allowedChildren.Add(new AllowedChildDocumentType
                        {
                            Key = child.Key,
                            Alias = child.Alias,
                            Name = child.Name,
                        });
                    }
                }
            }
        }

        ComponentIntelligenceEntry? targetDoc = null;
        if (request.TargetDocumentTypeKey is Guid docKey && docKey != Guid.Empty)
        {
            targetDoc = catalogue.DocumentTypes.FirstOrDefault(d => d.Key == docKey);
            if (targetDoc is null)
            {
                throw new ComponentIntelligenceValidationException(
                    "Target document type was not found in the schema catalogue.");
            }

            if (parentTypeResolved && allowedChildren.All(c => c.Key != targetDoc.Key))
            {
                throw new ComponentIntelligenceValidationException(
                    "Target document type is not an allowed child of the selected parent document.");
            }
        }

        if (request.TargetPropertyTypeKey is Guid orphanProperty && orphanProperty != Guid.Empty && targetDoc is null)
        {
            throw new ComponentIntelligenceValidationException(
                "Target document type is required when a target property is supplied.");
        }

        IEnumerable<ComponentPropertyIntelligence> compositionSourceProperties =
            targetDoc?.Properties
                .Where(p => p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList)
            ?? [];

        if (request.TargetPropertyTypeKey is Guid propertyKey && propertyKey != Guid.Empty)
        {
            compositionSourceProperties = compositionSourceProperties.Where(p => p.Key == propertyKey);
            if (targetDoc is not null && !compositionSourceProperties.Any())
                throw new ComponentIntelligenceValidationException(
                    "Target property was not found on the document type or is not a Block Grid/List editor.");
        }

        var compositionProperties = new List<DocumentCompositionProperty>();
        var allowedComponentKeys = new HashSet<Guid>();
        var scopedEditors = new List<BlockEditorIntelligence>();
        string? uneditable = null;

        foreach (ComponentPropertyIntelligence property in compositionSourceProperties)
        {
            BlockEditorIntelligence? editor = catalogue.BlockEditors
                .FirstOrDefault(e => e.DataTypeKey == property.DataTypeKey);
            if (editor is null)
                continue;

            if (VariantBlockOnInvariantPage(targetDoc!, editor, catalogue.ElementTypes) is { } block)
            {
                uneditable = $"Umbraco cannot edit \"{property.Name}\" on this page type: the page type has no language or segment "
                    + $"variants, but its block \"{block}\" does. Choose another page type, or change one of the two in Settings.";
                continue;
            }

            // Never merge unrelated allowed-block configurations across Data Types.
            scopedEditors.Add(editor);
            Guid[] allowedKeys = editor.Blocks.Select(b => b.ContentElementTypeKey)
                .Where(k => k != Guid.Empty)
                .Distinct()
                .ToArray();
            foreach (Guid key in allowedKeys)
                allowedComponentKeys.Add(key);

            compositionProperties.Add(new DocumentCompositionProperty
            {
                DocumentTypeKey = targetDoc!.Key,
                DocumentTypeAlias = targetDoc.Alias,
                PropertyTypeKey = property.Key,
                PropertyAlias = property.Alias,
                PropertyName = property.Name,
                DataTypeKey = property.DataTypeKey,
                DataTypeUpdatedUtc = property.DataTypeUpdatedUtc,
                PropertyEditorAlias = property.PropertyEditorAlias,
                Kind = property.Kind,
                Variations = property.Variations,
                ConfigurationFingerprint = property.ConfigurationFingerprint ?? editor.ConfigurationFingerprint,
                AllowedBlockContentTypeKeys = allowedKeys,
            });
        }

        // Say why before anything is planned: a page made this way could not be opened for editing.
        if (compositionProperties.Count == 0 && uneditable is not null)
            throw new ComponentIntelligenceValidationException(uneditable);

        IReadOnlyList<ComponentIntelligenceEntry> allowedComponents;
        if (targetDoc is null)
        {
            // Site/culture authorized but no document type yet: return no composition components.
            allowedComponents = [];
        }
        else if (request.TargetPropertyTypeKey is not null || compositionProperties.Count > 0)
        {
            allowedComponents = catalogue.ElementTypes
                .Where(e => allowedComponentKeys.Contains(e.Key))
                .Select(FilterPlacementToScopedEditors)
                .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            ComponentIntelligenceEntry FilterPlacementToScopedEditors(ComponentIntelligenceEntry entry)
            {
                HashSet<Guid> editorKeys = scopedEditors.Select(e => e.DataTypeKey).ToHashSet();
                ComponentPlacementConstraint[] scopedPlacements = entry.Placement
                    .Where(p => editorKeys.Contains(p.DataTypeKey))
                    .ToArray();
                // Registration-specific readiness for the selected Data Type(s) — never copy global aggregate.
                ComponentGenerationReadiness readiness = ResolveRegistrationReadiness(scopedPlacements)
                    ?? entry.Readiness;
                return entry with
                {
                    GenerationReadiness = readiness.Overall,
                    ReadinessNotes = readiness.Reasons,
                    Readiness = readiness,
                    Placement = scopedPlacements,
                };
            }
        }
        else
        {
            allowedComponents = [];
        }

        int ready = allowedComponents.Count(e => e.GenerationReadiness == GenerationReadiness.Ready);
        int partial = allowedComponents.Count(e => e.GenerationReadiness == GenerationReadiness.Partial);
        int notReady = allowedComponents.Count(e => e.GenerationReadiness == GenerationReadiness.NotReady);

        return new ScopedComponentIntelligenceCatalogue
        {
            SchemaFingerprint = catalogue.SchemaFingerprint,
            GeneratedUtc = DateTimeOffset.UtcNow,
            SiteRootKey = request.SiteRootKey,
            Culture = cultureKey,
            ParentDocumentKey = request.ParentDocumentKey,
            TargetDocumentTypeKey = request.TargetDocumentTypeKey,
            TargetPropertyTypeKey = request.TargetPropertyTypeKey,
            AllowedChildDocumentTypes = allowedChildren,
            CompositionProperties = compositionProperties,
            AllowedComponents = allowedComponents,
            BlockEditors = scopedEditors
                .GroupBy(e => e.DataTypeKey)
                .Select(g => g.First())
                .OrderBy(e => e.DataTypeName, StringComparer.OrdinalIgnoreCase)
                .ToArray(),
            Coverage = new ComponentIntelligenceCoverage
            {
                DocumentTypeCount = targetDoc is null ? 0 : 1,
                ElementTypeCount = allowedComponents.Count,
                BlockEditorCount = scopedEditors.Select(e => e.DataTypeKey).Distinct().Count(),
                ReadyCount = ready,
                PartialCount = partial,
                NotReadyCount = notReady,
            },
        };
    }

    /// <summary>
    /// The backoffice refuses a whole block editor when any of its block types varies and the page type does not,
    /// even if that block is not used. Returns the name of the first such block.
    /// </summary>
    private static string? VariantBlockOnInvariantPage(
        ComponentIntelligenceEntry page, BlockEditorIntelligence editor, IReadOnlyList<ComponentIntelligenceEntry> elements)
    {
        HashSet<Guid> keys = editor.Blocks.Select(b => b.ContentElementTypeKey).ToHashSet();
        return elements.FirstOrDefault(e => keys.Contains(e.Key) && (OnlyBlockVaries(e, "Culture") || OnlyBlockVaries(e, "Segment")))?.Name;

        bool OnlyBlockVaries(ComponentIntelligenceEntry block, string by) =>
            block.Variations?.Contains(by, StringComparison.OrdinalIgnoreCase) == true
            && page.Variations?.Contains(by, StringComparison.OrdinalIgnoreCase) != true;
    }

    private static ComponentIntelligenceEntry MapEntry(
        ContentTypeProfile type,
        IReadOnlyDictionary<Guid, List<ComponentPlacementConstraint>> placements,
        IReadOnlyDictionary<Guid, BlockEditorProfile> editorsByKey,
        IReadOnlyDictionary<Guid, ContentTypeProfile> typesByKey,
        bool isElement)
    {
        bool nested = type.Properties.Any(p =>
            p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList);
        ComponentPurposeSuggestion purpose = ComponentPurposeSuggestor.Suggest(type, nested);

        var properties = type.Properties.Select(p => MapProperty(p, editorsByKey)).ToArray();
        placements.TryGetValue(type.Key, out List<ComponentPlacementConstraint>? place);

        IReadOnlyList<ComponentDependencyNode> dependencies = ComponentDependencyWalker.Walk(
            type,
            typesByKey,
            editorsByKey);

        // Re-evaluate each registration with shared dependency traversal — never break on first settings.
        IReadOnlyList<ComponentPlacementConstraint> placement = (place ?? [])
            .Select(p =>
            {
                bool settingsMissing = false;
                ContentTypeProfile? settingsType = null;
                if (p.SettingsElementTypeKey is Guid settingsKey)
                {
                    settingsType = typesByKey.GetValueOrDefault(settingsKey);
                    settingsMissing = settingsType is null;
                }

                ComponentGenerationReadiness registrationReadiness = ComponentReadinessEvaluator.Evaluate(
                    properties,
                    [p],
                    dependencies,
                    settingsType,
                    settingsMissing,
                    HoldsOtherBlocks(p.DataTypeKey));
                return ClonePlacement(p, registrationReadiness);
            })
            .ToArray();

        bool HoldsOtherBlocks(Guid dataTypeKey) =>
            editorsByKey.GetValueOrDefault(dataTypeKey)?.Blocks.Any(b => b.ContentElementTypeKey == type.Key && b.Areas.Count > 0) == true;

        // Entry-level readiness is the worst registration overall when placements exist.
        ComponentGenerationReadiness readiness = ResolveRegistrationReadiness(placement)
            ?? ComponentReadinessEvaluator.Evaluate(properties, placement, dependencies, settingsType: null);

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
            GenerationReadiness = readiness.Overall,
            ReadinessNotes = readiness.Reasons,
            Readiness = readiness,
            Placement = placement,
            Dependencies = dependencies,
        };
    }

    /// <summary>
    /// Picks registration readiness for scoped/global summaries. When multiple registrations are
    /// in scope, the worst overall wins so Ready never hides a NotReady registration.
    /// </summary>
    private static ComponentGenerationReadiness? ResolveRegistrationReadiness(
        IReadOnlyList<ComponentPlacementConstraint> placements)
    {
        ComponentGenerationReadiness[] readiness = placements
            .Select(p => p.Readiness)
            .Where(r => r is not null)
            .Cast<ComponentGenerationReadiness>()
            .ToArray();
        if (readiness.Length == 0)
            return null;
        if (readiness.Length == 1)
            return readiness[0];

        return readiness
            .OrderByDescending(r => Rank(r.Overall))
            .First();

        static int Rank(string overall) => overall switch
        {
            GenerationReadiness.NotReady => 3,
            GenerationReadiness.Partial => 2,
            GenerationReadiness.Ready => 1,
            _ => 0,
        };
    }

    private static ComponentPlacementConstraint ClonePlacement(
        ComponentPlacementConstraint source,
        ComponentGenerationReadiness readiness) =>
        new()
        {
            DataTypeKey = source.DataTypeKey,
            DataTypeName = source.DataTypeName,
            EditorKind = source.EditorKind,
            ConfigurationFingerprint = source.ConfigurationFingerprint,
            AllowAtRoot = source.AllowAtRoot,
            AllowInAreas = source.AllowInAreas,
            AreaAliases = source.AreaAliases,
            AcceptedAreas = source.AcceptedAreas,
            GridColumns = source.GridColumns,
            MinBlocks = source.MinBlocks,
            MaxBlocks = source.MaxBlocks,
            ColumnSpan = source.ColumnSpan,
            RowSpan = source.RowSpan,
            MinColumnSpan = source.MinColumnSpan,
            MaxColumnSpan = source.MaxColumnSpan,
            ColumnSpanOptions = source.ColumnSpanOptions,
            RowMinSpan = source.RowMinSpan,
            RowMaxSpan = source.RowMaxSpan,
            AreaGridColumns = source.AreaGridColumns,
            SettingsElementTypeKey = source.SettingsElementTypeKey,
            Readiness = readiness,
        };

    private static ComponentPropertyIntelligence MapProperty(
        PropertyCapability property,
        IReadOnlyDictionary<Guid, BlockEditorProfile> editorsByKey)
    {
        (string generationClass, string reason) = PropertyGenerationClassifier.Classify(property);
        string? fingerprint = null;
        if (editorsByKey.TryGetValue(property.DataTypeKey, out BlockEditorProfile? editor))
            fingerprint = editor.ConfigurationFingerprint;

        return new ComponentPropertyIntelligence
        {
            Key = property.Key,
            Alias = property.Alias,
            Name = property.Name,
            HelpText = string.IsNullOrWhiteSpace(property.Description) ? null : property.Description.Trim(),
            DataTypeKey = property.DataTypeKey,
            DataTypeUpdatedUtc = property.DataTypeUpdatedUtc,
            PropertyEditorAlias = property.PropertyEditorAlias,
            Kind = property.Kind,
            Supported = property.Supported,
            UnsupportedReason = property.UnsupportedReason,
            Mandatory = property.Mandatory,
            ValidationRegExp = property.ValidationRegExp,
            Variations = property.Variations,
            Constraints = property.Constraints,
            ConfigurationFingerprint = fingerprint,
            GenerationClass = generationClass,
            GenerationClassReason = reason,
            // Defaults are not always exposed on IPropertyType across channels; flag remains false until discovered.
            HasDefaultValueHint = false,
            ValueResolved = false,
        };
    }

    /// <summary>
    /// Builds per-element placement from Block Grid/List configs. Area acceptance uses
    /// <see cref="AreaAllowanceKind"/> explicitly (open / restricted / unknown). Area keys and
    /// parent-block identity are retained; aliases alone are never authoritative.
    /// </summary>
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

                var accepted = new List<ComponentAreaAcceptance>();
                foreach (BlockTypeCapability parent in editor.Blocks)
                {
                    foreach (BlockAreaCapability area in parent.Areas)
                    {
                        string acceptance = EvaluateAreaAcceptance(area, block);
                        if (acceptance == AreaAcceptanceKind.Prohibited)
                            continue;

                        accepted.Add(new ComponentAreaAcceptance
                        {
                            AreaKey = area.Key,
                            AreaAlias = area.Alias,
                            ParentBlockContentTypeKey = parent.ContentElementTypeKey,
                            ParentBlockContentTypeAlias = parent.ContentElementTypeAlias,
                            DataTypeKey = editor.DataTypeKey,
                            Acceptance = acceptance,
                            AllowanceKind = area.AllowanceKind,
                        });
                    }
                }

                string[] allowedAliases = accepted
                    .Where(a => a.Acceptance == AreaAcceptanceKind.Allowed && !string.IsNullOrWhiteSpace(a.AreaAlias))
                    .Select(a => a.AreaAlias)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (!map.TryGetValue(block.ContentElementTypeKey, out List<ComponentPlacementConstraint>? list))
                {
                    list = [];
                    map[block.ContentElementTypeKey] = list;
                }

                // Readiness is evaluated per registration in MapEntry (with dependency traversal).
                list.Add(new ComponentPlacementConstraint
                {
                    DataTypeKey = editor.DataTypeKey,
                    DataTypeName = editor.DataTypeName,
                    EditorKind = editor.Kind,
                    ConfigurationFingerprint = editor.ConfigurationFingerprint,
                    AllowAtRoot = block.AllowAtRoot,
                    AllowInAreas = block.AllowInAreas,
                    AreaAliases = allowedAliases,
                    AcceptedAreas = accepted,
                    GridColumns = editor.GridColumns,
                    MinBlocks = editor.MinBlocks,
                    MaxBlocks = editor.MaxBlocks,
                    ColumnSpan = block.ColumnSpan,
                    RowSpan = block.RowSpan,
                    MinColumnSpan = block.MinColumnSpan,
                    MaxColumnSpan = block.MaxColumnSpan,
                    ColumnSpanOptions = block.ColumnSpanOptions,
                    RowMinSpan = block.RowMinSpan,
                    RowMaxSpan = block.RowMaxSpan,
                    AreaGridColumns = block.AreaGridColumns,
                    SettingsElementTypeKey = block.SettingsElementTypeKey,
                });
            }
        }

        return map;
    }

    private static string EvaluateAreaAcceptance(BlockAreaCapability area, BlockTypeCapability candidate)
    {
        if (string.Equals(area.AllowanceKind, AreaAllowanceKind.Unknown, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(area.AllowanceKind))
        {
            return AreaAcceptanceKind.Unknown;
        }

        if (string.Equals(area.AllowanceKind, AreaAllowanceKind.Open, StringComparison.Ordinal))
        {
            // Empty specifiedAllowance ⇒ open to blocks that allowInAreas.
            if (candidate.AllowInAreas == false)
                return AreaAcceptanceKind.Prohibited;
            if (candidate.AllowInAreas == true)
                return AreaAcceptanceKind.Allowed;
            return AreaAcceptanceKind.Unknown;
        }

        // Restricted: must match keys/aliases explicitly.
        if (candidate.ContentElementTypeKey != Guid.Empty
            && area.AllowedElementTypeKeys.Contains(candidate.ContentElementTypeKey))
            return AreaAcceptanceKind.Allowed;

        if (!string.IsNullOrWhiteSpace(candidate.ContentElementTypeAlias)
            && area.AllowedElementTypeAliases.Contains(
                candidate.ContentElementTypeAlias,
                StringComparer.OrdinalIgnoreCase))
            return AreaAcceptanceKind.Allowed;

        return AreaAcceptanceKind.Prohibited;
    }

    private static BlockEditorIntelligence MapBlockEditor(
        BlockEditorProfile editor,
        IReadOnlyDictionary<(Guid ContentKey, Guid DataTypeKey), ComponentGenerationReadiness> registrationReadiness) =>
        new()
        {
            DataTypeKey = editor.DataTypeKey,
            DataTypeName = editor.DataTypeName,
            PropertyEditorAlias = editor.PropertyEditorAlias,
            Kind = editor.Kind,
            ConfigurationFingerprint = editor.ConfigurationFingerprint,
            GridColumns = editor.GridColumns,
            MinBlocks = editor.MinBlocks,
            MaxBlocks = editor.MaxBlocks,
            UseInlineEditor = editor.UseInlineEditor,
            UseSingleBlockMode = editor.UseSingleBlockMode,
            Blocks = editor.Blocks.Select(b =>
            {
                registrationReadiness.TryGetValue((b.ContentElementTypeKey, editor.DataTypeKey), out ComponentGenerationReadiness? readiness);
                return new BlockTypeIntelligence
                {
                    ContentElementTypeKey = b.ContentElementTypeKey,
                    ContentElementTypeAlias = b.ContentElementTypeAlias,
                    SettingsElementTypeKey = b.SettingsElementTypeKey,
                    SettingsElementTypeAlias = b.SettingsElementTypeAlias,
                    Label = b.Label,
                    AllowAtRoot = b.AllowAtRoot,
                    AllowInAreas = b.AllowInAreas,
                    ColumnSpan = b.ColumnSpan,
                    RowSpan = b.RowSpan,
                    MinColumnSpan = b.MinColumnSpan,
                    MaxColumnSpan = b.MaxColumnSpan,
                    ColumnSpanOptions = b.ColumnSpanOptions,
                    ColumnSpanOptionsUnknown = b.ColumnSpanOptionsUnknown,
                    RowMinSpan = b.RowMinSpan,
                    RowMaxSpan = b.RowMaxSpan,
                    AreaGridColumns = b.AreaGridColumns,
                    Areas = b.Areas,
                    SuggestedPurpose = ComponentPurposeSuggestor.SuggestForBlockLabel(
                        b.Label,
                        b.ContentElementTypeAlias,
                        hasAreas: b.Areas.Count > 0),
                    Readiness = readiness,
                };
            }).ToArray(),
        };
}
