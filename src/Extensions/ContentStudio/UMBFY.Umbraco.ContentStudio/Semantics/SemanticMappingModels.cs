namespace UMBFY.Umbraco.ContentStudio.Semantics;

public sealed class SemanticMappingWriteRequest
{
    public Guid SiteRootKey { get; set; }

    public required string ScopeKind { get; set; }

    public Guid ContentTypeKey { get; set; }

    public string? ContentTypeAlias { get; set; }

    public string? Culture { get; set; }

    public required string Role { get; set; }

    /// <summary><c>Property</c> or <c>None</c> (explicitNone).</summary>
    public required string Disposition { get; set; }

    public Guid? PropertyTypeKey { get; set; }

    public string? PropertyAlias { get; set; }

    /// <summary>Required on update/delete/reconfirm.</summary>
    public int? ExpectedRevision { get; set; }

    /// <summary>Set by the AI job only; a request from outside cannot set it.</summary>
    internal bool ChosenByAi { get; set; }
}

public sealed class SemanticMappingView
{
    public required Guid Id { get; init; }

    public required Guid SiteRootKey { get; init; }

    public required string ScopeKind { get; init; }

    public required Guid ContentTypeKey { get; init; }

    public required string ContentTypeAlias { get; init; }

    public required string Culture { get; init; }

    public required string Role { get; init; }

    public required string Disposition { get; init; }

    public Guid? PropertyTypeKey { get; init; }

    public string? PropertyAlias { get; init; }

    public required string Source { get; init; }

    public required string BindingFingerprint { get; init; }

    public required string Status { get; init; }

    public required int Revision { get; init; }

    public required string Confidence { get; init; }

    public string? Reason { get; init; }

    public bool IsWriteEligible { get; init; }

    /// <summary>The mapping is stored on a composition of this type, so <see cref="Id"/> is the composition's row.</summary>
    public bool IsInherited { get; init; }
}

public sealed class SemanticEffectiveMappingsResponse
{
    public required Guid SiteRootKey { get; init; }

    public required Guid ContentTypeKey { get; init; }

    public required string ContentTypeAlias { get; init; }

    public string? Culture { get; init; }

    public required IReadOnlyList<SemanticMappingView> Mappings { get; init; }

    public required int DriftCount { get; init; }
}

public sealed class SemanticSuggestionView
{
    public required string Role { get; init; }

    public required string PropertyAlias { get; init; }

    public required string Reason { get; init; }

    /// <summary>Legacy field: maps to suggestion strength category (never a percentage).</summary>
    public required string Confidence { get; init; }

    /// <summary>Deterministic strength: strong | moderate | weak | ambiguous.</summary>
    public string Strength { get; init; } = "moderate";

    public string? PropertyName { get; init; }

    public string? PropertyEditorAlias { get; init; }

    public string? EditorKind { get; init; }

    public bool GenerationWriteCompatible { get; init; } = true;

    /// <summary>Ranked alternatives for the same role when more than one property matches.</summary>
    public IReadOnlyList<SemanticSuggestionAlternativeView> Alternatives { get; init; } =
        Array.Empty<SemanticSuggestionAlternativeView>();

    /// <summary>True when an explicit or None decision already exists for this role in the requested scope.</summary>
    public bool AlreadyDecided { get; init; }
}

public sealed class SemanticSuggestionAlternativeView
{
    public required string PropertyAlias { get; init; }

    public string? PropertyName { get; init; }

    public required string Strength { get; init; }

    public required string Reason { get; init; }

    public string? PropertyEditorAlias { get; init; }

    public string? EditorKind { get; init; }

    public bool GenerationWriteCompatible { get; init; }
}

public sealed class SemanticBulkPromoteRequest
{
    /// <summary>
    /// When set, every item must target this content type (guards stale bulk payloads after type switch).
    /// </summary>
    public Guid? ExpectedContentTypeKey { get; init; }

    public required IReadOnlyList<SemanticMappingWriteRequest> Items { get; init; }
}

public sealed class SemanticBulkPromoteResult
{
    public required IReadOnlyList<SemanticMappingView> Created { get; init; }

    public required IReadOnlyList<SemanticBulkPromoteSkip> Skipped { get; init; }

    public required IReadOnlyList<SemanticBulkPromoteFailure> Failures { get; init; }
}

public sealed class SemanticBulkPromoteSkip
{
    public required string Role { get; init; }

    public required string Reason { get; init; }
}

public sealed class SemanticBulkPromoteFailure
{
    public required string Role { get; init; }

    public required string Message { get; init; }
}

public sealed class SemanticGuidanceWriteRequest
{
    public Guid SiteRootKey { get; set; }

    public required string ScopeKind { get; set; }

    public Guid ContentTypeKey { get; set; }

    public string? ContentTypeAlias { get; set; }

    public string? Culture { get; set; }

    /// <summary>Empty for type-level purpose; otherwise a role id.</summary>
    public string Role { get; set; } = string.Empty;

    public required string GuidanceText { get; set; }

    public int? MaxLength { get; set; }

    public int? ExpectedRevision { get; set; }
}

public sealed class SemanticGuidanceView
{
    public required Guid Id { get; init; }

    public required Guid SiteRootKey { get; init; }

    public required string ScopeKind { get; init; }

    public required Guid ContentTypeKey { get; init; }

    public required string ContentTypeAlias { get; init; }

    public required string Culture { get; init; }

    public required string Role { get; init; }

    public required string GuidanceText { get; init; }

    public int? MaxLength { get; init; }

    public required int Revision { get; init; }
}

public sealed class SemanticMappingExportDocument
{
    public required string SchemaVersion { get; init; }

    public required DateTimeOffset ExportedUtc { get; init; }

    public required IReadOnlyList<SemanticMappingExportRow> Mappings { get; init; }

    public required IReadOnlyList<SemanticGuidanceExportRow> Guidance { get; init; }
}

public sealed record SemanticMappingExportRow
{
    public required Guid SiteRootKey { get; init; }

    public required string ScopeKind { get; init; }

    public required Guid ContentTypeKey { get; init; }

    public required string ContentTypeAlias { get; init; }

    public required string Culture { get; init; }

    public required string Role { get; init; }

    public required string Disposition { get; init; }

    public Guid? PropertyTypeKey { get; init; }

    public string? PropertyAlias { get; init; }

    public required string Source { get; init; }
}

public sealed record SemanticGuidanceExportRow
{
    public required Guid SiteRootKey { get; init; }

    public required string ScopeKind { get; init; }

    public required Guid ContentTypeKey { get; init; }

    public required string ContentTypeAlias { get; init; }

    public required string Culture { get; init; }

    public required string Role { get; init; }

    public required string GuidanceText { get; init; }

    public int? MaxLength { get; init; }
}

public sealed class SemanticImportPreviewResult
{
    public required int AcceptedCount { get; init; }

    public required int RejectedCount { get; init; }

    public required IReadOnlyList<string> Issues { get; init; }

    public required IReadOnlyList<SemanticMappingExportRow> AcceptedMappings { get; init; }

    public required IReadOnlyList<SemanticGuidanceExportRow> AcceptedGuidance { get; init; }
}

public sealed class SemanticImportApplyResult
{
    public required int CreatedMappings { get; init; }

    public required int CreatedGuidance { get; init; }

    public required IReadOnlyList<string> Issues { get; init; }
}

public sealed class SemanticMappingConcurrencyException : Exception
{
    public SemanticMappingConcurrencyException(string message)
        : base(message)
    {
    }
}

public sealed class SemanticMappingValidationException : Exception
{
    public SemanticMappingValidationException(string message)
        : base(message)
    {
    }
}
