using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Installation-wide schema catalogue. Contains no content values and is not permission-scoped to a
/// website or culture. M4.2 must consume <see cref="ScopedComponentIntelligenceCatalogue"/> for
/// authorized composition capabilities.
/// </summary>
public sealed record ComponentIntelligenceCatalogue
{
    public required string SchemaFingerprint { get; init; }

    public required DateTimeOffset GeneratedUtc { get; init; }

    public IReadOnlyList<string> Cultures { get; init; } = [];

    public IReadOnlyList<ComponentIntelligenceEntry> DocumentTypes { get; init; } = [];

    public IReadOnlyList<ComponentIntelligenceEntry> ElementTypes { get; init; } = [];

    public IReadOnlyList<BlockEditorIntelligence> BlockEditors { get; init; } = [];

    public required ComponentIntelligenceCoverage Coverage { get; init; }

    /// <summary>
    /// Explicit boundary: this catalogue is global schema metadata only. Site, culture, parent and
    /// property authorization belong on scoped endpoints.
    /// </summary>
    public string ScopeBoundary { get; init; } =
        "installation-wide-schema; not website/culture/permission scoped";
}

/// <summary>Authorized, property-scoped composition capabilities for a website context (M4.2 input).</summary>
public sealed record ScopedComponentIntelligenceCatalogue
{
    public required string SchemaFingerprint { get; init; }

    public required DateTimeOffset GeneratedUtc { get; init; }

    public required Guid SiteRootKey { get; init; }

    public required string Culture { get; init; }

    public Guid? ParentDocumentKey { get; init; }

    public Guid? TargetDocumentTypeKey { get; init; }

    public Guid? TargetPropertyTypeKey { get; init; }

    public IReadOnlyList<AllowedChildDocumentType> AllowedChildDocumentTypes { get; init; } = [];

    public IReadOnlyList<DocumentCompositionProperty> CompositionProperties { get; init; } = [];

    public IReadOnlyList<ComponentIntelligenceEntry> AllowedComponents { get; init; } = [];

    public IReadOnlyList<BlockEditorIntelligence> BlockEditors { get; init; } = [];

    public required ComponentIntelligenceCoverage Coverage { get; init; }
}

public sealed class AllowedChildDocumentType
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }
}

/// <summary>Document Type → Property → Data Type → Allowed Blocks graph edge.</summary>
public sealed class DocumentCompositionProperty
{
    public required Guid DocumentTypeKey { get; init; }

    public required string DocumentTypeAlias { get; init; }

    public required Guid PropertyTypeKey { get; init; }

    public required string PropertyAlias { get; init; }

    public required string PropertyName { get; init; }

    public required Guid DataTypeKey { get; init; }

    public DateTimeOffset? DataTypeUpdatedUtc { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public string? Variations { get; init; }

    public string? ConfigurationFingerprint { get; init; }

    public IReadOnlyList<Guid> AllowedBlockContentTypeKeys { get; init; } = [];
}

public sealed class ComponentIntelligenceCoverage
{
    public required int DocumentTypeCount { get; init; }

    public required int ElementTypeCount { get; init; }

    public required int BlockEditorCount { get; init; }

    public required int ReadyCount { get; init; }

    public required int PartialCount { get; init; }

    public required int NotReadyCount { get; init; }
}

public sealed record ComponentIntelligenceEntry
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }

    public required bool IsElement { get; init; }

    public bool AllowedAsRoot { get; init; }

    public string? Variations { get; init; }

    public string? Icon { get; init; }

    public IReadOnlyList<CompositionRef> Compositions { get; init; } = [];

    public IReadOnlyList<string> AllowedChildAliases { get; init; } = [];

    public IReadOnlyList<ComponentPropertyIntelligence> Properties { get; init; } = [];

    /// <summary>What the block is good for: the choice of a person or of AI, or else what its fields and name suggest.</summary>
    public required ComponentPurposeSuggestion Purpose { get; init; }

    /// <summary>A <see cref="BlockSettingSources"/> value.</summary>
    public string PurposeSetBy { get; init; } = BlockSettingSources.Automatic;

    /// <summary>False when a person decided that AI adds no more blocks of this type.</summary>
    public bool AiMayUse { get; init; } = true;

    /// <summary>For the next change of the block's settings. 0 when everything is automatic.</summary>
    public int SettingsRevision { get; init; }

    /// <summary>Overall readiness shortcut; prefer <see cref="Readiness"/> for dimensions.</summary>
    public required string GenerationReadiness { get; init; }

    public IReadOnlyList<string> ReadinessNotes { get; init; } = [];

    public required ComponentGenerationReadiness Readiness { get; init; }

    /// <summary>Where this element may be placed according to discovered Block Grid/List configurations.</summary>
    public IReadOnlyList<ComponentPlacementConstraint> Placement { get; init; } = [];

    /// <summary>Bounded nested Block Grid/List and settings dependencies.</summary>
    public IReadOnlyList<ComponentDependencyNode> Dependencies { get; init; } = [];
}

public sealed record ComponentPropertyIntelligence
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }

    public required Guid DataTypeKey { get; init; }

    public DateTimeOffset? DataTypeUpdatedUtc { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public required bool Supported { get; init; }

    public string? UnsupportedReason { get; init; }

    public bool Mandatory { get; init; }

    public string? ValidationRegExp { get; init; }

    public string? Variations { get; init; }

    public PropertyEditorConstraints? Constraints { get; init; }

    /// <summary>Fingerprint of the linked Block Grid/List configuration when applicable.</summary>
    public string? ConfigurationFingerprint { get; init; }

    public required string GenerationClass { get; init; }

    public string? GenerationClassReason { get; init; }

    /// <summary>For a field of a block: who fills it when AI writes the block. See <see cref="BlockFieldFiller"/>.</summary>
    public string? FilledBy { get; init; }

    /// <summary>For a field of a block: what a person can choose, with the automatic behaviour first. Empty when there is no choice.</summary>
    public IReadOnlyList<string> Uses { get; init; } = [];

    /// <summary>What a person chose from <see cref="Uses"/>, or null for the automatic behaviour.</summary>
    public string? Use { get; init; }

    /// <summary>The field's help text in Umbraco.</summary>
    public string? HelpText { get; init; }

    /// <summary>What a person wants AI to know about this field, instead of the help text.</summary>
    public string? Note { get; init; }

    /// <summary>True only when a concrete default value is discoverable from schema/config.</summary>
    public bool HasDefaultValueHint { get; init; }

    /// <summary>True when capability is known but a concrete value is not yet resolved.</summary>
    public bool ValueResolved { get; init; }
}

public sealed record ComponentPurposeSuggestion
{
    public required string PurposeId { get; init; }

    public required string DisplayName { get; init; }

    public required string Explanation { get; init; }

    /// <summary>
    /// Deterministic internal score (0–1). Prefer <see cref="MatchStrength"/> for UI; do not show as %.
    /// </summary>
    public required double Confidence { get; init; }

    /// <summary><see cref="PurposeMatchStrength"/> category for UI and M4.2 ranking.</summary>
    public required string MatchStrength { get; init; }

    public IReadOnlyList<string> AlternatePurposeIds { get; init; } = [];

    public IReadOnlyList<string> Evidence { get; init; } = [];
}

public sealed record ComponentPlacementConstraint
{
    public required Guid DataTypeKey { get; init; }

    public required string DataTypeName { get; init; }

    public required string EditorKind { get; init; }

    public string? ConfigurationFingerprint { get; init; }

    public bool? AllowAtRoot { get; init; }

    public bool? AllowInAreas { get; init; }

    /// <summary>
    /// Parent area aliases that accept this element (allowed only). Prefer
    /// <see cref="AcceptedAreas"/> which retains area keys and acceptance kind.
    /// </summary>
    public IReadOnlyList<string> AreaAliases { get; init; } = [];

    public IReadOnlyList<ComponentAreaAcceptance> AcceptedAreas { get; init; } = [];

    public int? GridColumns { get; init; }

    public int? MinBlocks { get; init; }

    public int? MaxBlocks { get; init; }

    public int? ColumnSpan { get; init; }

    public int? RowSpan { get; init; }

    public int? MinColumnSpan { get; init; }

    public int? MaxColumnSpan { get; init; }

    public IReadOnlyList<int> ColumnSpanOptions { get; init; } = [];

    public int? RowMinSpan { get; init; }

    public int? RowMaxSpan { get; init; }

    public int? AreaGridColumns { get; init; }

    /// <summary>Registration-specific readiness for this Data Type placement.</summary>
    public ComponentGenerationReadiness? Readiness { get; init; }

    /// <summary>Settings element used for this registration's readiness evaluation.</summary>
    public Guid? SettingsElementTypeKey { get; init; }
}

public sealed class ComponentAreaAcceptance
{
    public required Guid AreaKey { get; init; }

    public required string AreaAlias { get; init; }

    public required Guid ParentBlockContentTypeKey { get; init; }

    public string? ParentBlockContentTypeAlias { get; init; }

    public required Guid DataTypeKey { get; init; }

    /// <summary><see cref="AreaAcceptanceKind"/> value.</summary>
    public required string Acceptance { get; init; }

    public string? AllowanceKind { get; init; }
}

public static class AreaAcceptanceKind
{
    public const string Allowed = "allowed";
    public const string Prohibited = "prohibited";
    public const string Unknown = "unknown";
}

public sealed class BlockEditorIntelligence
{
    public required Guid DataTypeKey { get; init; }

    public required string DataTypeName { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public string? ConfigurationFingerprint { get; init; }

    public int? GridColumns { get; init; }

    public int? MinBlocks { get; init; }

    public int? MaxBlocks { get; init; }

    public bool? UseInlineEditor { get; init; }

    public bool? UseSingleBlockMode { get; init; }

    public IReadOnlyList<BlockTypeIntelligence> Blocks { get; init; } = [];
}

public sealed class BlockTypeIntelligence
{
    public required Guid ContentElementTypeKey { get; init; }

    public string? ContentElementTypeAlias { get; init; }

    public Guid? SettingsElementTypeKey { get; init; }

    public string? SettingsElementTypeAlias { get; init; }

    public string? Label { get; init; }

    public bool? AllowAtRoot { get; init; }

    public bool? AllowInAreas { get; init; }

    public int? ColumnSpan { get; init; }

    public int? RowSpan { get; init; }

    public int? MinColumnSpan { get; init; }

    public int? MaxColumnSpan { get; init; }

    public IReadOnlyList<int> ColumnSpanOptions { get; init; } = [];

    /// <summary>True when column-span options could not be fully interpreted.</summary>
    public bool ColumnSpanOptionsUnknown { get; init; }

    public int? RowMinSpan { get; init; }

    public int? RowMaxSpan { get; init; }

    public int? AreaGridColumns { get; init; }

    public IReadOnlyList<BlockAreaCapability> Areas { get; init; } = [];

    public ComponentPurposeSuggestion? SuggestedPurpose { get; init; }

    /// <summary>Readiness for this exact Block Grid/List registration (Data Type + settings).</summary>
    public ComponentGenerationReadiness? Readiness { get; init; }
}

public sealed record ComponentGenerationReadiness
{
    public required string Overall { get; init; }

    public required string TextGeneration { get; init; }

    public required string MandatoryProperties { get; init; }

    public required string Settings { get; init; }

    public required string References { get; init; }

    public required string NestedComposition { get; init; }

    public required string ValidationConstraints { get; init; }

    public required string PlacementCompatibility { get; init; }

    public bool BlocksAutomaticComposition { get; init; }

    public IReadOnlyList<string> Reasons { get; init; } = [];

    public IReadOnlyList<string> RequiredEditorActions { get; init; } = [];
}

public sealed class ComponentDependencyNode
{
    public required Guid ContentTypeKey { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }

    /// <summary>content | settings | nested-editor</summary>
    public required string RelationKind { get; init; }

    public Guid? ViaPropertyTypeKey { get; init; }

    public string? ViaPropertyAlias { get; init; }

    public Guid? ViaDataTypeKey { get; init; }

    public required int Depth { get; init; }

    public bool CycleDetected { get; init; }

    public bool Truncated { get; init; }
}

public sealed class ScopedComponentIntelligenceRequest
{
    public required Guid SiteRootKey { get; init; }

    public required string Culture { get; init; }

    public Guid? ParentDocumentKey { get; init; }

    public Guid? TargetDocumentTypeKey { get; init; }

    public Guid? TargetPropertyTypeKey { get; init; }
}
