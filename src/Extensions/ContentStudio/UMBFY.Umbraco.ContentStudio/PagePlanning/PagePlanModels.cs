namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

public static class PagePlanJobTypes
{
    public const string PagePlan = "page-plan";

    /// <summary>Writes the text of an approved plan's sections. Shares the page-plan job envelope and its guards.</summary>
    public const string PageContent = "page-content";

    /// <summary>Translates the texts of one page into another language.</summary>
    public const string Translation = "translation";

    /// <summary>Improves the texts of one page, including those in its blocks. Reviewed and saved like a translation.</summary>
    public const string PageText = "page-text";

    /// <summary>Makes one picture for a written page.</summary>
    public const string Picture = "picture";

    /// <summary>Finds out what the fields of page types are for. Changes no content.</summary>
    public const string FieldMapping = "field-mapping";
}

/// <summary>Lifecycle of a page plan proposal (M4.2). Approval does not write content.</summary>
public static class PagePlanLifecycleStates
{
    public const string Requested = "requested";
    public const string Generating = "generating";
    public const string ReadyForReview = "ready-for-review";
    public const string RequiresInput = "requires-input";
    public const string Invalid = "invalid";
    public const string Stale = "stale";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";
    public const string Approved = "approved";
}

public static class PagePlanIntentKinds
{
    public const string NewPage = "new-page";
    public const string ImproveExisting = "improve-existing";
}

public static class PagePlanSectionActions
{
    public const string ProposeNew = "propose-new";
    public const string Preserve = "preserve";
    public const string Improve = "improve";
    public const string Reorder = "reorder";
    public const string RecommendRemoval = "recommend-removal";
}

public sealed class PagePlanSubmitRequest
{
    public Guid SiteRootKey { get; set; }
    public string? Culture { get; set; }
    public string IntentKind { get; set; } = PagePlanIntentKinds.NewPage;
    public string? PageName { get; set; }
    public string? PageObjective { get; set; }
    public string? TargetAudience { get; set; }
    public string? Brief { get; set; }
    public Guid? ParentDocumentKey { get; set; }
    public Guid? ExistingDocumentKey { get; set; }
    public Guid? ReferenceDocumentKey { get; set; }
    public Guid TargetDocumentTypeKey { get; set; }
    public Guid? TargetPropertyTypeKey { get; set; }
    public IReadOnlyList<Guid>? PreferredComponentKeys { get; set; }
    public Guid ProviderConnectionId { get; set; }
    public string? ProviderId { get; set; }
    public string? ModelId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? SchemaFingerprint { get; set; }
    public bool IncludeBusinessContext { get; set; }
    public string? ConfirmationBound { get; set; }
}

public sealed record PagePlanDocument
{
    public required string LifecycleState { get; init; }
    public required string SchemaFingerprint { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public required string IntentKind { get; init; }
    public string PageName { get; init; } = string.Empty;
    public string PageObjective { get; init; } = string.Empty;
    public string TargetAudience { get; init; } = string.Empty;
    public string SeoIntent { get; init; } = string.Empty;
    public Guid TargetDocumentTypeKey { get; init; }
    public Guid? TargetPropertyTypeKey { get; init; }
    public Guid? TargetDataTypeKey { get; init; }
    public Guid? ParentDocumentKey { get; init; }
    public Guid? ExistingDocumentKey { get; init; }
    public Guid? ReferenceDocumentKey { get; init; }
    public bool ExecutableComposition { get; init; }
    public IReadOnlyList<PagePlanSection> Sections { get; init; } = [];
    public IReadOnlyList<string> ValidationWarnings { get; init; } = [];
    public IReadOnlyList<string> UnresolvedRequirements { get; init; } = [];
}

public sealed record PagePlanSection
{
    public required string ClientTempId { get; init; }
    public required int SortOrder { get; init; }
    public required string Purpose { get; init; }
    public required Guid ContentElementTypeKey { get; init; }
    public string ContentElementTypeName { get; init; } = string.Empty;
    public string ContentElementTypeAlias { get; init; } = string.Empty;
    public Guid? TargetPropertyTypeKey { get; init; }
    public Guid? TargetDataTypeKey { get; init; }
    public string PlacementKind { get; init; } = "root";
    public Guid? AreaKey { get; init; }
    public string? ParentClientTempId { get; init; }
    public int? ColumnSpan { get; init; }
    public int? RowSpan { get; init; }
    public Guid? SettingsElementTypeKey { get; init; }
    public string Action { get; init; } = PagePlanSectionActions.ProposeNew;
    public string SelectionRationale { get; init; } = string.Empty;
    public IReadOnlyList<string> RequiredSettings { get; init; } = [];
    public IReadOnlyList<string> RequiredReferences { get; init; } = [];
    public IReadOnlyList<string> UnresolvedRequirements { get; init; } = [];
}

public sealed class PagePlanValidationResult
{
    public required bool Accepted { get; init; }
    public required PagePlanDocument? Plan { get; init; }
    public required IReadOnlyList<string> Errors { get; init; }
    public required bool ExecutableComposition { get; init; }
    public required bool Retryable { get; init; }
}

public sealed class PagePlanView
{
    public required Guid JobId { get; init; }
    public required Guid ProposalId { get; init; }
    public required int ProposalRevision { get; init; }
    public required string JobState { get; init; }
    public required PagePlanDocument? Plan { get; init; }
    public string? FailureKind { get; init; }
    public string? FailureMessage { get; init; }
}

public sealed class PagePlanEditRequest
{
    public Guid ProposalId { get; set; }
    public int ExpectedRevision { get; set; }
    public IReadOnlyList<PagePlanSection> Sections { get; set; } = [];
}

public sealed class PagePlanEstimateRequest
{
    public string? PageName { get; set; }
    public Guid? ReferenceDocumentKey { get; set; }
    public string? SchemaFingerprint { get; set; }
    public Guid SiteRootKey { get; set; }
    public string? Culture { get; set; }
    public string IntentKind { get; set; } = PagePlanIntentKinds.NewPage;
    public Guid? ParentDocumentKey { get; set; }
    public Guid? ExistingDocumentKey { get; set; }
    public Guid TargetDocumentTypeKey { get; set; }
    public Guid? TargetPropertyTypeKey { get; set; }
    public Guid ProviderConnectionId { get; set; }
    public string? ProviderId { get; set; }
    public string? ModelId { get; set; }
    public bool IncludeBusinessContext { get; set; }
    public string? Brief { get; set; }
    public string? PageObjective { get; set; }
    public string? TargetAudience { get; set; }
    public IReadOnlyList<Guid>? PreferredComponentKeys { get; set; }
}

public sealed class PagePlanCapabilitiesView
{
    public required bool ImproveExistingEnabled { get; init; }
    public required string ImproveExistingStatus { get; init; }
    public required string ImproveExistingMessage { get; init; }
}

public class PagePlanningException : Exception
{
    public PagePlanningException(string message) : base(message)
    {
    }
}

public sealed class PagePlanningValidationException : PagePlanningException
{
    public PagePlanningValidationException(string message) : base(message)
    {
    }
}

public sealed class PagePlanningForbiddenException : PagePlanningException
{
    public PagePlanningForbiddenException(string message) : base(message)
    {
    }
}

public sealed class PagePlanningNotFoundException : PagePlanningException
{
    public PagePlanningNotFoundException()
        : base("Page plan was not found.")
    {
    }
}

public sealed class PagePlanningConcurrencyException : PagePlanningException
{
    public PagePlanningConcurrencyException(string message) : base(message)
    {
    }
}

/// <summary>M4.2 defers existing-page block discovery; keep the mode explicitly disabled.</summary>
public static class PagePlanImproveExistingPolicy
{
    // Property (not const) so call sites remain reachable for M4.3 enablement.
    public static bool Enabled => false;

    public const string Status = "deferred-m4.3";
    public const string Message =
        "Improve-existing page planning is deferred until authored block discovery ships (M4.3+). Use new-page planning in M4.2.";
}

/// <summary>
/// Intentionally unsupported composition constraints in M4.2. Plans that hit these remain
/// non-executable (<see cref="PagePlanDocument.ExecutableComposition"/> = false) until M4.3+.
/// </summary>
public static class PagePlanUnsupportedCompositionConstraints
{
    public const string ImproveExistingDiscovery =
        "Authored block discovery for improve-existing is deferred; Preserve/Improve/Reorder/RecommendRemoval actions are rejected.";

    public const string UnknownColumnSpanOptions =
        "Registrations with unknown column-span options cannot become executable plans.";

    public const string UnknownAreaAllowance =
        "Areas with unknown allowance kinds cannot become executable plans.";

    public const string RequiredSettingsContent =
        "Settings element content authoring is not performed in M4.2; required settings block automatic composition.";

    public const string MandatoryPropertyValues =
        "Mandatory property value authoring is not performed in M4.2; mandatory properties remain unresolved requirements.";

    public const string BlockGridWrites =
        "M4.2 never writes Block Grid JSON, creates pages, or publishes content.";
}
