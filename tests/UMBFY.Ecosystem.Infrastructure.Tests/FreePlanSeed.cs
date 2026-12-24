using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>A linked website with one package that has a free plan.</summary>
internal sealed record FreePlanSeed(Guid OrganizationId, Guid ProductId, Guid FreePlanId, Guid InstallationId)
{
    public const string PackageId = "UMBFY.Umbraco.ContentStudio";
    public const string Key = "content-studio.pages";

    public static async Task<FreePlanSeed> CreateAsync(EcosystemDbContext db, int? limit = 5, bool linked = true)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        FreePlanSeed seed = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        db.Organizations.Add(new Organization
        {
            Id = seed.OrganizationId,
            Name = "Free customer",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.Products.Add(new Product
        {
            Id = seed.ProductId,
            Code = "content-studio",
            Sku = "CONTENT-STUDIO",
            Name = "Content Studio",
            PackageId = PackageId,
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        if (linked)
        {
            Guid userId = Guid.NewGuid();
            db.PortalUsers.Add(new PortalUser
            {
                Id = userId,
                Email = $"{userId:N}@example.com",
                DisplayName = "Owner",
                PasswordHash = "hash",
                PasswordSalt = "salt",
                SecurityStamp = "stamp",
                Status = PortalUserStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            db.OrganizationMemberships.Add(new OrganizationMembership
            {
                Id = Guid.NewGuid(),
                OrganizationId = seed.OrganizationId,
                UserId = userId,
                Role = OrganizationMembershipRole.Owner,
                CreatedUtc = now,
            });
        }

        db.ProductPlans.Add(Plan(seed.FreePlanId, seed.ProductId, "Free", BillingType.Free, 1, limit));
        await db.SaveChangesAsync();
        await seed.AddInstallationAsync(db, "example.com", seed.InstallationId);
        return seed;
    }

    public async Task<Guid> AddInstallationAsync(EcosystemDbContext db, string? domain, Guid? id = null)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Installation installation = new()
        {
            Id = id ?? Guid.NewGuid(),
            OrganizationId = OrganizationId,
            InstallationKey = Guid.NewGuid(),
            DisplayName = domain,
            Domain = domain,
            Status = InstallationStatus.Active,
            CredentialHash = "hash",
            CredentialSalt = "salt",
            CreatedUtc = now,
            LastSeenUtc = now,
        };
        db.Installations.Add(installation);
        db.InstallationPackages.Add(new InstallationPackage
        {
            InstallationId = installation.Id,
            PackageId = PackageId,
            Version = "1.0.0",
            FirstSeenUtc = now,
            LastSeenUtc = now,
            ReportingStatus = InstallationPackageReportingStatus.Reported,
        });
        await db.SaveChangesAsync();
        return installation.Id;
    }

    /// <summary>A bought plan, with capacity for <paramref name="sites"/> and nothing assigned.</summary>
    public async Task<Guid> BuyAsync(EcosystemDbContext db, int sites = 1)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid planId = Guid.NewGuid();
        Guid entitlementId = Guid.NewGuid();
        db.ProductPlans.Add(Plan(planId, ProductId, "Pro", BillingType.Subscription, sites, limit: null));
        db.Entitlements.Add(new Entitlement
        {
            Id = entitlementId,
            OrganizationId = OrganizationId,
            ProductId = ProductId,
            PlanId = planId,
            SourceType = EntitlementSourceType.ManualGrant,
            SourceId = entitlementId,
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            InstallationLimit = sites,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
        return entitlementId;
    }

    /// <summary>What the outbox does after an assignment, without its notifications.</summary>
    public static async Task IssueLicencesAsync(EcosystemDbContext db)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var rows = await (
            from assignment in db.EntitlementAssignments
            join entitlement in db.Entitlements on assignment.EntitlementId equals entitlement.Id
            where !db.Licenses.Any(x => x.EntitlementId == entitlement.Id && x.InstallationId == assignment.InstallationId)
            select new { assignment.InstallationId, entitlement })
            .ToListAsync();
        foreach (var row in rows)
        {
            db.Licenses.Add(new License
            {
                Id = Guid.NewGuid(),
                OrganizationId = row.entitlement.OrganizationId,
                ProductId = row.entitlement.ProductId,
                EntitlementId = row.entitlement.Id,
                InstallationId = row.InstallationId,
                PlanId = row.entitlement.PlanId,
                PackageId = PackageId,
                Status = LicenseStatus.Active,
                ValidFromUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
        }

        await db.SaveChangesAsync();
    }

    private static ProductPlan Plan(Guid id, Guid productId, string name, BillingType type, int sites, int? limit) => new()
    {
        Id = id,
        ProductId = productId,
        Code = name.ToLowerInvariant(),
        Name = name,
        EntitlementType = name.ToLowerInvariant(),
        BillingType = type,
        BillingInterval = type == BillingType.Free ? BillingInterval.None : BillingInterval.Monthly,
        InstallationLimit = sites,
        Status = ProductPlanStatus.Active,
        AllowancesJson = limit is null ? null : $$"""{"{{Key}}":{{limit}}}""",
        CreatedUtc = DateTimeOffset.UtcNow,
        UpdatedUtc = DateTimeOffset.UtcNow,
    };
}
