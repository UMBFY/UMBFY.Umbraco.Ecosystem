using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>
/// Protected credential material for outbound connections.
/// <see cref="ProtectedSecret"/> holds a DataProtection payload — never plaintext secrets.
/// </summary>
[TableName(EnvironmentManagerConstants.CredentialsTableName)]
[PrimaryKey("environmentId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class CredentialDto
{
    [Column("environmentId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerCredentials")]
    public Guid EnvironmentId { get; set; }

    [Column("authenticationType")]
    public int AuthenticationType { get; set; }

    [Column("credentialReference")]
    [Length(128)]
    public string CredentialReference { get; set; } = string.Empty;

    /// <summary>ASP.NET Core DataProtection protected payload (not plaintext).</summary>
    [Column("protectedSecret")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ProtectedSecret { get; set; } = string.Empty;

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}
