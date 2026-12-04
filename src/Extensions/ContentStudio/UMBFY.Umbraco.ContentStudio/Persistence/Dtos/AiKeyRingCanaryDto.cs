using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Data Protection canary: a random token protected once and unprotected on every node to prove the key ring is shared
/// and durable. <see cref="CanaryHash"/> is a SHA-256 of the token, never the token itself.
/// </summary>
[TableName(ContentStudioPersistenceConstants.AiKeyRingCanaryTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiKeyRingCanaryDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiKeyRingCanary")]
    public Guid Id { get; set; }

    [Column("protectedPayload")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ProtectedPayload { get; set; } = string.Empty;

    [Column("canaryHash")]
    [Length(128)]
    public string CanaryHash { get; set; } = string.Empty;

    [Column("keyRingFingerprint")]
    [Length(128)]
    public string KeyRingFingerprint { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("verifiedUtc")]
    public DateTime VerifiedUtc { get; set; }

    /// <inheritdoc />
    public override string ToString() => $"AiKeyRingCanaryDto(Id={Id}, ProtectedPayload=redacted)";
}
