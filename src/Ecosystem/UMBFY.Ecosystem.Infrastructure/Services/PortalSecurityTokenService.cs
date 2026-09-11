using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalSecurityTokenService : IPortalSecurityTokenService
{
    private readonly EcosystemDbContext _db;
    private readonly ILogger<PortalSecurityTokenService> _logger;

    public PortalSecurityTokenService(EcosystemDbContext db, ILogger<PortalSecurityTokenService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<string> IssueAsync(
        Guid userId,
        PortalSecurityTokenPurpose purpose,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<PortalSecurityToken> active = await _db.PortalSecurityTokens
            .Where(x => x.UserId == userId && x.Purpose == purpose && x.ConsumedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (PortalSecurityToken existing in active)
        {
            existing.ConsumedUtc = now;
        }

        string raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        _db.PortalSecurityTokens.Add(new PortalSecurityToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Purpose = purpose,
            TokenHash = HashToken(raw),
            CreatedUtc = now,
            ExpiresUtc = now.Add(lifetime),
        });
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "Issued portal security token purpose {Purpose} for user {UserId}",
            purpose,
            userId);
        return raw;
    }

    public async Task<Guid?> ConsumeAsync(
        string email,
        string rawToken,
        PortalSecurityTokenPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        string normalized = email.Trim().ToLowerInvariant();
        string hash = HashToken(rawToken.Trim());
        DateTimeOffset now = DateTimeOffset.UtcNow;

        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Email == normalized, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return null;
        }

        PortalSecurityToken? token = await _db.PortalSecurityTokens
            .Where(x => x.UserId == user.Id && x.Purpose == purpose && x.TokenHash == hash)
            .OrderByDescending(x => x.CreatedUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (token is null || !token.IsActive(now))
        {
            return null;
        }

        token.ConsumedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return user.Id;
    }

    internal static string HashToken(string rawToken)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }
}
