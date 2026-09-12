using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminAuthService : IAdminAuthService
{
    private readonly EcosystemDbContext _db;
    private readonly ICredentialHasher _hasher;
    private readonly IAdminTokenService _tokens;
    private readonly IAdminAuditService _audit;
    private readonly EcosystemAdminOptions _options;

    public AdminAuthService(
        EcosystemDbContext db,
        ICredentialHasher hasher,
        IAdminTokenService tokens,
        IAdminAuditService audit,
        IOptions<EcosystemAdminOptions> options)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<AdminAuthResponseDto?> LoginAsync(
        string email,
        string password,
        string? ip,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        string normalized = NormalizeEmail(email);
        UmbfyOperator? op = await _db.UmbfyOperators
            .FirstOrDefaultAsync(x => x.Email == normalized, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (op is null)
        {
            await _audit.WriteAsync(
                    null,
                    normalized,
                    "Admin.Login",
                    "Operator",
                    null,
                    AdminAuditOutcome.Failed,
                    reason: "UnknownAccount",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return null;
        }

        if (IsLockedOut(op, now))
        {
            await _audit.WriteAsync(
                    op.Id,
                    op.Email,
                    "Admin.Login",
                    "Operator",
                    op.Id.ToString("D"),
                    AdminAuditOutcome.Denied,
                    reason: "Locked",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return null;
        }

        if (op.Status == OperatorStatus.Disabled)
        {
            await _audit.WriteAsync(
                    op.Id,
                    op.Email,
                    "Admin.Login",
                    "Operator",
                    op.Id.ToString("D"),
                    AdminAuditOutcome.Denied,
                    reason: "Disabled",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return null;
        }

        if (!_hasher.Verify(password, op.PasswordHash, op.PasswordSalt))
        {
            await RegisterFailedLoginAsync(op, cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (_hasher.NeedsRehash(op.PasswordHash))
        {
            (string hash, string salt) = _hasher.Hash(password);
            op.PasswordHash = hash;
            op.PasswordSalt = salt;
        }

        op.FailedLoginCount = 0;
        op.LockoutEndUtc = null;
        if (op.Status == OperatorStatus.Locked)
        {
            op.Status = OperatorStatus.Active;
        }

        op.LastLoginUtc = now;
        op.UpdatedUtc = now;

        AdminAuthResponseDto result = IssueSession(op, ip, userAgent);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                op.Id,
                op.Email,
                "Admin.Login",
                "Operator",
                op.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return result;
    }

    public async Task<AdminAuthResponseDto?> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        string hash = HashRefreshToken(refreshToken);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        OperatorAuthSession? session = await _db.OperatorAuthSessions
            .Include(x => x.Operator)
            .FirstOrDefaultAsync(x => x.RefreshTokenHash == hash, cancellationToken)
            .ConfigureAwait(false);

        if (session?.Operator is null || !session.IsActive)
        {
            return null;
        }

        UmbfyOperator op = session.Operator;
        if (!op.CanAuthenticate || IsLockedOut(op, now))
        {
            session.RevokedUtc = now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        session.RevokedUtc = now;
        AdminAuthResponseDto result = IssueSession(op, session.CreatedIp, session.UserAgent);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    public async Task LogoutAsync(Guid sessionId, Guid operatorId, CancellationToken cancellationToken = default)
    {
        OperatorAuthSession? session = await _db.OperatorAuthSessions
            .FirstOrDefaultAsync(x => x.Id == sessionId && x.OperatorId == operatorId, cancellationToken)
            .ConfigureAwait(false);
        if (session is null || session.RevokedUtc is not null)
        {
            return;
        }

        session.RevokedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        UmbfyOperator? op = await _db.UmbfyOperators
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == operatorId, cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                op?.Email,
                "Admin.Logout",
                "OperatorSession",
                sessionId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminOperatorDto?> GetMeAsync(Guid operatorId, CancellationToken cancellationToken = default)
    {
        UmbfyOperator? op = await _db.UmbfyOperators
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == operatorId, cancellationToken)
            .ConfigureAwait(false);
        return op is null ? null : MapOperator(op);
    }

    private async Task RegisterFailedLoginAsync(UmbfyOperator op, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        op.FailedLoginCount += 1;
        op.UpdatedUtc = now;
        int maxAttempts = Math.Clamp(_options.MaxFailedLoginAttempts, 3, 20);
        if (op.FailedLoginCount >= maxAttempts)
        {
            int lockoutMinutes = Math.Clamp(_options.LockoutMinutes, 1, 1440);
            op.LockoutEndUtc = now.AddMinutes(lockoutMinutes);
            op.Status = OperatorStatus.Locked;
            await _audit.WriteAsync(
                    op.Id,
                    op.Email,
                    "Admin.Lockout",
                    "Operator",
                    op.Id.ToString("D"),
                    AdminAuditOutcome.Succeeded,
                    reason: "MaxFailedAttempts",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                op.Id,
                op.Email,
                "Admin.Login",
                "Operator",
                op.Id.ToString("D"),
                AdminAuditOutcome.Failed,
                reason: "InvalidPassword",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private AdminAuthResponseDto IssueSession(UmbfyOperator op, string? ip, string? userAgent)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string refreshRaw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var session = new OperatorAuthSession
        {
            Id = Guid.NewGuid(),
            OperatorId = op.Id,
            RefreshTokenHash = HashRefreshToken(refreshRaw),
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(Math.Clamp(_options.RefreshTokenDays, 1, 30)),
            CreatedIp = Truncate(ip, 64),
            UserAgent = Truncate(userAgent, 512),
        };
        _db.OperatorAuthSessions.Add(session);

        string accessToken = _tokens.CreateAccessToken(
            op.Id,
            op.Email,
            op.Role,
            op.SecurityStamp,
            out DateTimeOffset expiresUtc);

        return new AdminAuthResponseDto
        {
            OperatorId = op.Id,
            Email = op.Email,
            DisplayName = op.DisplayName,
            Role = op.Role.ToString(),
            AccessToken = accessToken,
            RefreshToken = refreshRaw,
            AccessTokenExpiresUtc = expiresUtc,
            SessionId = session.Id,
        };
    }

    private static AdminOperatorDto MapOperator(UmbfyOperator op) => new()
    {
        Id = op.Id,
        Email = op.Email,
        DisplayName = op.DisplayName,
        Role = op.Role.ToString(),
        Status = op.Status.ToString(),
        LastLoginUtc = op.LastLoginUtc,
    };

    private static bool IsLockedOut(UmbfyOperator op, DateTimeOffset now) =>
        op.Status == OperatorStatus.Locked
        || (op.LockoutEndUtc is not null && op.LockoutEndUtc > now);

    internal static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    private static string HashRefreshToken(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}
