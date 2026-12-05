using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Deployment-owned knowledge extraction settings (<c>UMBFY:ContentStudio:KnowledgeExtraction</c>).
/// Defaults are safe for single-node and multi-node SQL Server; SQLite remains single-node only.
/// </summary>
public sealed class ContentStudioKnowledgeExtractionOptions
{
    public const string SectionName = "UMBFY:ContentStudio:KnowledgeExtraction";

    /// <summary>Master switch. When false, discover/preflight/extract APIs refuse and the worker stays idle.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>When false, this node does not claim or recover extraction jobs.</summary>
    public bool WorkerEnabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    public int LeaseDurationSeconds { get; set; } = 120;

    public int MaxConcurrent { get; set; } = 2;

    public int MaxAttempts { get; set; } = 3;

    /// <summary>
    /// Proposed OD-19 legacy alias: when Job/Item retention knobs are unset at bind time, both default here.
    /// Do not treat as Accepted product policy until OD-19 is Accepted.
    /// </summary>
    public int RetentionDays { get; set; } = ContentStudioPersistenceConstants.DefaultKnowledgeItemRetentionDays;

    /// <summary>Proposed OD-19: terminal job retention (Completed/Failed/Cancelled).</summary>
    public int JobRetentionDays { get; set; } = ContentStudioPersistenceConstants.DefaultKnowledgeItemRetentionDays;

    /// <summary>Proposed OD-19: current knowledge item retention (latest items for a source).</summary>
    public int ItemRetentionDays { get; set; } = ContentStudioPersistenceConstants.DefaultKnowledgeItemRetentionDays;

    public int RetentionSweepBatchSize { get; set; } = 100;

    public int MaxExtractedTextLength { get; set; } = ContentStudioPersistenceConstants.MaxKnowledgeExtractedTextLength;

    public int MaxItemsPerSource { get; set; } = ContentStudioPersistenceConstants.MaxKnowledgeItemsPerSource;

    public int MaxExtractionDescendants { get; set; } = ContentStudioPersistenceConstants.MaxExtractionDescendants;

    public int MaxBlockNestingDepth { get; set; } = ContentStudioPersistenceConstants.MaxBlockNestingDepth;

    public int MaxBlockItemsPerProperty { get; set; } = ContentStudioPersistenceConstants.MaxBlockItemsPerProperty;

    public int MaxListPageSize { get; set; } = 50;

    public TimeSpan PollInterval => TimeSpan.FromSeconds(Math.Clamp(PollIntervalSeconds, 1, 300));

    public TimeSpan LeaseDuration => TimeSpan.FromSeconds(Math.Clamp(LeaseDurationSeconds, 30, 600));

    public TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(Math.Max(5, LeaseDuration.TotalSeconds / 3));

    public int EffectiveMaxAttempts => Math.Clamp(MaxAttempts, 1, 10);

    public int EffectiveRetentionDays => Math.Clamp(RetentionDays, 1, 365);

    public int EffectiveJobRetentionDays => Math.Clamp(JobRetentionDays > 0 ? JobRetentionDays : RetentionDays, 1, 365);

    public int EffectiveItemRetentionDays => Math.Clamp(ItemRetentionDays > 0 ? ItemRetentionDays : RetentionDays, 1, 365);

    public int EffectiveRetentionBatchSize => Math.Clamp(RetentionSweepBatchSize, 1, 500);

    public int EffectiveMaxListPageSize => Math.Clamp(MaxListPageSize, 1, 100);

    public int EffectiveMaxExtractedTextLength =>
        Math.Clamp(MaxExtractedTextLength, 256, ContentStudioPersistenceConstants.MaxKnowledgeExtractedTextLength);

    public int EffectiveMaxItemsPerSource =>
        Math.Clamp(MaxItemsPerSource, 1, ContentStudioPersistenceConstants.MaxKnowledgeItemsPerSource);

    public int EffectiveMaxExtractionDescendants =>
        Math.Clamp(MaxExtractionDescendants, 1, ContentStudioPersistenceConstants.MaxExtractionDescendants);

    public int EffectiveMaxBlockNestingDepth =>
        Math.Clamp(MaxBlockNestingDepth, 1, ContentStudioPersistenceConstants.MaxBlockNestingDepth);

    public int EffectiveMaxBlockItemsPerProperty =>
        Math.Clamp(MaxBlockItemsPerProperty, 1, ContentStudioPersistenceConstants.MaxBlockItemsPerProperty);
}
