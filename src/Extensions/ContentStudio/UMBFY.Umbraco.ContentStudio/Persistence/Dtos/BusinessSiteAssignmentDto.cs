using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BusinessSiteAssignmentTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessSiteAssignmentDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioBusinessSiteAssignment")]
    public Guid Id { get; set; }

    [Column("profileId")]
    [ForeignKey(typeof(BusinessProfileDto), Name = "FK_umbfyCSBusinessSiteAssignment_profile")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSBusinessSiteAssignment_profile", ForColumns = "profileId")]
    public Guid ProfileId { get; set; }

    /// <summary>At most one active assignment per website root.</summary>
    [Column("siteRootKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSBusinessSiteAssignment_site", ForColumns = "siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("revision")]
    public int Revision { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    public Guid CreatedBy { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }
}
