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
    public const string NothingNew = "nothing_new";
    public const string JobContextInvalid = "job_context_invalid";
    public const string GenerationJobMissing = "generation_job_missing";
    public const string Cancelled = "cancelled";
    public const string DocumentValidationFailed = "document_validation_failed";
    public const string AuthorizationFailed = "authorization_failed";

    public static string UserMessage(string code) => code switch
    {
        AuthorizationUnavailable => "It could not be checked who asked for this. Sign in again and try once more.",
        RequesterUnavailable => "The person who asked for this no longer has an account.",
        ProfileArchived => "This business profile is archived.",
        ProfileMissing => "This business profile does not exist any more.",
        ProfileNotEligible => "This business profile cannot be filled in by AI in its current state.",
        WebsiteUnassigned => "The website no longer uses this business profile.",
        WebsiteRootInvalid => "The website could not be found.",
        BrowseDenied => "Your account may not open the pages of this website.",
        CultureUnauthorized => "Your account may not work in this language.",
        SourceMissing => "One of the pages that were read does not exist any more. Read the website again.",
        SourceInaccessible => "Your account may not open one of the pages that were read.",
        KnowledgeStale => "The website or the profile changed in the meantime. Please try again.",
        ConsentRequired => "This AI connection may not receive texts of your website yet.",
        ConsentCategoryMissing => "This AI connection may not receive facts about your business yet.",
        ProviderFailed => "The AI service did not answer. Try again, or choose another AI connection.",
        ValidationFailed => "AI gave an answer that could not be used. Try again, or choose another model.",
        NothingNew => "AI found nothing new. The profile already has these answers, or the pages say too little about the business.",
        JobContextInvalid => "The job could not be read. Please start again.",
        GenerationJobMissing => "The job behind these suggestions does not exist any more. Ask AI again.",
        Cancelled => "Stopped.",
        DocumentValidationFailed => "The profile could not be saved with these answers. Check for very long texts or a wrong email or web address.",
        AuthorizationFailed => "Your account may not add these answers to the profile.",
        _ => "AI could not finish this. Please try again.",
    };
}