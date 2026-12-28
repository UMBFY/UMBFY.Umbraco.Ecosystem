using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

/// <summary>
/// Policies Content Studio endpoints declare. Every management controller must carry one of these at class level
/// (enforced by <c>ContentStudioSecurityTests</c>), so an endpoint added without a policy fails the build's tests
/// rather than becoming reachable by any back-office user.
/// </summary>
/// <remarks>
/// OD-08 Accepted 2026-12-04: every manage/generate verb has its own named policy so a later release can bind them to
/// granular Umbraco permissions without touching controllers. Manage policies bind to
/// <see cref="AuthorizationPolicies.SectionAccessSettings"/>; generation job verbs bind to
/// <see cref="AuthorizationPolicies.SectionAccessContent"/> (layered with native Browse/Update on the target node).
/// </remarks>
public static class ContentStudioAuthorizationPolicies
{
    /// <summary>
    /// Read-only Content Studio access: an authenticated back-office user with access to the Content section.
    /// Users without the Content section receive 403; anonymous callers receive 401.
    /// </summary>
    public const string Read = AuthorizationPolicies.SectionAccessContent;

    /// <summary>Create/change/promote/delete/import/export semantic mappings and guidance.</summary>
    public const string ManageMappings = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Provider-level administration (reserved for provider package settings; discovery stays on <see cref="Read"/>).</summary>
    public const string ManageProviders = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>List, view, create, edit, enable, disable and delete AI connections (masked; never returns secrets).</summary>
    public const string ManageConnections = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Replace or delete a connection's write-only credential.</summary>
    public const string ManageCredentials = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Record or revoke transmission consent.</summary>
    public const string ManageConsent = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Run a connection test or model discovery against a provider (no authored content is sent).</summary>
    public const string TestConnections = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Read the connection, credential and consent audit trail.</summary>
    public const string ViewConnectionAudit = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Generate content (pre-flight estimate). Content section; native Update on the document is also required.</summary>
    public const string GenerateContent = AuthorizationPolicies.SectionAccessContent;

    /// <summary>Create / enqueue generation jobs. Content section; native Update on the document is also required.</summary>
    public const string CreateGenerationJobs = AuthorizationPolicies.SectionAccessContent;

    /// <summary>Cancel generation jobs the caller is authorised to see.</summary>
    public const string CancelGenerationJobs = AuthorizationPolicies.SectionAccessContent;

    /// <summary>View authorised generation jobs and history (scoped; no cross-site leakage).</summary>
    public const string ViewGenerationJobs = AuthorizationPolicies.SectionAccessContent;

    /// <summary>View authorised proposals (scoped; no cross-site leakage). Same Content-section binding as jobs.</summary>
    public const string ViewProposals = AuthorizationPolicies.SectionAccessContent;

    /// <summary>
    /// Record accept/reject decisions on proposals. Content section; native Browse (and Update where required) is
    /// enforced in the service. Distinct named policy so a later release can bind a granular Umbraco permission.
    /// </summary>
    public const string ReviewProposals = AuthorizationPolicies.SectionAccessContent;

    /// <summary>
    /// Apply accepted proposal items as a draft. Content section; native Update + Browse + culture/start-node checks
    /// are enforced in the apply service.
    /// </summary>
    public const string ApplyProposals = AuthorizationPolicies.SectionAccessContent;

    /// <summary>
    /// Conflict-aware per-field revert of a prior apply. Content section; native Update enforced in the revert service.
    /// </summary>
    public const string RevertProposals = AuthorizationPolicies.SectionAccessContent;

    /// <summary>List/read authorised business profiles (OD-18). Content section; site Browse layered in the service.</summary>
    public const string ViewBusinessProfiles = AuthorizationPolicies.SectionAccessContent;

    /// <summary>Create/update/archive profiles, site assignment and culture overrides (OD-18).</summary>
    public const string ManageBusinessProfiles = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Update brand identity and writing guidelines (OD-18).</summary>
    public const string ManageBrandGuidelines = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Register/update knowledge sources (OD-18). Extraction arrives in later M3.9 PRs.</summary>
    public const string ManageKnowledgeSources = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Run deterministic or AI-assisted business discovery (OD-18). Reserved for M3.9.3/3.9.4.</summary>
    public const string RunBusinessDiscovery = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Review and approve discovery suggestions (OD-18). Reserved for M3.9.4.</summary>
    public const string ReviewBusinessSuggestions = AuthorizationPolicies.SectionAccessContent;

    /// <summary>All policies a Content Studio controller may declare.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Read,
        ManageMappings,
        ManageProviders,
        ManageConnections,
        ManageCredentials,
        ManageConsent,
        TestConnections,
        ViewConnectionAudit,
        GenerateContent,
        CreateGenerationJobs,
        CancelGenerationJobs,
        ViewGenerationJobs,
        ViewProposals,
        ReviewProposals,
        ApplyProposals,
        RevertProposals,
        ViewBusinessProfiles,
        ManageBusinessProfiles,
        ManageBrandGuidelines,
        ManageKnowledgeSources,
        RunBusinessDiscovery,
        ReviewBusinessSuggestions,
    ];
}
