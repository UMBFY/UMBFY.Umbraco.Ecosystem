namespace UMBFY.Umbraco.ContentStudio.Persistence;

public static class ContentStudioPersistenceConstants
{
    /// <summary>
    /// Package schema generation. <c>1</c> = semantic mapping tables (M3.1); <c>2</c> = AI connection, credential,
    /// consent, connection audit and key-ring canary tables (M3.2.2); <c>3</c> = generation job, job audit and usage
    /// tables (M3.3); <c>4</c> = proposal and proposal-item tables plus job brief column (M3.4);
    /// <c>5</c> = apply/revert operation and item tables (M3.6); <c>6</c> = AI OAuth transaction table and
    /// connection <c>ownerUserKey</c> (M3.8B); <c>7</c> = OAuth refresh lease columns and OIDC transaction metadata;
    /// <c>8</c> = OAuth reauthorization fencing revisions on transactions; <c>9</c> = business profile, site
    /// assignment, culture override, business audit and knowledge-source tables (M3.9.1).
    /// </summary>
    public const string SchemaVersion = "9";

    public const string MappingTableName = "umbfyContentStudioSemanticMapping";
    public const string GuidanceTableName = "umbfyContentStudioSemanticGuidance";
    public const string AuditTableName = "umbfyContentStudioSemanticAudit";

    public const string AiConnectionTableName = "umbfyContentStudioAiConnection";
    public const string AiCredentialTableName = "umbfyContentStudioAiCredential";
    public const string AiConsentTableName = "umbfyContentStudioAiConsent";
    public const string AiConnectionAuditTableName = "umbfyContentStudioAiConnectionAudit";
    public const string AiKeyRingCanaryTableName = "umbfyContentStudioAiKeyRingCanary";
    public const string AiOAuthTransactionTableName = "umbfyContentStudioAiOAuthTransaction";

    public const string JobTableName = "umbfyContentStudioJob";
    public const string JobAuditTableName = "umbfyContentStudioJobAudit";
    public const string UsageTableName = "umbfyContentStudioUsage";

    public const string ProposalTableName = "umbfyContentStudioProposal";
    public const string ProposalItemTableName = "umbfyContentStudioProposalItem";

    public const string ApplyTableName = "umbfyContentStudioApply";
    public const string ApplyItemTableName = "umbfyContentStudioApplyItem";

    public const string BusinessProfileTableName = "umbfyContentStudioBusinessProfile";
    public const string BusinessSiteAssignmentTableName = "umbfyContentStudioBusinessSiteAssignment";
    public const string BusinessCultureOverrideTableName = "umbfyContentStudioBusinessCultureOverride";
    public const string BusinessAuditTableName = "umbfyContentStudioBusinessAudit";
    public const string KnowledgeSourceTableName = "umbfyContentStudioKnowledgeSource";

    /// <summary>Maximum proposed value length stored on a proposal item (code-enforced; column is NVARCHARMAX).</summary>
    public const int MaxProposedValueLength = 100_000;

    /// <summary>Maximum serialized business or brand document length.</summary>
    public const int MaxBusinessDocumentLength = 100_000;

    /// <summary>Maximum manual knowledge note length (not extraction payloads).</summary>
    public const int MaxKnowledgeManualTextLength = 8_000;

    /// <summary>OD-07 default: applied before/after values retained for conflict-aware revert.</summary>
    public const int DefaultAppliedValueRetentionDays = 180;

    /// <summary>Maximum items per proposal.</summary>
    public const int MaxProposalItems = 64;

    /// <summary>Maximum brief length accepted on a generation job.</summary>
    public const int MaxBriefLength = 4000;

    /// <summary>Empty string sentinel for "all cultures" so unique indexes behave identically on SQL Server and SQLite.</summary>
    public const string AllCulturesSentinel = "";

    /// <summary>
    /// <see cref="Guid.Empty"/> sentinel for "installation-wide" (connection site scope / consent site root) so unique
    /// keys never contain <c>NULL</c>.
    /// </summary>
    public static readonly Guid InstallationWideSentinel = Guid.Empty;

    /// <summary>
    /// <see cref="Guid.Empty"/> in <c>activeSlot</c> marks the single active consent for a (connection, site) pair.
    /// Revoked or invalidated rows move their slot to their own id so history never collides with the unique key.
    /// </summary>
    public static readonly Guid ActiveConsentSlot = Guid.Empty;

    /// <summary>
    /// Sentinel for <c>leaseExpiresUtc</c> when no worker holds the lease. Far past so worker scans never treat an
    /// idle row as expired-running work.
    /// </summary>
    public static readonly DateTime NoLeaseExpiresUtc = DateTime.SpecifyKind(new DateTime(2000, 1, 1), DateTimeKind.Utc);

    /// <summary>Guidance length cap (customer text that may later be sent to a provider).</summary>
    public const int MaxGuidanceLength = 4000;

    /// <summary>Scrubbed failure message length cap.</summary>
    public const int MaxFailureMessageLength = 1024;
}
