using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Data Protection ciphertext for one connection's credential. Never plaintext, never returned by any API.
/// </summary>
[TableName(ContentStudioPersistenceConstants.AiCredentialTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiCredentialDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiCredential")]
    public Guid Id { get; set; }

    [Column("connectionId")]
    [ForeignKey(typeof(AiConnectionDto), Name = "FK_umbfyCSAiCredential_connection")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSAiCredential_connection", ForColumns = "connectionId")]
    public Guid ConnectionId { get; set; }

    [Column("protectedPayload")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ProtectedPayload { get; set; } = string.Empty;

    [Column("protectionPurpose")]
    [Length(255)]
    public string ProtectionPurpose { get; set; } = string.Empty;

    [Column("keyRingFingerprint")]
    [Length(128)]
    public string KeyRingFingerprint { get; set; } = string.Empty;

    [Column("materialKind")]
    [Length(64)]
    public string MaterialKind { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    public Guid CreatedBy { get; set; }

    [Column("rotatedUtc")]
    public DateTime RotatedUtc { get; set; }

    [Column("rotatedBy")]
    public Guid RotatedBy { get; set; }

    [Column("revision")]
    public int Revision { get; set; }

    [Column("oauthTokenRevision")]
    public int OAuthTokenRevision { get; set; }

    [Column("refreshLeaseExpiresUtc")]
    public DateTime RefreshLeaseExpiresUtc { get; set; } = Persistence.ContentStudioPersistenceConstants.NoLeaseExpiresUtc;

    [Column("refreshLeaseOwner")]
    public Guid RefreshLeaseOwner { get; set; }

    /// <inheritdoc />
    public override string ToString() =>
        $"AiCredentialDto(Id={Id}, ConnectionId={ConnectionId}, MaterialKind={MaterialKind}, ProtectedPayload=redacted)";
}
