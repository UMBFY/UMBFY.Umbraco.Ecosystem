using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

public sealed class ComponentIntelligenceCatalogue
{
    public required string SchemaFingerprint { get; init; }

    public required DateTimeOffset GeneratedUtc { get; init; }

    public IReadOnlyList<string> Cultures { get; init; } = [];

    public IReadOnlyList<ComponentIntelligenceEntry> DocumentTypes { get; init; } = [];

    public IReadOnlyList<ComponentIntelligenceEntry> ElementTypes { get; init; } = [];

    public IReadOnlyList<BlockEditorIntelligence> BlockEditors { get; init; } = [];

    public required ComponentIntelligenceCoverage Coverage { get; init; }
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

public sealed class ComponentIntelligenceEntry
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

    public required ComponentPurposeSuggestion Purpose { get; init; }

    public required string GenerationReadiness { get; init; }

    public IReadOnlyList<string> ReadinessNotes { get; init; } = [];

    /// <summary>Where this element may be placed according to discovered Block Grid/List configurations.</summary>
    public IReadOnlyList<ComponentPlacementConstraint> Placement { get; init; } = [];
}

public sealed class ComponentPropertyIntelligence
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public required bool Supported { get; init; }

    public string? UnsupportedReason { get; init; }

    public bool Mandatory { get; init; }

    public string? ValidationRegExp { get; init; }

    public string? Variations { get; init; }

    public PropertyEditorConstraints? Constraints { get; init; }

    public required string GenerationClass { get; init; }

    public string? GenerationClassReason { get; init; }

    public bool HasDefaultValueHint { get; init; }
}

public sealed class ComponentPurposeSuggestion
{
    public required string PurposeId { get; init; }

    public required string DisplayName { get; init; }

    public required string Explanation { get; init; }

    /// <summary>0–1 confidence from deterministic heuristics (not ML).</summary>
    public required double Confidence { get; init; }

    public IReadOnlyList<string> AlternatePurposeIds { get; init; } = [];
}

public sealed class ComponentPlacementConstraint
{
    public required Guid DataTypeKey { get; init; }

    public required string DataTypeName { get; init; }

    public required string EditorKind { get; init; }

    public bool? AllowAtRoot { get; init; }

    public bool? AllowInAreas { get; init; }

    /// <summary>Parent area aliases that accept this element (reverse index). Not the element's own nested areas.</summary>
    public IReadOnlyList<string> AreaAliases { get; init; } = [];

    public int? GridColumns { get; init; }

    public int? MinBlocks { get; init; }

    public int? MaxBlocks { get; init; }
}

public sealed class BlockEditorIntelligence
{
    public required Guid DataTypeKey { get; init; }

    public required string DataTypeName { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public int? GridColumns { get; init; }

    public int? MinBlocks { get; init; }

    public int? MaxBlocks { get; init; }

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

    public IReadOnlyList<BlockAreaCapability> Areas { get; init; } = [];

    public ComponentPurposeSuggestion? SuggestedPurpose { get; init; }
}
