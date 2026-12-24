using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Bounded, deterministic planning catalogue issued to the provider as untrusted structured context.
/// Uses only authoritative server identities from scoped Component Intelligence.
/// </summary>
public static class PagePlanPlanningCatalogue
{
    public const int MaxComponents = 48;
    public const int MaxProperties = 16;
    public const int MaxAreasPerBlock = 12;
    public const int MaxOptionalContentPerComponent = 12;

    private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

    public static (string Json, string Fingerprint) Build(
        ScopedComponentIntelligenceCatalogue scoped,
        PagePlanSubmitRequest request)
    {
        ArgumentNullException.ThrowIfNull(scoped);
        ArgumentNullException.ThrowIfNull(request);

        HashSet<Guid>? preferred = request.PreferredComponentKeys is { Count: > 0 }
            ? request.PreferredComponentKeys.Where(k => k != Guid.Empty).ToHashSet()
            : null;

        PagePlanComponentSelection.Result selection = PagePlanComponentSelection.Select(scoped, request, MaxComponents);
        IReadOnlyList<ComponentIntelligenceEntry> components = selection.Selected;
        HashSet<Guid> leftOut =
            [.. scoped.AllowedComponents.Select(c => c.Key).Except(components.Select(c => c.Key))];

        var payload = new
        {
            schemaFingerprint = scoped.SchemaFingerprint,
            siteRootKey = scoped.SiteRootKey.ToString("D"),
            culture = scoped.Culture,
            targetDocumentTypeKey = (scoped.TargetDocumentTypeKey ?? request.TargetDocumentTypeKey).ToString("D"),
            preferredComponentKeys = (request.PreferredComponentKeys ?? [])
                .Where(k => k != Guid.Empty)
                .Select(k => k.ToString("D"))
                .Take(24)
                .ToArray(),
            compositionProperties = scoped.CompositionProperties
                .Take(MaxProperties)
                .Select(p => new
                {
                    propertyTypeKey = p.PropertyTypeKey.ToString("D"),
                    propertyAlias = p.PropertyAlias,
                    propertyName = p.PropertyName,
                    dataTypeKey = p.DataTypeKey.ToString("D"),
                    propertyEditorAlias = p.PropertyEditorAlias,
                    kind = p.Kind,
                    configurationFingerprint = p.ConfigurationFingerprint ?? string.Empty,
                    allowedBlockContentTypeKeys = p.AllowedBlockContentTypeKeys
                        .Where(k => !leftOut.Contains(k))
                        .Select(k => k.ToString("D"))
                        .ToArray(),
                })
                .ToArray(),
            blockEditors = scoped.BlockEditors
                .Take(MaxProperties)
                .Select(e => new
                {
                    dataTypeKey = e.DataTypeKey.ToString("D"),
                    dataTypeName = e.DataTypeName,
                    kind = e.Kind,
                    configurationFingerprint = e.ConfigurationFingerprint ?? string.Empty,
                    minBlocks = e.MinBlocks,
                    maxBlocks = e.MaxBlocks,
                    useSingleBlockMode = e.UseSingleBlockMode,
                    blocks = e.Blocks.Where(b => !leftOut.Contains(b.ContentElementTypeKey)).Select(b => new
                    {
                        contentElementTypeKey = b.ContentElementTypeKey.ToString("D"),
                        contentElementTypeAlias = b.ContentElementTypeAlias ?? string.Empty,
                        settingsElementTypeKey = b.SettingsElementTypeKey?.ToString("D") ?? string.Empty,
                        allowAtRoot = b.AllowAtRoot,
                        allowInAreas = b.AllowInAreas,
                        columnSpanOptions = b.ColumnSpanOptions,
                        columnSpanOptionsUnknown = b.ColumnSpanOptionsUnknown,
                        rowMinSpan = b.RowMinSpan,
                        rowMaxSpan = b.RowMaxSpan,
                        readinessOverall = b.Readiness?.Overall ?? string.Empty,
                        blocksAutomaticComposition = b.Readiness?.BlocksAutomaticComposition ?? false,
                        unresolvedActions = b.Readiness?.RequiredEditorActions ?? Array.Empty<string>(),
                        areas = b.Areas.Take(MaxAreasPerBlock).Select(a => new
                        {
                            areaKey = a.Key.ToString("D"),
                            alias = a.Alias,
                            allowanceKind = a.AllowanceKind,
                            min = a.Min,
                            max = a.Max,
                            allowedElementTypeKeys = a.AllowedElementTypeKeys.Select(k => k.ToString("D")).ToArray(),
                        }).ToArray(),
                    }).ToArray(),
                })
                .ToArray(),
            components = components
                .Select(c => new
                {
                    key = c.Key.ToString("D"),
                    name = c.Name,
                    alias = c.Alias,
                    purpose = c.Purpose.DisplayName,
                    purposeMatch = c.Purpose.MatchStrength,
                    generationReadiness = c.GenerationReadiness,
                    blocksAutomaticComposition = c.Readiness.BlocksAutomaticComposition,
                    requiredEditorActions = c.Readiness.RequiredEditorActions,
                    preferred = preferred?.Contains(c.Key) == true,
                    placements = c.Placement.Select(p => new
                    {
                        dataTypeKey = p.DataTypeKey.ToString("D"),
                        editorKind = p.EditorKind,
                        allowAtRoot = p.AllowAtRoot,
                        allowInAreas = p.AllowInAreas,
                        columnSpanOptions = p.ColumnSpanOptions,
                        settingsElementTypeKey = p.SettingsElementTypeKey?.ToString("D") ?? string.Empty,
                        acceptedAreas = p.AcceptedAreas.Select(a => new
                        {
                            areaKey = a.AreaKey.ToString("D"),
                            areaAlias = a.AreaAlias,
                            acceptance = a.Acceptance,
                            allowanceKind = a.AllowanceKind ?? string.Empty,
                            parentBlockContentTypeKey = a.ParentBlockContentTypeKey.ToString("D"),
                        }).ToArray(),
                    }).ToArray(),
                    mandatoryProperties = c.Properties
                        .Where(p => p.Mandatory)
                        .Select(p => new
                        {
                            key = p.Key.ToString("D"),
                            alias = p.Alias,
                            name = p.Name,
                            // A list that AI writes must not reach the plan as work for an editor.
                            generationClass = p.FilledBy == BlockFieldFiller.Ai ? PropertyGenerationClass.AiGeneratable : p.GenerationClass,
                        })
                        .ToArray(),
                    optionalContent = c.Properties
                        .Where(p => !p.Mandatory && p.GenerationClass != PropertyGenerationClass.Unsupported)
                        .Take(MaxOptionalContentPerComponent)
                        .Select(p => p.Name)
                        .ToArray(),
                })
                .ToArray(),
        };

        string json = JsonSerializer.Serialize(payload, Compact);
        string fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))
            .ToLowerInvariant();
        return (json, fingerprint);
    }

    /// <summary>
    /// Stable catalogue fingerprint fragment for confirmation binding.
    /// Returns empty when the request lacks enough context to build a catalogue.
    /// </summary>
    internal static string FingerprintOrEmpty(PagePlanSubmitRequest request)
    {
        if (request.TargetDocumentTypeKey == Guid.Empty)
            return string.Empty;
        return request.SchemaFingerprint ?? string.Empty;
    }
}
