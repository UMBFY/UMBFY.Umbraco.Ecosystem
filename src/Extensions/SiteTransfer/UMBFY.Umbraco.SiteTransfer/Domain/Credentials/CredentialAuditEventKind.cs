namespace UMBFY.Umbraco.SiteTransfer.Domain.Credentials;

public enum CredentialAuditEventKind
{
    Created = 0,
    Rotated = 1,
    Revoked = 2,
    Generated = 3,
    Used = 4,
}
