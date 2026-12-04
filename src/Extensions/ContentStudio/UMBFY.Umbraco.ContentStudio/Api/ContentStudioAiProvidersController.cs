using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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

    public ContentStudioAiProvidersController(IContentStudioAiProviderRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentStudioAiProvidersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Get()
    {
        IReadOnlyList<AiProviderDescriptor> available = _registry.GetAvailableProviders();
        IReadOnlyList<ContentStudioAiProviderRejection> rejected = _registry.GetRejectedProviders();

        return Ok(new ContentStudioAiProvidersResponse(
            Providers: available.Select(ContentStudioAiProviderDto.From).ToArray(),
            Rejected: rejected.Select(r => new ContentStudioAiProviderRejectionDto(r.ProviderId, r.Reason)).ToArray(),
            InstallHint: available.Count == 0
                ? "Install a Content Studio AI provider NuGet package (for example UMBFY.Umbraco.ContentStudio.AI.OpenAI) and restart the site."
                : null));
    }
}

public sealed record ContentStudioAiProvidersResponse(
    IReadOnlyList<ContentStudioAiProviderDto> Providers,
    IReadOnlyList<ContentStudioAiProviderRejectionDto> Rejected,
    string? InstallHint);

public sealed record ContentStudioAiProviderRejectionDto(string? ProviderId, string Reason);

public sealed record ContentStudioAiProviderDto(
    string ProviderId,
    string DisplayName,
    string Description,
    string ContractVersion,
    IReadOnlyList<string> AuthenticationModes,
    ContentStudioAiCapabilitiesDto Capabilities,
    IReadOnlyList<ContentStudioAiConfigurationFieldDto> ConfigurationFields)
{
    public static ContentStudioAiProviderDto From(AiProviderDescriptor d) => new(
        d.ProviderId,
        d.DisplayName,
        d.Description,
        d.ContractVersion,
        // Never advertise unimplemented OAuth/enterprise modes in Settings (M3.2.2 gate).
        d.AuthenticationModes
            .Where(AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration)
            .Select(m => m.ToString())
            .ToArray(),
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
            d.Capabilities.Cancellation),
        d.ConfigurationFields.Select(f => new ContentStudioAiConfigurationFieldDto(
            f.FieldId,
            f.Label,
            f.Kind.ToString(),
            f.Required,
            f.HelpText,
            f.Placeholder,
            f.Options?.Select(o => new ContentStudioAiConfigurationOptionDto(o.Value, o.Label)).ToArray()
                ?? Array.Empty<ContentStudioAiConfigurationOptionDto>())).ToArray());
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
    bool Cancellation);

public sealed record ContentStudioAiConfigurationFieldDto(
    string FieldId,
    string Label,
    string Kind,
    bool Required,
    string? HelpText,
    string? Placeholder,
    IReadOnlyList<ContentStudioAiConfigurationOptionDto> Options);

public sealed record ContentStudioAiConfigurationOptionDto(string Value, string Label);
