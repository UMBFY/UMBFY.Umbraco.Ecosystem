using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public static class AiOAuthConnectionPolicy
{
    public static bool CanUseForUnattendedInference(
        AiAuthenticationMode mode,
        AiProviderCapabilities capabilities,
        AiOAuthCredentialMaterial? oauthMaterial)
    {
        if (mode != AiAuthenticationMode.OAuthAuthorizationCodePkce)
            return true;

        if (!capabilities.UnattendedSubscriptionInference)
            return false;

        if (oauthMaterial is null)
            return false;

        return oauthMaterial.Status == AiOAuthConnectionStatus.Connected && oauthMaterial.PlanUsageAuthorized;
    }

    public static bool IsOAuthUsableForOutbound(AiOAuthCredentialMaterial material, AiOutboundPurpose purpose)
    {
        if (material.Status != AiOAuthConnectionStatus.Connected)
            return false;

        return purpose != AiOutboundPurpose.ContentTransmission || material.PlanUsageAuthorized;
    }
}