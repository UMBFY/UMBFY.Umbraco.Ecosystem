using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Seeding;

/// <summary>Optional demo portal user. Never runs unless explicitly enabled for Development/Test.</summary>
public static class PortalDemoSeeder
{
    public const string DemoEmail = "demo@umbfy.local";
    public const string DemoPassword = "DemoPassword12!";

    public static async Task SeedAsync(
        EcosystemDbContext db,
        ICredentialHasher hasher,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(hasher);

        string email = DemoEmail;
        if (await db.PortalUsers.AnyAsync(x => x.Email == email, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = hasher.Hash(DemoPassword);
        var user = new PortalUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = "Demo User",
            PasswordHash = hash,
            PasswordSalt = salt,
            SecurityStamp = PortalUser.CreateSecurityStamp(),
            Status = PortalUserStatus.Active,
            EmailVerifiedUtc = now,
            PasswordChangedUtc = now,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = "Demo Organization",
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        db.PortalUsers.Add(user);
        db.Organizations.Add(organization);
        db.OrganizationMemberships.Add(new OrganizationMembership
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            UserId = user.Id,
            Role = OrganizationMembershipRole.Owner,
            CreatedUtc = now,
        });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger?.LogInformation("Seeded portal demo user {Email}", email);
    }
}
