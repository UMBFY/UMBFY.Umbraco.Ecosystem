using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Hub.Api.Models;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.Ecosystem;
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

    public HubController(
        IUmbfyPackageRegistry registry,
        HubConfigurationCatalog configurationCatalog,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbfyEcosystemClient ecosystemClient,
        IUmbfyPackageUpdateService updateService)
    {
        _registry = registry;
        _configurationCatalog = configurationCatalog;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _ecosystemClient = ecosystemClient;
        _updateService = updateService;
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
                .Select(pkg => HubPackageResponseModel.From(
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
        return Ok(HubPackageResponseModel.From(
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
    public IActionResult GetSummary()
    {
        IUser? user = CurrentUser();
        if (!HubAccessEvaluator.CanViewHub(user))
        {
            return Unauthorized();
        }

        UmbfyHubSummary summary = UmbfyHubSummary.From(
            _registry,
            UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)));

        return Ok(new HubSummaryResponseModel
        {
            HubVersion = summary.HubVersion,
            InstalledPackageCount = summary.InstalledPackageCount,
            ActivePackageCount = summary.ActivePackageCount,
            WarningPackageCount = summary.WarningPackageCount,
            ErrorPackageCount = summary.ErrorPackageCount,
            DisabledPackageCount = summary.DisabledPackageCount,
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
