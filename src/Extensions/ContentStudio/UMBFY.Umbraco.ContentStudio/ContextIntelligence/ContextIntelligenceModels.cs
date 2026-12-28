namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public sealed class ContextIntelligenceRequest
{
    public required Guid SiteRootKey { get; init; }
    public required Guid ContentTypeKey { get; init; }
    public required string Culture { get; init; }
    public required string SchemaFingerprint { get; init; }
    /// <summary>Mapping-set fence; must not reuse <see cref="SchemaFingerprint"/>.</summary>
    public required string SemanticMappingFingerprint { get; init; }
    public required int MappingRevision { get; init; }
    public required IReadOnlyList<string> RequestedRoles { get; init; }
    public string GenerationObjective { get; init; } = GenerationObjectives.ImproveExisting;
    public string? AudienceHint { get; init; }
    public IReadOnlyList<Guid>? ExcludedKnowledgeSourceIds { get; init; }
    public Guid ProviderConnectionId { get; init; }
}

public sealed class ContextIntelligenceBusinessSegment
{
    public required string Label { get; init; }
    public required string Text { get; init; }
}

public sealed class ContextIntelligenceBundle
{
    public required bool Included { get; init; }
    public required IReadOnlyList<ContextIntelligenceBusinessSegment> Segments { get; init; }
    public required ContextIntelligenceManifest Manifest { get; init; }
    public required ContextIntelligenceSelection Selection { get; init; }
    public int TotalChars { get; init; }
}

public sealed class ContextIntelligenceManifest
{
    public Guid ProfileId { get; init; }
    public int ProfileRevision { get; init; }
    public Guid CultureOverrideId { get; init; }
    public int CultureOverrideRevision { get; init; }
    public Guid SiteRootKey { get; init; }
    /// <summary>Explicit generation culture frozen at assemble time (not inferred from knowledge sources).</summary>
    public string Culture { get; init; } = string.Empty;
    public IReadOnlyList<Guid> KnowledgeSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> ManualKnowledgeSourceIds { get; init; } = [];
    public IReadOnlyDictionary<Guid, string> KnowledgeItemFingerprints { get; init; }
        = new Dictionary<Guid, string>();
    public IReadOnlyDictionary<Guid, string> SourceFingerprints { get; init; }
        = new Dictionary<Guid, string>();
    public IReadOnlyDictionary<Guid, int> ManualSourceRevisions { get; init; }
        = new Dictionary<Guid, int>();
    /// <summary>Live Umbraco content version ids for content-backed knowledge sources at freeze time.</summary>
    public IReadOnlyDictionary<Guid, string> ContentVersionIds { get; init; }
        = new Dictionary<Guid, string>();
    public string SchemaFingerprint { get; init; } = string.Empty;
    public string SemanticMappingFingerprint { get; init; } = string.Empty;
    public Guid ContentTypeKey { get; init; }
    public string ContextAssemblyPolicyVersion { get; init; } = ContextIntelligenceConstants.AssemblyPolicyVersion;
    public string GenerationObjective { get; init; } = GenerationObjectives.ImproveExisting;
    public string? AudienceHint { get; init; }
}

public sealed class ContextIntelligenceSelection
{
    public IReadOnlyList<ContextIntelligenceSelectedKnowledge> AvailableKnowledge { get; init; } = [];
    public IReadOnlyList<ContextIntelligenceSelectedKnowledge> SelectedKnowledge { get; init; } = [];
    public IReadOnlyList<ContextIntelligenceSelectedKnowledge> TransmittedKnowledge { get; init; } = [];
    public IReadOnlyList<ContextIntelligenceExcludedSource> ExcludedSources { get; init; } = [];
    public IReadOnlyList<Guid> BudgetExcludedItemIds { get; init; } = [];
    public bool BrandGuidelinesIncluded { get; init; }
    public bool BusinessProfileIncluded { get; init; }
    public bool ApprovedFactsIncluded { get; init; }
    public bool BrandGuidelinesTransmitted { get; init; }
    public bool BusinessProfileTransmitted { get; init; }
    public bool ApprovedFactsTransmitted { get; init; }
    public bool AudienceHintTransmitted { get; init; }
    public IReadOnlyList<Guid> TransmittedManualSourceIds { get; init; } = [];
    public IReadOnlyList<ContextIntelligenceKnowledgeSource> Sources { get; init; } = [];
}

/// <summary>A page or note AI may read, named the way people know it. The name is null when it has none.</summary>
public sealed record ContextIntelligenceKnowledgeSource(Guid Id, string? Name, string Culture);

public sealed class ContextIntelligenceSelectedKnowledge
{
    public required Guid SourceId { get; init; }
    public required Guid ItemId { get; init; }
    public required string SemanticRole { get; init; }
    public required string ContentFingerprint { get; init; }
    public string SourceRevision { get; init; } = string.Empty;
}

public sealed class ContextIntelligenceExcludedSource
{
    public required Guid Id { get; init; }
    public required string Reason { get; init; }
}

public sealed class ContextIntelligencePreflightView
{
    public required bool BusinessContextAvailable { get; init; }
    public required bool BusinessContextRequested { get; init; }
    public Guid? BusinessProfileId { get; init; }
    public string? BusinessProfileDisplayName { get; init; }
    public string? BusinessProfileStatus { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public required bool BrandGuidelinesIncluded { get; init; }
    public required IReadOnlyList<ContextIntelligenceSelectedKnowledge> SelectedKnowledge { get; init; }
    public IReadOnlyList<ContextIntelligenceSelectedKnowledge> TransmittedKnowledge { get; init; } = [];
    public IReadOnlyList<ContextIntelligenceSelectedKnowledge> AvailableKnowledge { get; init; } = [];
    public required IReadOnlyList<ContextIntelligenceExcludedSource> ExcludedSources { get; init; }

    /// <summary>What a person can leave out of this request.</summary>
    public IReadOnlyList<ContextIntelligenceKnowledgeSource> KnowledgeSources { get; init; } = [];
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public required string GenerationObjective { get; init; }
    public string? ProviderId { get; init; }
    public string? ModelId { get; init; }
    public required IReadOnlyList<string> DataTransmissionCategories { get; init; }
    public required bool ConsentRecorded { get; init; }
    public required bool ConsentIncludesBusinessKnowledge { get; init; }
    public required bool RequiresConsentAcknowledgement { get; init; }
    public required int EstimatedContextChars { get; init; }
    public required int EstimatedTokens { get; init; }
    public IReadOnlyList<string> Blockers { get; init; } = [];
}

public sealed class ContextIntelligencePreflightRequest
{
    public Guid SiteRootKey { get; set; }
    public Guid ContentKey { get; set; }
    public string? Culture { get; set; }
    public Guid ProviderConnectionId { get; set; }
    public string? GenerationObjective { get; set; }
    public string? AudienceHint { get; set; }
    public bool IncludeBusinessContext { get; set; }
    public IReadOnlyList<Guid>? ExcludedKnowledgeSourceIds { get; set; }
    public IReadOnlyList<string>? RequestedRoles { get; set; }
}