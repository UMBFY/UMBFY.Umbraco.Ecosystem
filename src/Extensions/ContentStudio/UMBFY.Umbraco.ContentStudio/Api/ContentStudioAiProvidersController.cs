using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Read-only discovery of installed AI provider packages. No credentials, no outbound calls.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/providers")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioAiProvidersController : ManagementApiControllerBase
{
    private readonly IContentStudioAiProviderRegistry _registry;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;

    public ContentStudioAiProvidersController(
        IContentStudioAiProviderRegistry registry,
        IOptionsMonitor<ContentStudioAiOptions> options)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentStudioAiProvidersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Get()
    {
        ContentStudioAiOptions options = _options.CurrentValue;
        IReadOnlyList<AiProviderDescriptor> available = _registry.GetAvailableProviders();
        IReadOnlyList<ContentStudioAiProviderRejection> rejected = _registry.GetRejectedProviders();

        return Ok(new ContentStudioAiProvidersResponse(
            Providers: available.Select(d => ContentStudioAiProviderDto.From(d, options)).ToArray(),
            Rejected: rejected.Select(r => new ContentStudioAiProviderRejectionDto(r.ProviderId, r.Reason)).ToArray(),
            InstallHint: available.Count == 0
                ? "Install a Content Studio AI provider NuGet package (for example UMBFY.Umbraco.ContentStudio.AI.OpenAI) and restart the site."
                : null,
            OAuthFoundationEnabled: options.OAuthFoundationEnabled,
            AdvertiseOAuthInSettings: options.AdvertiseOAuthInSettings));
    }
}

public sealed record ContentStudioAiProvidersResponse(
    IReadOnlyList<ContentStudioAiProviderDto> Providers,
    IReadOnlyList<ContentStudioAiProviderRejectionDto> Rejected,
    string? InstallHint,
    bool OAuthFoundationEnabled = false,
    bool AdvertiseOAuthInSettings = false);

public sealed record ContentStudioAiProviderRejectionDto(string? ProviderId, string Reason);

/// <summary>
/// Account-authorization (OAuth/OIDC) option declared by a provider. Operational only when
/// <see cref="AiAccountAuthorizationOperationalGate"/> is satisfied; otherwise Settings shows a disabled
/// informational surface (never fake login). Foundation/advertise flags alone are insufficient.
/// </summary>
public sealed record ContentStudioAiAccountAuthorizationOptionDto(
    string Mode,
    string DisplayName,
    bool Operational,
    string StatusLabel,
    string Explanation);

public sealed record ContentStudioAiProviderDto(
    string ProviderId,
    string DisplayName,
    string Description,
    string ContractVersion,
    IReadOnlyList<string> AuthenticationModes,
    ContentStudioAiCapabilitiesDto Capabilities,
    IReadOnlyList<ContentStudioAiConfigurationFieldDto> ConfigurationFields,
    IReadOnlyList<ContentStudioAiAccountAuthorizationOptionDto> AccountAuthorizationOptions,
    string? FixedEndpoint)
{
    public static ContentStudioAiProviderDto From(AiProviderDescriptor d) =>
        From(d, new ContentStudioAiOptions());

    public static ContentStudioAiProviderDto From(AiProviderDescriptor d, ContentStudioAiOptions options)
    {
        // Operational connection modes only — never advertise unimplemented OAuth as selectable API-key config.
        string[] operationalModes = d.AuthenticationModes
            .Where(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration)
            .Select(m => m.ToString())
            .ToArray();

        List<ContentStudioAiAccountAuthorizationOptionDto> accountOptions = [];
        if (AiAccountAuthorizationOperationalGate.ProviderDeclaresOAuth(d))
        {
            bool oauthOperational = AiAccountAuthorizationOperationalGate.IsOperationalInSettings(d, options);
            accountOptions.Add(new ContentStudioAiAccountAuthorizationOptionDto(
                Mode: nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce),
                DisplayName: "Sign in with ChatGPT",
                Operational: oauthOperational,
                StatusLabel: oauthOperational ? "Available" : "Requires official authorization",
                Explanation: oauthOperational
                    ? "Connect with an officially authorised account. Identity authorization is distinct from plan inference authorization; scopes are validated before inference."
                    : "Official account authorization requires verified commercial integration, an implemented authorization adapter, and inference permissions. Foundation or advertise flags alone never enable Sign in with ChatGPT. ChatGPT Plus or Pro does not automatically include OpenAI API usage. Use a customer-owned API key connection independently."));
        }

        return new(
            d.ProviderId,
            d.DisplayName,
            d.Description,
            d.ContractVersion,
            operationalModes,
            new ContentStudioAiCapabilitiesDto(
                d.Capabilities.TextGeneration,
                d.Capabilities.StructuredOutput,
                d.Capabilities.StructuredOutputMode.ToString(),
                d.Capabilities.ModelListing,
                d.Capabilities.ConnectionTesting,
                d.Capabilities.UsageReporting,
                d.Capabilities.CostEstimation,
                d.Capabilities.ImageGeneration,
                d.Capabilities.VisionAnalysis,
                d.Capabilities.Cancellation,
                d.Capabilities.OAuthAuthorizationCodePkce),
            d.ConfigurationFields.Select(f => new ContentStudioAiConfigurationFieldDto(
                f.FieldId,
                f.Label,
                f.Kind.ToString(),
                f.Required,
                f.HelpText,
                f.Placeholder,
                f.Options?.Select(o => new ContentStudioAiConfigurationOptionDto(o.Value, o.Label)).ToArray()
                    ?? Array.Empty<ContentStudioAiConfigurationOptionDto>())).ToArray(),
            accountOptions,
            d.FixedEndpoint);
    }
}

public sealed record ContentStudioAiCapabilitiesDto(
    bool TextGeneration,
    bool StructuredOutput,
    string StructuredOutputMode,
    bool ModelListing,
    bool ConnectionTesting,
    bool UsageReporting,
    bool CostEstimation,
    bool ImageGeneration,
    bool VisionAnalysis,
    bool Cancellation,
    bool OAuthAuthorizationCodePkce = false);

public sealed record ContentStudioAiConfigurationFieldDto(
    string FieldId,
    string Label,
    string Kind,
    bool Required,
    string? HelpText,
    string? Placeholder,
    IReadOnlyList<ContentStudioAiConfigurationOptionDto> Options);

public sealed record ContentStudioAiConfigurationOptionDto(string Value, string Label);
