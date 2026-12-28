using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Recorded transmission consent for one connection and site. Only one active row may exist per (connection, site):
/// active rows hold <see cref="ContentStudioPersistenceConstants.ActiveConsentSlot"/> in <see cref="ActiveSlot"/>,
/// revoked/invalidated rows hold their own id, so the unique key never needs a filtered index or NULL.
/// </summary>
[TableName(ContentStudioPersistenceConstants.AiConsentTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiConsentDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiConsent")]
    public Guid Id { get; set; }

    [Column("connectionId")]
    [ForeignKey(typeof(AiConnectionDto), Name = "FK_umbfyCSAiConsent_connection")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSAiConsent_active", ForColumns = "connectionId,siteRootKey,activeSlot")]
    public Guid ConnectionId { get; set; }

    /// <summary><see cref="Guid.Empty"/> = installation-wide (sentinel; never NULL).</summary>
    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("activeSlot")]
    public Guid ActiveSlot { get; set; }

    [Column("providerDestinationHost")]
    [Length(255)]
    public string ProviderDestinationHost { get; set; } = string.Empty;

    [Column("dataCategoriesJson")]
    [Length(1024)]
    public string DataCategoriesJson { get; set; } = "[]";

    [Column("policyVersion")]
    [Length(128)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("acknowledgedBy")]
    public Guid AcknowledgedBy { get; set; }

    [Column("acknowledgedUtc")]
    public DateTime AcknowledgedUtc { get; set; }

    [Column("revoked")]
    public bool Revoked { get; set; }

    [Column("revokedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? RevokedBy { get; set; }

    [Column("revokedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? RevokedUtc { get; set; }

    [Column("invalidatedReason")]
    [Length(128)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? InvalidatedReason { get; set; }

    [Column("revision")]
    public int Revision { get; set; }
}
