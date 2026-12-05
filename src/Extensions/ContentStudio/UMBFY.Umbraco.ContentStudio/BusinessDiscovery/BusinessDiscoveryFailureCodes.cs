namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

/// <summary>
/// Controlled failure codes for business discovery. Never persist raw prompts, provider output, or exception text
/// that may contain transmitted content.
/// </summary>
public static class BusinessDiscoveryFailureCodes
{
    public const string AuthorizationUnavailable = "authorization_unavailable";
    public const string RequesterUnavailable = "requester_unavailable";
    public const string ProfileArchived = "profile_archived";
    public const string ProfileMissing = "profile_missing";
    public const string ProfileNotEligible = "profile_not_eligible";
    public const string WebsiteUnassigned = "website_unassigned";
    public const string WebsiteRootInvalid = "website_root_invalid";
    public const string BrowseDenied = "browse_denied";
    public const string CultureUnauthorized = "culture_unauthorized";
    public const string SourceMissing = "source_missing";
    public const string SourceInaccessible = "source_inaccessible";
    public const string KnowledgeStale = "knowledge_stale";
    public const string ConsentRequired = "consent_required";
    public const string ConsentCategoryMissing = "consent_category_missing";
    public const string ProviderFailed = "provider_failed";
    public const string ValidationFailed = "validation_failed";
    public const string JobContextInvalid = "job_context_invalid";
    public const string GenerationJobMissing = "generation_job_missing";
    public const string Cancelled = "cancelled";
    public const string DocumentValidationFailed = "document_validation_failed";
    public const string AuthorizationFailed = "authorization_failed";

    public static string UserMessage(string code) => code switch
    {
        AuthorizationUnavailable => "Authorization could not be established for business discovery.",
        RequesterUnavailable => "The requesting user is no longer available for business discovery.",
        ProfileArchived => "The business profile is archived.",
        ProfileMissing => "The business profile was not found.",
        ProfileNotEligible => "The business profile status does not allow discovery.",
        WebsiteUnassigned => "The website is no longer assigned to this business profile.",
        WebsiteRootInvalid => "The website root is invalid.",
        BrowseDenied => "Browse permission is required for business discovery.",
        CultureUnauthorized => "The selected culture is not authorized for discovery.",
        SourceMissing => "A selected knowledge source is no longer registered.",
        SourceInaccessible => "A selected knowledge source is no longer accessible.",
        KnowledgeStale => "Knowledge sources changed since discovery was started.",
        ConsentRequired => "Transmission consent is required before sending business knowledge.",
        ConsentCategoryMissing => "Consent must include business knowledge text before discovery.",
        ProviderFailed => "The AI provider request failed.",
        ValidationFailed => "Discovery output did not pass validation.",
        JobContextInvalid => "Discovery job context is missing or invalid.",
        GenerationJobMissing =>
            "The associated generation job is no longer available; regenerate the proposal.",
        Cancelled => "Discovery was cancelled.",
        DocumentValidationFailed => "The updated business or brand document failed validation.",
        AuthorizationFailed => "Authorization is required to apply discovery suggestions.",
        _ => "Business discovery failed.",
    };
}