namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public static class BusinessProfileStatus
{
    public const string Draft = "Draft";

    /// <summary>Eligible for website assignment and future AI context resolution.</summary>
    public const string Active = "Active";

    public const string Archived = "Archived";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Draft,
        Active,
        Archived,
    };

    /// <summary>Only Active profiles may be used for generation context (M3.9.5+).</summary>
    public static bool IsEligibleForAiContext(string? status) =>
        string.Equals(status, Active, StringComparison.Ordinal);
}

public static class KnowledgeSourceKind
{
    public const string ContentNode = "ContentNode";
    public const string Manual = "Manual";
    public const string SeoMetadata = "SeoMetadata";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        ContentNode,
        Manual,
        SeoMetadata,
    };
}

public static class KnowledgeSourceStatus
{
    public const string Registered = "Registered";
    public const string Extracting = "Extracting";
    public const string Extracted = "Extracted";
    public const string Stale = "Stale";
    public const string PartiallyExtracted = "PartiallyExtracted";
    public const string Inaccessible = "Inaccessible";
    public const string Missing = "Missing";
    public const string Failed = "Failed";
    public const string Invalidated = "Invalidated";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Registered,
        Extracting,
        Extracted,
        Stale,
        PartiallyExtracted,
        Inaccessible,
        Missing,
        Failed,
        Invalidated,
    };
}

public static class BusinessAuditAction
{
    public const string ProfileCreate = "profile-create";
    public const string ProfileUpdate = "profile-update";
    public const string ProfileArchive = "profile-archive";
    public const string BrandUpdate = "brand-update";
    public const string AssignmentSet = "assignment-set";
    public const string AssignmentClear = "assignment-clear";
    public const string CultureUpsert = "culture-upsert";
    public const string CultureDelete = "culture-delete";
    public const string KnowledgeRegister = "knowledge-register";
    public const string KnowledgeUpdate = "knowledge-update";
    public const string KnowledgeDelete = "knowledge-delete";
    public const string KnowledgeExtract = "knowledge-extract";
    public const string KnowledgeReextract = "knowledge-reextract";
    public const string KnowledgeItemsDelete = "knowledge-items-delete";
}

public static class BusinessAuditEntityKind
{
    public const string Profile = "profile";
    public const string Brand = "brand";
    public const string Assignment = "assignment";
    public const string CultureOverride = "culture-override";
    public const string KnowledgeSource = "knowledge-source";
}

public sealed class BusinessProfileView
{
    public required Guid Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Status { get; init; }
    public required BusinessDocument Business { get; init; }
    public required BrandDocument Brand { get; init; }
    public required int Revision { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required Guid CreatedBy { get; init; }
    public required DateTime UpdatedUtc { get; init; }
    public required Guid UpdatedBy { get; init; }
    public IReadOnlyList<BusinessSiteAssignmentView> Assignments { get; init; } = [];
}

public sealed class BusinessSiteAssignmentView
{
    public required Guid Id { get; init; }
    public required Guid ProfileId { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required int Revision { get; init; }
    public required DateTime UpdatedUtc { get; init; }
    public required Guid UpdatedBy { get; init; }
}

public sealed class BusinessCultureOverrideView
{
    public required Guid Id { get; init; }
    public required Guid ProfileId { get; init; }
    public required string Culture { get; init; }
    public BusinessDocument? Business { get; init; }
    public BrandDocument? Brand { get; init; }
    public required BusinessDocument EffectiveBusiness { get; init; }
    public required BrandDocument EffectiveBrand { get; init; }
    public required int Revision { get; init; }
    public required DateTime UpdatedUtc { get; init; }
    public required Guid UpdatedBy { get; init; }
}

public sealed class KnowledgeSourceView
{
    public required Guid Id { get; init; }
    public required Guid ProfileId { get; init; }
    public required string SourceKind { get; init; }
    public Guid? ContentKey { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public string? DisplayLabel { get; init; }
    public string? ManualText { get; init; }
    public string? SourceRevision { get; init; }
    public DateTime? ExtractedUtc { get; init; }
    public string? ContentFingerprint { get; init; }
    public string? LastError { get; init; }
    public int ItemCount { get; init; }
    public required string Status { get; init; }
    public required int Revision { get; init; }
    public required DateTime UpdatedUtc { get; init; }
    public required Guid UpdatedBy { get; init; }

    /// <summary>
    /// False when a content-backed source's node is missing, unbrowsable, moved off the website root,
    /// or culture-restricted — restricted details (content key / manual text) are omitted.
    /// </summary>
    public bool ContentAccessible { get; init; } = true;
}

public sealed class BusinessProfileCapabilitiesView
{
    public bool CanManageBusinessProfiles { get; init; }
    public bool CanManageBrandGuidelines { get; init; }
    public bool CanManageKnowledgeSources { get; init; }
    public bool CanRunBusinessDiscovery { get; init; }
    public bool CanReviewBusinessSuggestions { get; init; }
}

public sealed class BusinessProfileCreateRequest
{
    public required string DisplayName { get; init; }
    public string? Status { get; init; }
    public BusinessDocument? Business { get; init; }
    public BrandDocument? Brand { get; init; }
}

public sealed class BusinessProfileUpdateRequest
{
    public required string DisplayName { get; init; }
    public required string Status { get; init; }
    public BusinessDocument? Business { get; init; }
    public required int ExpectedRevision { get; init; }
}

public sealed class BrandDocumentUpdateRequest
{
    public required BrandDocument Brand { get; init; }
    public required int ExpectedRevision { get; init; }
}

public sealed class BusinessSiteAssignmentRequest
{
    public required Guid SiteRootKey { get; init; }

    /// <summary>
    /// Required when the destination website already has an assignment. Must match that row's revision
    /// (optimistic concurrency for replace).
    /// </summary>
    public int? ExpectedExistingAssignmentRevision { get; init; }
}

public sealed class BusinessCultureOverrideWriteRequest
{
    public required string Culture { get; init; }
    public BusinessDocument? Business { get; init; }
    public BrandDocument? Brand { get; init; }
    public int? ExpectedRevision { get; init; }
}

public sealed class KnowledgeSourceWriteRequest
{
    public required string SourceKind { get; init; }
    public Guid? ContentKey { get; init; }
    public required Guid SiteRootKey { get; init; }
    public string? Culture { get; init; }
    public string? DisplayLabel { get; init; }
    public string? ManualText { get; init; }
    public string? SourceRevision { get; init; }
    public int? ExpectedRevision { get; init; }
}

public class BusinessProfileServiceException : Exception
{
    public BusinessProfileServiceException(string message) : base(message)
    {
    }
}

public sealed class BusinessProfileValidationException : BusinessProfileServiceException
{
    public BusinessProfileValidationException(string message) : base(message)
    {
    }
}

public sealed class BusinessProfileNotFoundException : BusinessProfileServiceException
{
    public BusinessProfileNotFoundException(string message) : base(message)
    {
    }
}

public sealed class BusinessProfileConcurrencyException : BusinessProfileServiceException
{
    public BusinessProfileConcurrencyException(string message) : base(message)
    {
    }
}

public sealed class BusinessProfileForbiddenException : BusinessProfileServiceException
{
    public BusinessProfileForbiddenException(string message) : base(message)
    {
    }
}
