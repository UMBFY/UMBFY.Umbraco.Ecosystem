using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>Append-only generation-job audit metadata. No credentials, prompts or property values.</summary>
[TableName(ContentStudioPersistenceConstants.JobAuditTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class GenerationJobAuditDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioJobAudit")]
    public Guid Id { get; set; }

    [Column("occurredUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSJobAudit_job", ForColumns = "jobId,occurredUtc")]
    public DateTime OccurredUtc { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("action")]
    [Length(64)]
    public string Action { get; set; } = string.Empty;

    /// <summary>No foreign key: audit outlives a deleted job until retention purges it.</summary>
    [Column("jobId")]
    public Guid JobId { get; set; }

    [Column("correlationId")]
    public Guid CorrelationId { get; set; }

    [Column("detail")]
    [Length(1024)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Detail { get; set; }
}
