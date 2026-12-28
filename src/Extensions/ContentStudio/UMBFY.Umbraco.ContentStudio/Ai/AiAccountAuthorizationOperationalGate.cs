using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai;

/// <summary>
/// Distinguishes provider-declared OAuth capability, foundation availability, Settings advertising,
/// official commercial approval, and an implemented deployment OAuth adapter. Configuration flags alone
/// never make account authorization operational in Settings.
/// </summary>
public static class AiAccountAuthorizationOperationalGate
{
    public static bool ProviderDeclaresOAuth(AiProviderDescriptor descriptor) =>
        descriptor.Capabilities.OAuthAuthorizationCodePkce
        || descriptor.AuthenticationModes.Contains(AiAuthenticationMode.OAuthAuthorizationCodePkce);

    public static bool HasImplementedOAuthAdapter(ContentStudioAiOptions options, string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId))
            return false;

        AiOAuthProviderRegistration? registration = options.OAuthProviders
            .FirstOrDefault(p => string.Equals(p.ProviderId, providerId, StringComparison.OrdinalIgnoreCase));
        if (registration is null)
            return false;
        if (string.IsNullOrWhiteSpace(registration.ClientId))
            return false;

        bool hasAuthority = !string.IsNullOrWhiteSpace(registration.Authority)
            || !string.IsNullOrWhiteSpace(registration.AuthorizationEndpoint);
        return hasAuthority;
    }

    /// <summary>
    /// True only when every layer is satisfied. Granted inference scopes are validated later per connection
    /// after tokens are issued — they are not inferred from these gates.
    /// </summary>
    public static bool IsOperationalInSettings(AiProviderDescriptor descriptor, ContentStudioAiOptions options)
    {
        if (!ProviderDeclaresOAuth(descriptor))
            return false;
        if (!options.OAuthFoundationEnabled)
            return false;
        if (!options.AdvertiseOAuthInSettings)
            return false;
        if (!options.OfficialAccountAuthorizationApproved)
            return false;
        return HasImplementedOAuthAdapter(options, descriptor.ProviderId);
    }
}
