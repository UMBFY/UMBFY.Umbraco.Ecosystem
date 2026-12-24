using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// A generated picture that is waiting for approval. It is kept in the database, not in a file, so no address on the
/// website can reach it. The content is emptied on approval and the row is deleted when it expires.
/// </summary>
[TableName(ContentStudioPersistenceConstants.GeneratedPictureTableName)]
[PrimaryKey("jobId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class GeneratedPictureDto
{
    [Column("jobId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioGeneratedPicture")]
    public Guid JobId { get; set; }

    /// <summary>The page plan, so a picture stays with the page when one of its sections is rewritten.</summary>
    [Column("planProposalId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSGeneratedPicture_plan", ForColumns = "planProposalId")]
    public Guid PlanProposalId { get; set; }

    [Column("sectionId")]
    [Length(255)]
    public string SectionId { get; set; } = string.Empty;

    [Column("slot")]
    [Length(512)]
    public string Slot { get; set; } = string.Empty;

    [Column("description")]
    [Length(1000)]
    public string Description { get; set; } = string.Empty;

    [Column("mediaType")]
    [Length(32)]
    public string MediaType { get; set; } = string.Empty;

    [Column("content")]
    public byte[] Content { get; set; } = [];

    /// <summary>The media item made on approval; empty until then.</summary>
    [Column("mediaKey")]
    public Guid MediaKey { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("expiresUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSGeneratedPicture_expires", ForColumns = "expiresUtc")]
    public DateTime ExpiresUtc { get; set; }
}
