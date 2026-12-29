using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Hub.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/hub")]
[ApiExplorerSettings(GroupName = "UMBFY Hub")]
public sealed class HubController : ManagementApiControllerBase
{
    private readonly IUmbfyPackageRegistry _registry;
    private readonly HubConfigurationCatalog _configurationCatalog;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUmbfyEcosystemClient _ecosystemClient;
    private readonly IUmbfyPackageUpdateService _updateService;
    private readonly UmbfyEcosystemOptions _ecosystemOptions;
    private readonly UmbfyInstallationRegistrar _registrar;

    public HubController(
        IUmbfyPackageRegistry registry,
        HubConfigurationCatalog configurationCatalog,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbfyEcosystemClient ecosystemClient,
        IUmbfyPackageUpdateService updateService,
        IOptions<UmbfyEcosystemOptions> ecosystemOptions,
        UmbfyInstallationRegistrar registrar)
    {
        _registry = registry;
        _configurationCatalog = configurationCatalog;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _ecosystemClient = ecosystemClient;
        _updateService = updateService;
        _registrar = registrar ?? throw new ArgumentNullException(nameof(registrar));
        _ecosystemOptions = ecosystemOptions?.Value ?? throw new ArgumentNullException(nameof(ecosystemOptions));
    }

    [HttpGet("packages")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubPackagesResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPackages(CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        IReadOnlyList<UmbfyPackageInfo> packages = _registry.GetAll();
        IReadOnlyDictionary<string, UmbfyInstallationLicenseDto> licenses = await LoadLicensesAsync(cancellationToken)
            .ConfigureAwait(false);
        UmbfyInstallationUpdatesDto updates = await _updateService
            .GetUpdatesAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<string, UmbfyPackageUpdateEvaluationDto> updateMap = IndexUpdates(updates);

        return Ok(new HubPackagesResponseModel
        {
            Items = packages
                .Select(pkg => MapPackage(
                    pkg,
                    licenses.TryGetValue(pkg.Id, out UmbfyInstallationLicenseDto? license) ? license : null,
                    updateMap.TryGetValue(pkg.Id, out UmbfyPackageUpdateEvaluationDto? update) ? update : null,
                    updates.UpdateStatusAvailable,
                    updates.LastCheckedUtc ?? updates.EvaluatedUtc))
                .ToArray(),
            Total = packages.Count,
        });
    }

    [HttpGet("packages/{id}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubPackageResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPackage(string id, CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!UmbfyPackageId.IsValid(id))
        {
            return NotFound();
        }

        UmbfyPackageInfo? package = _registry.GetById(id);
        if (package is null)
        {
            return NotFound();
        }

        IReadOnlyDictionary<string, UmbfyInstallationLicenseDto> licenses = await LoadLicensesAsync(cancellationToken)
            .ConfigureAwait(false);
        licenses.TryGetValue(package.Id, out UmbfyInstallationLicenseDto? license);
        UmbfyInstallationUpdatesDto updates = await _updateService
            .GetUpdatesAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<string, UmbfyPackageUpdateEvaluationDto> updateMap = IndexUpdates(updates);
        updateMap.TryGetValue(package.Id, out UmbfyPackageUpdateEvaluationDto? update);
        return Ok(MapPackage(
            package,
            license,
            update,
            updates.UpdateStatusAvailable,
            updates.LastCheckedUtc ?? updates.EvaluatedUtc));
    }

    [HttpPost("packages/updates/refresh")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubPackagesResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshPackageUpdates(CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        await _updateService.GetUpdatesAsync(forceRefresh: true, cancellationToken).ConfigureAwait(false);
        return await GetPackages(cancellationToken).ConfigureAwait(false);
    }

    [HttpGet("summary")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubSummaryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        UmbfyHubSummary summary = UmbfyHubSummary.From(
            _registry,
            UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)));

        string? portalBase = NormalizePortalBaseUrl(_ecosystemOptions.PublicPortalBaseUrl);
        bool hasCredentials = _ecosystemOptions.InstallationKey is Guid key
            && key != Guid.Empty
            && !string.IsNullOrWhiteSpace(_ecosystemOptions.Credential);

        bool isConnected = false;
        Guid? organizationId = null;
        Guid? installationId = hasCredentials ? _ecosystemOptions.InstallationId : null;

        if (hasCredentials)
        {
            try
            {
                UmbfyActivationStatusDto status = await _ecosystemClient
                    .GetActivationStatusAsync(cancellationToken)
                    .ConfigureAwait(false);
                isConnected = status.IsConnected;
                organizationId = status.IsConnected ? status.OrganizationId : null;
                if (status.InstallationId != Guid.Empty)
                {
                    installationId = status.InstallationId;
                }
            }
            catch
            {
                isConnected = false;
            }
        }

        return Ok(new HubSummaryResponseModel
        {
            HubVersion = summary.HubVersion,
            InstalledPackageCount = summary.InstalledPackageCount,
            ActivePackageCount = summary.ActivePackageCount,
            WarningPackageCount = summary.WarningPackageCount,
            ErrorPackageCount = summary.ErrorPackageCount,
            DisabledPackageCount = summary.DisabledPackageCount,
            PortalBaseUrl = portalBase,
            IsConnected = isConnected,
            ConnectionAvailable = HttpUmbfyEcosystemClient.IsEnabled(_ecosystemOptions),
            CanConnect = !isConnected && HttpUmbfyEcosystemClient.IsEnabled(_ecosystemOptions) && HubAccessEvaluator.CanConnect(user),
            OrganizationId = isConnected ? organizationId ?? _ecosystemOptions.OrganizationId : null,
            InstallationId = isConnected ? installationId : null,
            PortalLicensesUrl = BuildPortalUrl(portalBase, "/licenses"),
            PortalUpdatesUrl = BuildPortalUrl(portalBase, "/installations"),
            PortalSupportUrl = BuildPortalUrl(portalBase, "/support"),
            PortalInstallationsUrl = BuildPortalUrl(portalBase, "/installations"),
            // Classified with the same rule the packages use to decide a host needs no licence, so
            // "this is a development machine" means one thing across the whole product.
            IsDevelopmentHost = UmbfyLicenseHosts.IsDevelopment(HttpContext?.Request.Host.Host),
        });
    }

    [HttpPost("activation/start")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubActivationStartResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> StartActivation(
        [FromBody] HubActivationStartRequestModel? request,
        CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanConnect(user))
        {
            return Forbid();
        }

        if (!HttpUmbfyEcosystemClient.IsEnabled(_ecosystemOptions))
        {
            return BadRequest(new { error = "Connecting is turned off on this site (UMBFY:Ecosystem:Enabled)." });
        }

        // The first thing this site ever sends to the platform, and only because someone pressed Connect.
        if (!await _registrar.EnsureRegisteredAsync(cancellationToken).ConfigureAwait(false))
        {
            return BadRequest(new
            {
                error = "This site could not be registered with UMBFY. Check that the server can reach "
                    + $"{_ecosystemOptions.BaseUrl} and try again; the Umbraco log has the details.",
            });
        }

        UmbfyActivationStartResult result = await _ecosystemClient
            .StartActivationAsync(
                new UmbfyActivationStartRequest
                {
                    // The address the administrator is using is the best guess at the site's domain; the portal
                    // shows it on the confirmation page and the customer can change it there.
                    DisplayName = string.IsNullOrWhiteSpace(request?.DisplayName) ? Request.Host.Host : request.DisplayName,
                    Domain = string.IsNullOrWhiteSpace(request?.Domain) ? Request.Host.Host : request.Domain,
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded || string.IsNullOrWhiteSpace(result.ActivationUrl))
        {
            return BadRequest(new { error = result.Message });
        }

        return Ok(new HubActivationStartResponseModel
        {
            ActivationRequestId = result.ActivationRequestId,
            ActivationUrl = result.ActivationUrl,
            ExpiresUtc = result.ExpiresUtc,
            Status = result.Status,
        });
    }

    [HttpGet("activation/status")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubActivationStatusResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetActivationStatus(CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        UmbfyActivationStatusDto status = await _ecosystemClient
            .GetActivationStatusAsync(cancellationToken)
            .ConfigureAwait(false);

        return Ok(new HubActivationStatusResponseModel
        {
            InstallationId = status.InstallationId,
            OrganizationId = status.OrganizationId,
            IsConnected = status.IsConnected,
            Status = status.Status,
            PendingExpiresUtc = status.PendingExpiresUtc,
        });
    }

    [HttpGet("configuration")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubConfigurationListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetConfigurationPackages()
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        bool canConfigure = HubAccessEvaluator.CanConfigure(user);
        IReadOnlyList<UmbfyPackageInfo> packages = _configurationCatalog.GetConfigurablePackages();
        return Ok(new HubConfigurationListResponseModel
        {
            Items = packages.Select(package => new HubConfigurationListItemResponseModel
            {
                PackageId = package.Id,
                Name = package.Name,
                Description = package.Description,
                Icon = package.Icon,
                CanConfigure = canConfigure,
            }).ToArray(),
            Total = packages.Count,
        });
    }

    [HttpGet("configuration/{packageId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubConfigurationDetailResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetConfiguration(string packageId, CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        IUmbfyPackageConfigurationProvider? provider = _configurationCatalog.GetProvider(packageId);
        if (provider is null)
        {
            return NotFound();
        }

        UmbfyPackageConfigurationDefinition definition = await provider.GetDefinitionAsync(cancellationToken);
        UmbfyPackageConfigurationValue values = await provider.GetAsync(cancellationToken);
        bool canConfigure = HubAccessEvaluator.CanConfigure(user);

        return Ok(new HubConfigurationDetailResponseModel
        {
            PackageId = definition.PackageId,
            Title = definition.Title,
            Description = definition.Description,
            CustomElement = definition.CustomElement,
            CanConfigure = canConfigure,
            Categories = definition.Categories.Select(MapCategory).ToArray(),
            Values = values.Values,
        });
    }

    [HttpPut("configuration/{packageId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(HubConfigurationDetailResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SaveConfiguration(
        string packageId,
        [FromBody] HubConfigurationSaveRequestModel request,
        CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        if (!HubAccessEvaluator.CanConfigure(user))
        {
            return Forbid();
        }

        IUmbfyPackageConfigurationProvider? provider = _configurationCatalog.GetProvider(packageId);
        if (provider is null)
        {
            return NotFound();
        }

        var configuration = new UmbfyPackageConfigurationValue
        {
            PackageId = packageId,
            Values = request.Values ?? new Dictionary<string, object?>(),
        };

        UmbfyConfigurationValidationResult validation = await provider.ValidateAsync(configuration, cancellationToken);
        if (!validation.IsValid)
        {
            return BadRequest(new
            {
                errors = validation.Errors.Select(error => new { key = error.Key, message = error.Message }).ToArray(),
            });
        }

        await provider.SaveAsync(configuration, cancellationToken);

        UmbfyPackageConfigurationDefinition definition = await provider.GetDefinitionAsync(cancellationToken);
        UmbfyPackageConfigurationValue values = await provider.GetAsync(cancellationToken);

        return Ok(new HubConfigurationDetailResponseModel
        {
            PackageId = definition.PackageId,
            Title = definition.Title,
            Description = definition.Description,
            CustomElement = definition.CustomElement,
            CanConfigure = true,
            Categories = definition.Categories.Select(MapCategory).ToArray(),
            Values = values.Values,
        });
    }


    private HubPackageResponseModel MapPackage(
        UmbfyPackageInfo package,
        UmbfyInstallationLicenseDto? license,
        UmbfyPackageUpdateEvaluationDto? update,
        bool updateStatusAvailable,
        DateTimeOffset? updateLastCheckedUtc)
    {
        HubPackageResponseModel model = HubPackageResponseModel.From(
            package,
            license,
            update,
            updateStatusAvailable,
            updateLastCheckedUtc);

        if (!string.IsNullOrWhiteSpace(model.ManageSubscriptionUrl))
        {
            return model;
        }

        // No subscription to manage means nobody has bought this package. Sending them to the licences
        // list shows an empty page to the one person most likely to want to buy, so point at the
        // product that sells it instead. The portal resolves the package id, because the product page
        // is addressed by product id and a package only knows its own id.
        string? portalBuy = BuildPortalUrl(
            NormalizePortalBaseUrl(_ecosystemOptions.PublicPortalBaseUrl),
            "/products/by-package/" + Uri.EscapeDataString(package.Id));
        if (string.IsNullOrWhiteSpace(portalBuy))
        {
            return model;
        }

        return new HubPackageResponseModel
        {
            Id = model.Id,
            Name = model.Name,
            Description = model.Description,
            Version = model.Version,
            Icon = model.Icon,
            DocumentationUrl = model.DocumentationUrl,
            Status = model.Status,
            Capabilities = model.Capabilities,
            LicenseStatus = model.LicenseStatus,
            LicensePlan = model.LicensePlan,
            ManageSubscriptionUrl = portalBuy,
            UpdateStatus = model.UpdateStatus,
            LatestCompatibleVersion = model.LatestCompatibleVersion,
            UpdateReason = model.UpdateReason,
            ReleaseNotesSummary = model.ReleaseNotesSummary,
            SecurityUpdateAvailable = model.SecurityUpdateAvailable,
            CriticalUpdateAvailable = model.CriticalUpdateAvailable,
            BreakingChange = model.BreakingChange,
            UpdateStatusAvailable = model.UpdateStatusAvailable,
            UpdateLastCheckedUtc = model.UpdateLastCheckedUtc,
        };
    }

    internal static string? NormalizePortalBaseUrl(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return null;
        }

        string trimmed = configured.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return null;
        }

        return trimmed;
    }

    private static string? BuildPortalUrl(string? portalBase, string path)
    {
        if (string.IsNullOrWhiteSpace(portalBase))
        {
            return null;
        }

        return portalBase.TrimEnd('/') + path;
    }

    private async Task<IReadOnlyDictionary<string, UmbfyInstallationLicenseDto>> LoadLicensesAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<UmbfyInstallationLicenseDto> licenses = await _ecosystemClient
                .GetInstallationLicensesAsync(cancellationToken)
                .ConfigureAwait(false);
            return licenses
                .Where(x => !string.IsNullOrWhiteSpace(x.PackageId))
                .GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    g => g.Key,
                    g => g.First(),
                    StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, UmbfyInstallationLicenseDto>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static IReadOnlyDictionary<string, UmbfyPackageUpdateEvaluationDto> IndexUpdates(
        UmbfyInstallationUpdatesDto updates) =>
        updates.Packages
            .Where(x => !string.IsNullOrWhiteSpace(x.PackageId))
            .GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    private IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;

    private static HubConfigurationCategoryResponseModel MapCategory(UmbfyConfigurationCategory category) =>
        new()
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            Fields = category.Fields.Select(field => new HubConfigurationFieldResponseModel
            {
                Key = field.Key,
                Label = field.Label,
                Description = field.Description,
                Type = field.Type.ToString(),
                Required = field.Required,
                ReadOnly = field.ReadOnly,
                Sensitive = field.Sensitive,
                Min = field.Min,
                Max = field.Max,
                Options = field.Options?.Select(option => new HubConfigurationSelectOptionResponseModel
                {
                    Value = option.Value,
                    Label = option.Label,
                }).ToArray(),
            }).ToArray(),
        };
}
