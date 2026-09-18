namespace UMBFY.Ecosystem.Domain.Enums;

public enum InstallationStatus
{
    Active = 0,
    Suspended = 1,
    Revoked = 2,
    /// <summary>Registered but not yet claimed by a customer organization.</summary>
    PendingClaim = 3,
}
