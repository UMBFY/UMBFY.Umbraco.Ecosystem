using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Catalog;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Licensing;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>
/// Issues offline licence keys for products that license features per plan (the Starter Kit): the plan's features,
/// the customer's production domain(s), signed with the configured key (Azure Key Vault in production).
/// </summary>
public sealed class AdminLicenceKeyService : IAdminLicenceKeyService
{
    /// <summary>Always in a key's capabilities: the shared validator needs at least one, and packages ignore it.</summary>
    public const string CoreCapability = "umbfy.core";

    private const int MaxListed = 200;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly EcosystemDbContext _db;
    private readonly IAdminAuditService _audit;
    private readonly LicenceSignerProvider _signer;
    private readonly TimeProvider _time;

    public AdminLicenceKeyService(EcosystemDbContext db, IAdminAuditService audit, LicenceSignerProvider signer, TimeProvider time)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _signer = signer ?? throw new ArgumentNullException(nameof(signer));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    public async Task<AdminLicenceKeysDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var plans = await (
                from plan in _db.ProductPlans.AsNoTracking()
                join product in _db.Products.AsNoTracking() on plan.ProductId equals product.Id
                where plan.Status == ProductPlanStatus.Active && product.Status == ProductCatalogStatus.Active
                orderby product.Name, plan.Name
                select new { plan, product })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<AdminLicenceKeyPlanOptionDto> options = [];
        foreach (var row in plans)
        {
            IReadOnlyList<AdminCapabilityOptionDto> catalog = PackageCapabilityCatalog.For(row.product.PackageId);
            if (!PackageCapabilityCatalog.SupportsOfflineKeys(row.product.PackageId) || row.plan.BillingType == BillingType.Free)
            {
                continue; // offline keys are for paid plans of products that license features per plan
            }

            int optional = catalog.Count(c => !c.Core);
            IReadOnlyList<string>? chosen = AdminCatalogManagementService.DeserializeCapabilities(row.plan.CapabilitiesJson);
            options.Add(new AdminLicenceKeyPlanOptionDto
            {
                PlanId = row.plan.Id,
                ProductName = row.product.Name,
                PlanName = row.plan.Name,
                FeatureSummary = chosen is null ? "Every feature" : $"{chosen.Count} of {optional} features",
            });
        }

        // Keys are issued by hand, so the table stays small; sorted in memory because SQLite cannot order by DateTimeOffset.
        List<IssuedLicenceKey> issued = (await _db.IssuedLicenceKeys.AsNoTracking()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.IssuedUtc)
            .Take(MaxListed)
            .ToList();

        return new AdminLicenceKeysDto
        {
            CanIssue = _signer.Signer is not null,
            Problem = _signer.Problem,
            KeyId = _signer.Signer?.KeyId,
            SignerDescription = _signer.Description,
            Plans = options,
            CatalogPackageIds = PackageCapabilityCatalog.OfflineKeyPackageIds,
            Issued = await MapAsync(issued, cancellationToken).ConfigureAwait(false),
        };
    }

    public async Task<AdminIssuedLicenceKeyDto> IssueAsync(
        Guid operatorId,
        string operatorEmail,
        IssueAdminLicenceKeyRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ProductPlan plan = await _db.ProductPlans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PlanId, cancellationToken).ConfigureAwait(false)
                           ?? throw new ArgumentException("Choose a plan.", nameof(request));
        Product product = await _db.Products.AsNoTracking().FirstAsync(p => p.Id == plan.ProductId, cancellationToken).ConfigureAwait(false);
        if (plan.Status != ProductPlanStatus.Active || product.Status != ProductCatalogStatus.Active)
        {
            throw new ArgumentException("Keys can only be issued for an active plan of an active product.", nameof(request));
        }

        IReadOnlyList<AdminCapabilityOptionDto> catalog = PackageCapabilityCatalog.For(product.PackageId);
        if (!PackageCapabilityCatalog.SupportsOfflineKeys(product.PackageId) || string.IsNullOrWhiteSpace(product.PackageId))
        {
            throw new ArgumentException("This product does not support downloadable offline licence keys.", nameof(request));
        }

        IUmbfyLicenseSigner signer = _signer.Signer ?? throw new InvalidOperationException(_signer.Problem ?? "Licence signing is not configured.");

        string[] domains = request.Domains.Select(UmbfyLicenseHosts.NormalizeDomain).Where(d => d.Length > 0).Distinct().ToArray();
        if (domains.Length == 0 || domains.Any(d => !UmbfyLicenseHosts.IsLicensableDomain(d)))
        {
            throw new ArgumentException("Enter the production domain, e.g. example.com (local development hosts never need a licence).", nameof(request));
        }

        if (plan.BillingType == BillingType.Free)
        {
            throw new ArgumentException("A free plan needs a connected website, so it has no offline keys.", nameof(request));
        }

        if (plan.InstallationLimit > 0 && domains.Length > plan.InstallationLimit)
        {
            throw new ArgumentException(
                $"{plan.Name} covers {plan.InstallationLimit} domain{(plan.InstallationLimit == 1 ? string.Empty : "s")}, and {domains.Length} were entered. Remove some, or raise the number on the plan.",
                nameof(request));
        }

        string[] hosts = (request.NonProductionHosts ?? []).Select(UmbfyLicenseHosts.Normalize).Where(h => h.Length > 0).Distinct().ToArray();
        DateTimeOffset now = _time.GetUtcNow();
        if (request.ExpiresUtc <= now)
        {
            throw new ArgumentException("The end date must be in the future.", nameof(request));
        }

        if (request.OrganizationId is { } organizationId
            && !await _db.Organizations.AnyAsync(o => o.Id == organizationId, cancellationToken).ConfigureAwait(false))
        {
            throw new ArgumentException("The organization does not exist.", nameof(request));
        }

        // A plan without a feature list includes every feature of the product.
        IReadOnlyList<string> features = AdminCatalogManagementService.DeserializeCapabilities(plan.CapabilitiesJson)
                                         ?? catalog.Where(c => !c.Core).Select(c => c.Key).ToArray();
        string[] capabilities = features.Where(f => !string.Equals(f, CoreCapability, StringComparison.Ordinal)).Prepend(CoreCapability).ToArray();
        string licenceId = "lk-" + Guid.NewGuid().ToString("N")[..16];
        string? customer = string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim();

        string key = await UmbfyLicenseKeyWriter.WriteAsync(
                new UmbfyLicenseKeyRequest(product.PackageId, licenceId, plan.Name, capabilities, now, request.ExpiresUtc, customer, domains, hosts)
                {
                    SiteAllowance = plan.InstallationLimit > 0 ? plan.InstallationLimit : null,
                    Limits = AllowanceRules.Parse(plan.AllowancesJson),
                },
                signer,
                cancellationToken)
            .ConfigureAwait(false);

        IssuedLicenceKey row = new()
        {
            Id = Guid.NewGuid(),
            LicenceId = licenceId,
            ProductId = product.Id,
            PlanId = plan.Id,
            OrganizationId = request.OrganizationId,
            CustomerName = customer,
            DomainsJson = JsonSerializer.Serialize(domains, Json),
            NonProductionHostsJson = hosts.Length == 0 ? null : JsonSerializer.Serialize(hosts, Json),
            CapabilitiesJson = JsonSerializer.Serialize(capabilities, Json),
            KeyId = signer.KeyId,
            IssuedUtc = now,
            ExpiresUtc = request.ExpiresUtc,
            IssuedByOperatorId = operatorId,
            IssuedByEmail = operatorEmail,
            LicenceKey = key,
        };
        _db.IssuedLicenceKeys.Add(row);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "LicenceKeyIssued",
                "IssuedLicenceKey",
                row.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                detailJson: JsonSerializer.Serialize(new { licenceId, plan = plan.Name, domains, expiresUtc = request.ExpiresUtc, keyId = signer.KeyId }, Json),
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return (await MapAsync([row], cancellationToken).ConfigureAwait(false))[0];
    }

    private async Task<IReadOnlyList<AdminIssuedLicenceKeyDto>> MapAsync(IReadOnlyList<IssuedLicenceKey> rows, CancellationToken cancellationToken)
    {
        Guid[] planIds = rows.Select(r => r.PlanId).Distinct().ToArray();
        var names = await (
                from plan in _db.ProductPlans.AsNoTracking()
                join product in _db.Products.AsNoTracking() on plan.ProductId equals product.Id
                where planIds.Contains(plan.Id)
                select new { plan.Id, Plan = plan.Name, Product = product.Name })
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(r =>
        {
            string[] capabilities = JsonSerializer.Deserialize<string[]>(r.CapabilitiesJson, Json) ?? [];
            return new AdminIssuedLicenceKeyDto
            {
                Id = r.Id,
                LicenceId = r.LicenceId,
                ProductName = names.TryGetValue(r.PlanId, out var n) ? n.Product : "Product",
                PlanName = names.TryGetValue(r.PlanId, out var m) ? m.Plan : "Plan",
                CustomerName = r.CustomerName,
                Domains = JsonSerializer.Deserialize<string[]>(r.DomainsJson, Json) ?? [],
                NonProductionHosts = r.NonProductionHostsJson is null ? [] : JsonSerializer.Deserialize<string[]>(r.NonProductionHostsJson, Json) ?? [],
                FeatureCount = capabilities.Count(c => c != CoreCapability),
                KeyId = r.KeyId,
                IssuedUtc = r.IssuedUtc,
                ExpiresUtc = r.ExpiresUtc,
                IssuedByEmail = r.IssuedByEmail,
                LicenceKey = r.LicenceKey,
            };
        }).ToList();
    }
}
