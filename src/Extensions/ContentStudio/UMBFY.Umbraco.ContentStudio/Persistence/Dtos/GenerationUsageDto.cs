using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>Per-attempt token ledger for caps and reporting. Estimates are labelled; never an invoice.</summary>
[TableName(ContentStudioPersistenceConstants.UsageTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class GenerationUsageDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioUsage")]
    public Guid Id { get; set; }

    [Column("jobId")]
    public Guid JobId { get; set; }

    [Column("attemptNumber")]
    public int AttemptNumber { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSUsage_site_day", ForColumns = "siteRootKey,dayUtc")]
    public Guid SiteRootKey { get; set; }

    [Column("principalKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSUsage_principal_day", ForColumns = "principalKey,dayUtc")]
    public Guid PrincipalKey { get; set; }

    /// <summary>UTC calendar day (date portion) used for per-day caps.</summary>
    [Column("dayUtc")]
    public DateTime DayUtc { get; set; }

    [Column("providerId")]
    [Length(128)]
    public string ProviderId { get; set; } = string.Empty;

    [Column("modelId")]
    [Length(255)]
    public string ModelId { get; set; } = string.Empty;

    [Column("inputTokens")]
    public int InputTokens { get; set; }

    [Column("outputTokens")]
    public int OutputTokens { get; set; }

    [Column("estimated")]
    public bool Estimated { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }
}
