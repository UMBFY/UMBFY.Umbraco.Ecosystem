using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Security;

/// <summary>Central authentication eligibility rules for portal accounts.</summary>
public static class PortalAccountRules
{
    public static bool MayAuthenticate(PortalUserStatus status, DateTimeOffset? lockoutEndUtc, DateTimeOffset utcNow)
    {
        if (status != PortalUserStatus.Active)
        {
            return false;
        }

        return lockoutEndUtc is null || lockoutEndUtc <= utcNow;
    }

    public static string DescribeDenial(PortalUserStatus status, DateTimeOffset? lockoutEndUtc, DateTimeOffset utcNow)
    {
        if (status == PortalUserStatus.PendingVerification)
        {
            return "EmailVerificationRequired";
        }

        if (status == PortalUserStatus.Suspended)
        {
            return "Suspended";
        }

        if (status == PortalUserStatus.Disabled)
        {
            return "Disabled";
        }

        if (status == PortalUserStatus.Locked
            || (lockoutEndUtc is not null && lockoutEndUtc > utcNow))
        {
            return "Locked";
        }

        return "InvalidCredentials";
    }
}
