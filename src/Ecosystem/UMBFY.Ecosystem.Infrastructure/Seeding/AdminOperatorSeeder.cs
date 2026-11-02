using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Seeding;

/// <summary>Optional demo SuperAdmin operator. Never runs unless explicitly enabled for Development/Test.</summary>
public static class AdminOperatorSeeder
{
    public const string DemoEmail = "ops@umbfy.local";
    public const string DemoPassword = "OpsPassword12!";

    public static async Task SeedAsync(
        EcosystemDbContext db,
        ICredentialHasher hasher,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(hasher);

        string email = DemoEmail;
        if (await db.UmbfyOperators.AnyAsync(x => x.Email == email, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = hasher.Hash(DemoPassword);
        db.UmbfyOperators.Add(new UmbfyOperator
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = "UMBFY Operations",
            PasswordHash = hash,
            PasswordSalt = salt,
            Role = OperatorRole.SuperAdmin,
            Status = OperatorStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = now,
            UpdatedUtc = now,
        });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        logger?.LogInformation("Seeded admin operator {Email}", email);
    }
}
