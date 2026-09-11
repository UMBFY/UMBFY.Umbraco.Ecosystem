using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalAuthService : IPortalAuthService
{
    private readonly EcosystemDbContext _db;
    private readonly ICredentialHasher _hasher;
    private readonly IPortalTokenService _tokens;

    public PortalAuthService(
        EcosystemDbContext db,
        ICredentialHasher hasher,
        IPortalTokenService tokens)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
    }

    public async Task<PortalAuthResult> RegisterAsync(
        PortalRegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string email = NormalizeEmail(request.Email);
        string displayName = request.DisplayName.Trim();
        if (string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(displayName)
            || string.IsNullOrWhiteSpace(request.Password)
            || request.Password.Length < 8)
        {
            throw new ArgumentException("Email, display name, and password (min 8 chars) are required.");
        }

        bool exists = await _db.PortalUsers
            .AnyAsync(x => x.Email == email, cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            throw new InvalidOperationException("An account with that email already exists.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = _hasher.Hash(request.Password);
        var user = new PortalUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            DisplayName = displayName,
            PasswordHash = hash,
            PasswordSalt = salt,
            Status = PortalUserStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
            LastLoginUtc = now,
        };

        string orgName = string.IsNullOrWhiteSpace(request.OrganizationName)
            ? $"{displayName}'s Organization"
            : request.OrganizationName.Trim();

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = orgName,
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        var membership = new OrganizationMembership
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            UserId = user.Id,
            Role = OrganizationMembershipRole.Owner,
            CreatedUtc = now,
        };

        _db.PortalUsers.Add(user);
        _db.Organizations.Add(organization);
        _db.OrganizationMemberships.Add(membership);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        string token = _tokens.CreateAccessToken(user.Id, user.Email, out DateTimeOffset expiresUtc);
        return new PortalAuthResult
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            AccessToken = token,
            ExpiresUtc = expiresUtc,
            DefaultOrganizationId = organization.Id,
        };
    }

    public async Task<PortalAuthResult?> LoginAsync(
        PortalLoginRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string email = NormalizeEmail(request.Email);
        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Email == email, cancellationToken)
            .ConfigureAwait(false);
        if (user is null || !user.CanAuthenticate)
        {
            return null;
        }

        if (!_hasher.Verify(request.Password, user.PasswordHash, user.PasswordSalt))
        {
            return null;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        user.LastLoginUtc = now;
        user.UpdatedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        List<OrganizationMembership> memberships = await _db.OrganizationMemberships
            .AsNoTracking()
            .Where(x => x.UserId == user.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Guid defaultOrgId = memberships
            .OrderByDescending(x => x.Role)
            .ThenBy(x => x.CreatedUtc)
            .Select(x => x.OrganizationId)
            .FirstOrDefault();

        string token = _tokens.CreateAccessToken(user.Id, user.Email, out DateTimeOffset expiresUtc);
        return new PortalAuthResult
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            AccessToken = token,
            ExpiresUtc = expiresUtc,
            DefaultOrganizationId = defaultOrgId,
        };
    }

    public async Task<PortalUserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        PortalUser? user = await _db.PortalUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        return user is null ? null : Map(user);
    }

    private static PortalUserDto Map(PortalUser user) => new()
    {
        Id = user.Id,
        Email = user.Email,
        DisplayName = user.DisplayName,
        Status = user.Status.ToString(),
        CreatedUtc = user.CreatedUtc,
        LastLoginUtc = user.LastLoginUtc,
    };

    internal static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();
}
