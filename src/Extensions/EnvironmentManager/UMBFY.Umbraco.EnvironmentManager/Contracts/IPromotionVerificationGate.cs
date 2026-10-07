namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Separate VerifyPromotion authorization from execute/approve.</summary>
public interface IPromotionVerificationGate
{
    public const string VerifyPromotionPermission = "UMBFY.EnvironmentManager.VerifyPromotion";

    bool CanVerify(string? actor, bool isAuthenticated, bool hasVerifyPromotionPermission, bool isAdmin);
}

public sealed class PromotionVerificationGate : IPromotionVerificationGate
{
    public bool CanVerify(string? actor, bool isAuthenticated, bool hasVerifyPromotionPermission, bool isAdmin)
    {
        if (!isAuthenticated || string.IsNullOrWhiteSpace(actor))
        {
            return false;
        }

        return hasVerifyPromotionPermission || isAdmin;
    }
}
