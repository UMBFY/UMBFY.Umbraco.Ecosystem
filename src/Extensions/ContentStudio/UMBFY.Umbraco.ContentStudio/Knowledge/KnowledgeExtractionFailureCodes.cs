namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Controlled failure codes for knowledge extraction. Never put raw extracted text, raw property values,
/// or arbitrary exception messages that may contain content into user-facing or persisted failure fields.
/// </summary>
public static class KnowledgeExtractionFailureCodes
{
    public const string AuthorizationUnavailable = "authorization_unavailable";
    public const string RequesterUnavailable = "requester_unavailable";
    public const string ProfileArchived = "profile_archived";
    public const string ProfileMissing = "profile_missing";
    public const string WebsiteUnassigned = "website_unassigned";
    public const string WebsiteRootInvalid = "website_root_invalid";
    public const string BrowseDenied = "browse_denied";
    public const string CultureUnauthorized = "culture_unauthorized";
    public const string SourceMissing = "source_missing";
    public const string SourceRevisionConflict = "source_revision_conflict";
    public const string ContentMissing = "content_missing";
    public const string ContentInaccessible = "content_inaccessible";
    public const string ContentUnpublished = "content_unpublished";
    public const string ContentMoved = "content_moved";
    public const string LeaseLost = "lease_lost";
    public const string Cancelled = "cancelled";
    public const string ExtractionFailed = "extraction_failed";
    public const string WorkerFailed = "worker_failed";
    public const string AllSourcesFailed = "all_sources_failed";

    public static string UserMessage(string code) => code switch
    {
        AuthorizationUnavailable => "Authorization could not be established for knowledge extraction.",
        RequesterUnavailable => "The requesting user is no longer available for knowledge extraction.",
        ProfileArchived => "The business profile is archived.",
        ProfileMissing => "The business profile was not found.",
        WebsiteUnassigned => "The website is no longer assigned to this business profile.",
        WebsiteRootInvalid => "The website root is invalid.",
        BrowseDenied => "Browse permission is required for knowledge extraction.",
        CultureUnauthorized => "The selected culture is not authorized for extraction.",
        SourceMissing => "The knowledge source is no longer registered.",
        SourceRevisionConflict => "The knowledge source changed during extraction.",
        ContentMissing => "Content was not found.",
        ContentInaccessible => "Content is inaccessible.",
        ContentUnpublished => "Unpublished draft content was not explicitly authorized for extraction.",
        ContentMoved => "Content is no longer under the assigned website root.",
        LeaseLost => "The extraction lease was lost.",
        Cancelled => "Extraction was cancelled.",
        ExtractionFailed => "Extraction failed for this source.",
        WorkerFailed => "The extraction worker failed.",
        AllSourcesFailed => "All sources failed extraction.",
        _ => "Knowledge extraction failed.",
    };
}
