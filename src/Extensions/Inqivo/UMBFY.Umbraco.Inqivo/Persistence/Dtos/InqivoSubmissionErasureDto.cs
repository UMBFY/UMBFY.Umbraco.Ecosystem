using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Metadata-only successful erasure event. Never keep submitted values, consent evidence, original
/// submission ID or raw request key. The internal replay fingerprint must never be exposed by the API.</summary>
[TableName(InqivoPersistenceConstants.ErasureTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoSubmissionErasureDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoSubmissionErasure")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoErasure_site_deleted", ForColumns = "siteRootKey,deletedUtc,id")]
    public Guid SiteRootKey { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("deletedUtc")]
    public DateTime DeletedUtc { get; set; }

    [Column("replayFingerprint")]
    [Length(64)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoErasure_replay", ForColumns = "replayFingerprint")]
    public string ReplayFingerprint { get; set; } = string.Empty;

    public override string ToString() => nameof(InqivoSubmissionErasureDto);
}
