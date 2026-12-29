using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Hub.Api;

/// <summary>
/// Feeds the UMBFY header app: updates (and which ones need manual changes), package health, licences and the account
/// connection. The header app loads with every backoffice session, so this reads only the Hub's caches: the update
/// evaluation and licence context refresh on their own schedule, and connection is the presence of credentials.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/hub")]
[ApiExplorerSettings(GroupName = "UMBFY Hub")]
public sealed class HubNotificationsController : ManagementApiControllerBase
{
    private readonly IUmbfyPackageRegistry _registry;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUmbfyPackageUpdateService _updateService;
    private readonly IUmbfyLicenseContext _licenseContext;
    private readonly UmbfyEcosystemOptions _ecosystemOptions;

    public HubNotificationsController(
        IUmbfyPackageRegistry registry,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbfyPackageUpdateService updateService,
        IUmbfyLicenseContext licenseContext,
        IOptions<UmbfyEcosystemOptions> ecosystemOptions)
    {
        _registry = registry;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _updateService = updateService;
        _licenseContext = licenseContext;
        _ecosystemOptions = ecosystemOptions?.Value ?? throw new ArgumentNullException(nameof(ecosystemOptions));
    }

    [HttpGet("notifications")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubNotificationsResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNotifications(CancellationToken cancellationToken)
    {
        IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (!HubAccessEvaluator.CanSeeNotifications(user))
        {
            return Unauthorized();
        }

        bool isConnected = _ecosystemOptions.InstallationKey is Guid key
            && key != Guid.Empty
            && !string.IsNullOrWhiteSpace(_ecosystemOptions.Credential);

        UmbfyInstallationUpdatesDto updates;
        try
        {
            updates = await _updateService.GetUpdatesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            updates = UmbfyInstallationUpdatesDto.Unavailable();
        }

        Dictionary<string, UmbfyPackageUpdateEvaluationDto> updateMap = updates.Packages
            .Where(x => !string.IsNullOrWhiteSpace(x.PackageId))
            .GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var packages = new List<HubPackageResponseModel>();
        foreach (UmbfyPackageInfo package in _registry.GetAll())
        {
            UmbfyLicenseInfo? license = isConnected
                ? await ReadLicenseAsync(package.Id, cancellationToken).ConfigureAwait(false)
                : null;
            updateMap.TryGetValue(package.Id, out UmbfyPackageUpdateEvaluationDto? update);
            packages.Add(HubPackageResponseModel.FromCached(
                package,
                license,
                update,
                updates.UpdateStatusAvailable,
                updates.LastCheckedUtc ?? updates.EvaluatedUtc));
        }

        return Ok(new HubNotificationsResponseModel
        {
            Packages = packages,
            IsConnected = isConnected,
            CanConnect = !isConnected && HttpUmbfyEcosystemClient.IsEnabled(_ecosystemOptions) && HubAccessEvaluator.CanConnect(user),
            IsDevelopmentHost = UmbfyLicenseHosts.IsDevelopment(HttpContext?.Request.Host.Host),
            PortalBaseUrl = HubController.NormalizePortalBaseUrl(_ecosystemOptions.PublicPortalBaseUrl),
            GeneratedUtc = DateTimeOffset.UtcNow,
        });
    }

    private async Task<UmbfyLicenseInfo?> ReadLicenseAsync(string packageId, CancellationToken cancellationToken)
    {
        try
        {
            return await _licenseContext.GetAsync(packageId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
