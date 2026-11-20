using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Seeding;

/// <summary>
/// Provisions the first SuperAdmin operator from configuration so a Production deployment can be
/// administered at all. Unlike <see cref="AdminOperatorSeeder"/> this runs in every environment,
/// but only while the operator table is empty: it can bootstrap an installation, never inject an
/// operator into a running one.
/// </summary>
public static class BootstrapOperatorSeeder
{
    public const int MinimumPasswordLength = 16;

    public static async Task<BootstrapOperatorResult> SeedAsync(
        EcosystemDbContext db,
        ICredentialHasher hasher,
        EcosystemAdminOptions options,
        ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(options);

        string email = options.BootstrapOperatorEmail?.Trim() ?? string.Empty;
        string password = options.BootstrapOperatorPassword ?? string.Empty;

        if (email.Length == 0 && password.Length == 0)
        {
            return BootstrapOperatorResult.NotConfigured;
        }

        if (email.Length == 0 || !email.Contains('@', StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Ecosystem:Admin:BootstrapOperatorEmail must be a valid email address when bootstrap provisioning is configured.");
        }

        if (password.Length < MinimumPasswordLength)
        {
            throw new InvalidOperationException(
                $"Ecosystem:Admin:BootstrapOperatorPassword must be at least {MinimumPasswordLength} characters.");
        }

        // Empty-table check only: once any operator exists, operator management is an in-app,
        // audited SuperAdmin action and this seeder must never write again.
        if (await db.UmbfyOperators.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            logger?.LogInformation(
                "Bootstrap operator skipped: operators already exist. Remove Ecosystem:Admin:BootstrapOperator* from configuration.");
            return BootstrapOperatorResult.SkippedOperatorsExist;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = hasher.Hash(password);
        db.UmbfyOperators.Add(new UmbfyOperator
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = string.IsNullOrWhiteSpace(options.BootstrapOperatorDisplayName)
                ? "UMBFY Operations"
                : options.BootstrapOperatorDisplayName.Trim(),
            PasswordHash = hash,
            PasswordSalt = salt,
            Role = OperatorRole.SuperAdmin,
            Status = OperatorStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = now,
            UpdatedUtc = now,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Two instances starting against the same fresh database both pass the empty-table check
            // above; the unique index on Email lets exactly one insert win. The loser must not fail
            // startup over a row that now exists, so drop its pending insert and re-check.
            db.ChangeTracker.Clear();
            if (await db.UmbfyOperators.AnyAsync(cancellationToken).ConfigureAwait(false))
            {
                logger?.LogInformation(
                    "Bootstrap operator already provisioned by another instance; nothing to do.");
                return BootstrapOperatorResult.SkippedOperatorsExist;
            }

            throw;
        }

        // Never log the password or the hash.
        logger?.LogWarning(
            "Provisioned bootstrap SuperAdmin operator {Email}. Sign in, change the password, then clear Ecosystem:Admin:BootstrapOperator* and redeploy.",
            email);

        return BootstrapOperatorResult.Created;
    }
}

public enum BootstrapOperatorResult
{
    NotConfigured = 0,
    Created = 1,
    SkippedOperatorsExist = 2,
}
