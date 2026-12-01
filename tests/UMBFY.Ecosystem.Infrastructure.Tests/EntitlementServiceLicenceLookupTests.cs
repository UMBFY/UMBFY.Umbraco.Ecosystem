using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>
/// One installation, several licences.
/// </summary>
/// <remarks>
/// <para>
/// A licence covers one package, so a site with Starter Kit, Media Order and Collaboration licensed
/// holds three. The licence lookups here were keyed by installation alone, so a second licence threw
/// <see cref="ArgumentException"/> ("An item with the same key has already been added") and the
/// endpoint returned 500. Every product detail page in the Portal calls this, so the whole catalogue
/// became unreachable at once, and a bundle purchase guarantees the second licence — one purchase
/// issues a licence per included package against the same site.
/// </para>
/// <para>
/// Reproduced against the real API before fixing: two licence rows on one installation were enough to
/// turn <c>GET /api/portal/v1/organizations/{id}/entitlements</c> into a 500.
/// </para>
/// </remarks>
public sealed class EntitlementServiceLicenceLookupTests : IAsyncLifetime
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OrgId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ProductId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid InstallationId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private SqliteConnection? _connection;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        await using EcosystemDbContext db = NewContext();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task Listing_survives_several_licences_on_one_installation()
    {
        Guid starterKit = await SeedAsync("UMBFY.Umbraco.StarterKit");
        Guid mediaOrder = await SeedAsync("UMBFY.Umbraco.MediaOrder");

        IReadOnlyList<PortalEntitlementDto> result = await NewService()
            .ListByOrgAsync(UserId, OrgId);

        Assert.Equal(2, result.Count);

        // Each assignment must carry its own package's licence, not whichever one the dictionary
        // happened to keep. Showing another package's status would be worse than showing none.
        foreach (Guid entitlementId in new[] { starterKit, mediaOrder })
        {
            PortalEntitlementDto dto = Assert.Single(result, x => x.Id == entitlementId);
            PortalEntitlementAssignmentDto assignment = Assert.Single(dto.Assignments);
            Assert.NotNull(assignment.LicenseId);

            await using EcosystemDbContext db = NewContext();
            License licence = await db.Licenses.AsNoTracking()
                .SingleAsync(x => x.Id == assignment.LicenseId!.Value);
            Assert.Equal(entitlementId, licence.EntitlementId);
        }
    }

    [Fact]
    public async Task Detail_reads_the_licence_for_its_own_entitlement()
    {
        // A unique index on (EntitlementId, InstallationId) means one entitlement can hold at most one
        // licence per site, so a duplicate there is impossible. What the detail path must get right is
        // reading its own entitlement's licence while the organisation holds others on the same site.
        Guid starterKit = await SeedAsync("UMBFY.Umbraco.StarterKit");
        Guid mediaOrder = await SeedAsync("UMBFY.Umbraco.MediaOrder");

        PortalEntitlementDto? dto = await NewService().GetAsync(UserId, OrgId, mediaOrder);

        Assert.NotNull(dto);
        PortalEntitlementAssignmentDto assignment = Assert.Single(dto!.Assignments);
        Assert.NotNull(assignment.LicenseId);

        await using EcosystemDbContext db = NewContext();
        License licence = await db.Licenses.AsNoTracking()
            .SingleAsync(x => x.Id == assignment.LicenseId!.Value);
        Assert.Equal(mediaOrder, licence.EntitlementId);
        Assert.NotEqual(starterKit, licence.EntitlementId);
    }

    [Fact]
    public async Task Unassigned_licences_do_not_collide_with_each_other()
    {
        Guid entitlementId = await SeedAsync("UMBFY.Umbraco.StarterKit");

        // These carried no installation and were previously all keyed to Guid.Empty, so a second one
        // threw. They can never match an assignment, so they must simply be ignored.
        await using (EcosystemDbContext seed = NewContext())
        {
            for (int i = 0; i < 2; i++)
            {
                seed.Licenses.Add(new License
                {
                    Id = Guid.NewGuid(),
                    OrganizationId = OrgId,
                    ProductId = ProductId,
                    EntitlementId = entitlementId,
                    InstallationId = null,
                    PackageId = "UMBFY.Umbraco.StarterKit",
                    Status = LicenseStatus.Active,
                    ValidFromUtc = DateTimeOffset.UtcNow,
                    CreatedUtc = DateTimeOffset.UtcNow,
                    UpdatedUtc = DateTimeOffset.UtcNow,
                });
            }

            await seed.SaveChangesAsync();
        }

        PortalEntitlementDto? dto = await NewService().GetAsync(UserId, OrgId, entitlementId);

        Assert.NotNull(dto);
        Assert.Single(dto!.Assignments);
    }

    /// <summary>Adds a product (once), an entitlement, its assignment to the shared installation, and its licence.</summary>
    private async Task<Guid> SeedAsync(string packageId)
    {
        Guid entitlementId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await using EcosystemDbContext db = NewContext();

        if (!await db.Products.AnyAsync(x => x.Id == ProductId))
        {
            db.Organizations.Add(new Organization
            {
                Id = OrgId,
                Name = "Repro customer",
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            db.Products.Add(new Product
            {
                Id = ProductId,
                Code = "bundle",
                Sku = "UMB-BUNDLE",
                Name = "UMBFY Bundle",
                Status = ProductCatalogStatus.Active,
                PackageId = packageId,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            db.Installations.Add(new Installation
            {
                Id = InstallationId,
                OrganizationId = OrgId,
                InstallationKey = Guid.NewGuid(),
                Environment = InstallationEnvironment.Production,
                Status = InstallationStatus.Active,
                DisplayName = "Customer site",
                CredentialHash = "hash",
                CredentialSalt = "salt",
                CreatedUtc = now,
            });
        }

        db.Entitlements.Add(new Entitlement
        {
            Id = entitlementId,
            OrganizationId = OrgId,
            ProductId = ProductId,
            SourceType = EntitlementSourceType.ManualGrant,
            SourceId = entitlementId,
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            InstallationLimit = 5,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        db.EntitlementAssignments.Add(new EntitlementAssignment
        {
            Id = Guid.NewGuid(),
            EntitlementId = entitlementId,
            OrganizationId = OrgId,
            InstallationId = InstallationId,
            AssignedUtc = now,
            CreatedUtc = now,
        });
        db.Licenses.Add(new License
        {
            Id = Guid.NewGuid(),
            OrganizationId = OrgId,
            ProductId = ProductId,
            EntitlementId = entitlementId,
            InstallationId = InstallationId,
            PackageId = packageId,
            Status = LicenseStatus.Active,
            ValidFromUtc = now,
            CreatedUtc = now,
            UpdatedUtc = now,
        });

        await db.SaveChangesAsync();
        return entitlementId;
    }

    private EcosystemDbContext NewContext()
    {
        DbContextOptions<EcosystemDbContext> options =
            new DbContextOptionsBuilder<EcosystemDbContext>()
                .UseSqlite(_connection!)
                .Options;
        return new EcosystemDbContext(options);
    }

    private EntitlementService NewService() =>
        new(NewContext(), new AlwaysAMember(), new UnusedLicenceIssuance());

    private sealed class AlwaysAMember : IPortalAuthorizationService
    {
        public Task<bool> EnsureMembershipAsync(
            Guid userId,
            Guid organizationId,
            OrganizationMembershipRole? minRole = null,
            CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    /// <summary>These tests read; issuing is covered elsewhere.</summary>
    private sealed class UnusedLicenceIssuance : ILicenseIssuanceService
    {
        public Task<PortalCommerceLicenseDto> EnsureLicenseForAssignmentAsync(
            Guid entitlementAssignmentId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Not used by these tests.");
    }
}
