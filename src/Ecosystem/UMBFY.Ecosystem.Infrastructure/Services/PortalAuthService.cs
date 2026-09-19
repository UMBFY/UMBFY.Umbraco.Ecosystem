using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Domain.Security;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalAuthService : IPortalAuthService
{
    private readonly EcosystemDbContext _db;
    private readonly ICredentialHasher _hasher;
    private readonly IPortalTokenService _tokens;
    private readonly IPortalSecurityTokenService _securityTokens;
    private readonly IEmailSender _email;
    private readonly ISecurityAuditLogger _audit;
    private readonly INotificationPublisher _notifications;
    private readonly EcosystemPortalOptions _options;
    private readonly ILogger<PortalAuthService> _logger;

    public PortalAuthService(
        EcosystemDbContext db,
        ICredentialHasher hasher,
        IPortalTokenService tokens,
        IPortalSecurityTokenService securityTokens,
        IEmailSender email,
        ISecurityAuditLogger audit,
        INotificationPublisher notifications,
        IOptions<EcosystemPortalOptions> options,
        ILogger<PortalAuthService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _tokens = tokens ?? throw new ArgumentNullException(nameof(tokens));
        _securityTokens = securityTokens ?? throw new ArgumentNullException(nameof(securityTokens));
        _email = email ?? throw new ArgumentNullException(nameof(email));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PortalRegisterResult> RegisterAsync(
        PortalRegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string email = NormalizeEmail(request.Email);
        string displayName = request.DisplayName.Trim();
        string organizationName = request.OrganizationName.Trim();

        ValidateRegistration(email, displayName, organizationName, request.Password);

        if (await _db.PortalUsers.AnyAsync(x => x.Email == email, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("An account with that email already exists.");
        }

        if (!_email.IsConfigured)
        {
            throw new InvalidOperationException(
                "Email delivery is not configured. Registration cannot complete without verification email capability.");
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
            SecurityStamp = PortalUser.CreateSecurityStamp(),
            Status = PortalUserStatus.PendingVerification,
            PasswordChangedUtc = now,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = organizationName,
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

        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        try
        {
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken)
                    .ConfigureAwait(false);
                _db.PortalUsers.Add(user);
                _db.Organizations.Add(organization);
                _db.OrganizationMemberships.Add(membership);
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("An account with that email already exists.");
        }

        string rawToken = await _securityTokens
            .IssueAsync(
                user.Id,
                PortalSecurityTokenPurpose.EmailVerification,
                TimeSpan.FromHours(Math.Clamp(_options.EmailVerificationHours, 1, 168)),
                cancellationToken)
            .ConfigureAwait(false);

        await SendVerificationEmailAsync(user.Email, rawToken, cancellationToken).ConfigureAwait(false);
        await TryPublishAsync(
            new NotificationPublishRequest(
                NotificationEventTypes.EmailVerificationRequested,
                $"EmailVerification:{user.Id:N}:{DateTimeOffset.UtcNow:yyyyMMddHHmm}",
                OrganizationId: organization.Id,
                UserId: user.Id,
                PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { SyncSent = true })),
            cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.AccountRegistered,
                UserId = user.Id,
                Email = user.Email,
            },
            cancellationToken).ConfigureAwait(false);

        return new PortalRegisterResult
        {
            UserId = user.Id,
            Email = user.Email,
            Status = user.Status.ToString(),
            VerificationRequired = true,
        };
    }

    public async Task<PortalLoginOutcome> LoginAsync(
        PortalLoginRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string email = NormalizeEmail(request.Email);
        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Email == email, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (user is null)
        {
            await _audit.WriteAsync(
                new SecurityAuditEvent
                {
                    Category = SecurityAuditCategories.LoginFailed,
                    Email = email,
                    Detail = "UnknownAccount",
                    IpAddress = request.IpAddress,
                },
                cancellationToken).ConfigureAwait(false);
            return PortalLoginOutcome.Fail(PortalLoginFailureReason.InvalidCredentials);
        }

        bool passwordValid = _hasher.Verify(request.Password, user.PasswordHash, user.PasswordSalt);
        if (!passwordValid)
        {
            // Do not disclose Suspended/Disabled/Pending via wrong-password responses.
            if (user.Status is not (PortalUserStatus.Suspended or PortalUserStatus.Disabled))
            {
                await RegisterFailedLoginAsync(user, request.IpAddress, cancellationToken).ConfigureAwait(false);
                if (user.IsLockedOut(DateTimeOffset.UtcNow) || user.Status == PortalUserStatus.Locked)
                {
                    return PortalLoginOutcome.Fail(PortalLoginFailureReason.Locked);
                }
            }
            else
            {
                await _audit.WriteAsync(
                    new SecurityAuditEvent
                    {
                        Category = SecurityAuditCategories.LoginFailed,
                        UserId = user.Id,
                        Email = user.Email,
                        Detail = "InvalidCredentials",
                        IpAddress = request.IpAddress,
                    },
                    cancellationToken).ConfigureAwait(false);
            }

            return PortalLoginOutcome.Fail(PortalLoginFailureReason.InvalidCredentials);
        }

        // Correct password: explicit pending verification; suspended/disabled stay generic.
        if (user.Status == PortalUserStatus.PendingVerification)
        {
            return PortalLoginOutcome.Fail(PortalLoginFailureReason.EmailVerificationRequired);
        }

        if (user.Status is PortalUserStatus.Suspended or PortalUserStatus.Disabled)
        {
            await _audit.WriteAsync(
                new SecurityAuditEvent
                {
                    Category = SecurityAuditCategories.LoginFailed,
                    UserId = user.Id,
                    Email = user.Email,
                    Detail = user.Status.ToString(),
                    IpAddress = request.IpAddress,
                },
                cancellationToken).ConfigureAwait(false);
            return PortalLoginOutcome.Fail(PortalLoginFailureReason.InvalidCredentials);
        }

        if (user.IsLockedOut(now))
        {
            return PortalLoginOutcome.Fail(PortalLoginFailureReason.Locked);
        }

        if (!PortalAccountRules.MayAuthenticate(user.Status, user.LockoutEndUtc, now))
        {
            return PortalLoginOutcome.Fail(PortalLoginFailureReason.InvalidCredentials);
        }

        if (_hasher.NeedsRehash(user.PasswordHash))
        {
            (string hash, string salt) = _hasher.Hash(request.Password);
            user.PasswordHash = hash;
            user.PasswordSalt = salt;
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        if (user.Status == PortalUserStatus.Locked)
        {
            user.Status = PortalUserStatus.Active;
        }

        user.LastLoginUtc = now;
        user.UpdatedUtc = now;

        PortalAuthResult auth = await IssueSessionAsync(user, request.UserAgent, request.IpAddress, cancellationToken)
            .ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.LoginSucceeded,
                UserId = user.Id,
                Email = user.Email,
                IpAddress = request.IpAddress,
            },
            cancellationToken).ConfigureAwait(false);
        return PortalLoginOutcome.Ok(auth);
    }

    public async Task<PortalUserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        PortalUser? user = await _db.PortalUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        return user is null ? null : MapUser(user);
    }

    public async Task<bool> VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default)
    {
        Guid? userId = await _securityTokens
            .ConsumeAsync(email, token, PortalSecurityTokenPurpose.EmailVerification, cancellationToken)
            .ConfigureAwait(false);
        if (userId is null)
        {
            return false;
        }

        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Id == userId.Value, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return false;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        user.EmailVerifiedUtc = now;
        if (user.Status == PortalUserStatus.PendingVerification)
        {
            user.Status = PortalUserStatus.Active;
        }

        user.UpdatedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await TryPublishAsync(
            new NotificationPublishRequest(
                NotificationEventTypes.EmailVerified,
                $"EmailVerified:{user.Id:N}",
                UserId: user.Id),
            cancellationToken).ConfigureAwait(false);
        await TryPublishAsync(
            new NotificationPublishRequest(
                NotificationEventTypes.Welcome,
                $"Welcome:{user.Id:N}",
                UserId: user.Id),
            cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.EmailVerified,
                UserId = user.Id,
                Email = user.Email,
            },
            cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default)
    {
        string normalized = NormalizeEmail(email);
        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Email == normalized, cancellationToken)
            .ConfigureAwait(false);

        // Always succeed semantically for enumeration protection.
        if (user is null || user.Status != PortalUserStatus.PendingVerification || !_email.IsConfigured)
        {
            return;
        }

        string rawToken = await _securityTokens
            .IssueAsync(
                user.Id,
                PortalSecurityTokenPurpose.EmailVerification,
                TimeSpan.FromHours(Math.Clamp(_options.EmailVerificationHours, 1, 168)),
                cancellationToken)
            .ConfigureAwait(false);
        await SendVerificationEmailAsync(user.Email, rawToken, cancellationToken).ConfigureAwait(false);
        await TryPublishAsync(
            new NotificationPublishRequest(
                NotificationEventTypes.EmailVerificationRequested,
                $"EmailVerificationResend:{user.Id:N}:{DateTimeOffset.UtcNow:yyyyMMddHHmmss}",
                UserId: user.Id,
                PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { SyncSent = true })),
            cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.EmailVerificationResent,
                UserId = user.Id,
                Email = user.Email,
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default)
    {
        string normalized = NormalizeEmail(email);
        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Email == normalized, cancellationToken)
            .ConfigureAwait(false);

        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.PasswordResetRequested,
                UserId = user?.Id,
                Email = normalized,
            },
            cancellationToken).ConfigureAwait(false);

        if (user is null || user.Status is PortalUserStatus.Disabled or PortalUserStatus.Suspended)
        {
            return;
        }

        if (!_email.IsConfigured)
        {
            _logger.LogWarning("Password reset requested but email delivery is not configured.");
            return;
        }

        string rawToken = await _securityTokens
            .IssueAsync(
                user.Id,
                PortalSecurityTokenPurpose.PasswordReset,
                TimeSpan.FromHours(Math.Clamp(_options.PasswordResetHours, 1, 24)),
                cancellationToken)
            .ConfigureAwait(false);
        await SendPasswordResetEmailAsync(user.Email, rawToken, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> ResetPasswordAsync(
        PortalResetPasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!PortalPasswordPolicy.IsValid(request.NewPassword, out string? error))
        {
            throw new ArgumentException(error);
        }

        Guid? userId = await _securityTokens
            .ConsumeAsync(request.Email, request.Token, PortalSecurityTokenPurpose.PasswordReset, cancellationToken)
            .ConfigureAwait(false);
        if (userId is null)
        {
            return false;
        }

        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Id == userId.Value, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return false;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = _hasher.Hash(request.NewPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.PasswordChangedUtc = now;
        user.SecurityStamp = PortalUser.CreateSecurityStamp();
        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        if (user.Status == PortalUserStatus.Locked)
        {
            user.Status = user.EmailVerifiedUtc is null
                ? PortalUserStatus.PendingVerification
                : PortalUserStatus.Active;
        }

        user.UpdatedUtc = now;
        await RevokeAllSessionsInternalAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.PasswordResetCompleted,
                UserId = user.Id,
                Email = user.Email,
            },
            cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        PortalChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!PortalPasswordPolicy.IsValid(request.NewPassword, out string? error))
        {
            throw new ArgumentException(error);
        }

        PortalUser user = await _db.PortalUsers
            .FirstAsync(x => x.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        if (!_hasher.Verify(request.CurrentPassword, user.PasswordHash, user.PasswordSalt))
        {
            throw new UnauthorizedAccessException("Current password is incorrect.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = _hasher.Hash(request.NewPassword);
        user.PasswordHash = hash;
        user.PasswordSalt = salt;
        user.PasswordChangedUtc = now;
        user.SecurityStamp = PortalUser.CreateSecurityStamp();
        user.UpdatedUtc = now;
        await RevokeAllSessionsInternalAsync(user.Id, now, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.PasswordChanged,
                UserId = user.Id,
                Email = user.Email,
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<PortalAuthResult?> RefreshAsync(
        PortalRefreshRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return null;
        }

        string hash = HashRefreshToken(request.RefreshToken);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        PortalAuthSession? session = await _db.PortalAuthSessions
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.RefreshTokenHash == hash, cancellationToken)
            .ConfigureAwait(false);
        if (session?.User is null || !session.IsActive(now))
        {
            return null;
        }

        PortalUser user = session.User;
        if (session.SecurityStamp != user.SecurityStamp
            || !PortalAccountRules.MayAuthenticate(user.Status, user.LockoutEndUtc, now))
        {
            session.RevokedUtc = now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        // Rotate refresh token.
        session.RevokedUtc = now;
        PortalAuthResult result = await IssueSessionAsync(user, request.UserAgent, request.IpAddress, cancellationToken)
            .ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    public async Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        PortalAuthSession? session = await _db.PortalAuthSessions
            .FirstOrDefaultAsync(x => x.Id == sessionId && x.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (session is null || session.RevokedUtc is not null)
        {
            return;
        }

        session.RevokedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.SessionRevoked,
                UserId = userId,
                Detail = sessionId.ToString("D"),
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task RevokeOtherSessionsAsync(
        Guid userId,
        Guid currentSessionId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<PortalAuthSession> sessions = await _db.PortalAuthSessions
            .Where(x => x.UserId == userId && x.Id != currentSessionId && x.RevokedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (PortalAuthSession session in sessions)
        {
            session.RevokedUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.SessionRevoked,
                UserId = userId,
                Detail = "Others",
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task RevokeAllSessionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        PortalUser? user = await _db.PortalUsers
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        user.SecurityStamp = PortalUser.CreateSecurityStamp();
        user.UpdatedUtc = now;
        await RevokeAllSessionsInternalAsync(userId, now, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.SessionRevoked,
                UserId = userId,
                Detail = "All",
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PortalSessionDto>> ListSessionsAsync(
        Guid userId,
        Guid? currentSessionId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        // Filter ExpiresUtc client-side: SQLite cannot translate DateTimeOffset comparisons.
        List<PortalAuthSession> sessions = await _db.PortalAuthSessions
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.RevokedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return sessions
            .Where(x => x.ExpiresUtc > now)
            .OrderByDescending(x => x.LastSeenUtc ?? x.CreatedUtc)
            .Select(x => new PortalSessionDto
            {
                Id = x.Id,
                CreatedUtc = x.CreatedUtc,
                ExpiresUtc = x.ExpiresUtc,
                LastSeenUtc = x.LastSeenUtc,
                UserAgent = x.UserAgent,
                IsCurrent = currentSessionId == x.Id,
            })
            .ToList();
    }

    private async Task RegisterFailedLoginAsync(
        PortalUser user,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        user.FailedLoginCount += 1;
        user.UpdatedUtc = now;
        int maxAttempts = Math.Clamp(_options.MaxFailedLoginAttempts, 3, 20);
        if (user.FailedLoginCount >= maxAttempts)
        {
            int lockoutMinutes = Math.Clamp(_options.LockoutMinutes, 1, 1440);
            user.LockoutEndUtc = now.AddMinutes(lockoutMinutes);
            user.Status = PortalUserStatus.Locked;
            await _audit.WriteAsync(
                new SecurityAuditEvent
                {
                    Category = SecurityAuditCategories.AccountLocked,
                    UserId = user.Id,
                    Email = user.Email,
                    IpAddress = ipAddress,
                },
                cancellationToken).ConfigureAwait(false);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
            new SecurityAuditEvent
            {
                Category = SecurityAuditCategories.LoginFailed,
                UserId = user.Id,
                Email = user.Email,
                Detail = "InvalidPassword",
                IpAddress = ipAddress,
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<PortalAuthResult> IssueSessionAsync(
        PortalUser user,
        string? userAgent,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string refreshRaw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var session = new PortalAuthSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            RefreshTokenHash = HashRefreshToken(refreshRaw),
            SecurityStamp = user.SecurityStamp,
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(Math.Clamp(_options.RefreshTokenDays, 1, 90)),
            LastSeenUtc = now,
            UserAgent = Truncate(userAgent, 512),
            IpAddress = Truncate(ipAddress, 64),
        };
        _db.PortalAuthSessions.Add(session);

        string accessToken = _tokens.CreateAccessToken(
            user.Id,
            user.Email,
            user.SecurityStamp,
            out DateTimeOffset expiresUtc);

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

        return new PortalAuthResult
        {
            UserId = user.Id,
            Email = user.Email,
            DisplayName = user.DisplayName,
            AccessToken = accessToken,
            ExpiresUtc = expiresUtc,
            DefaultOrganizationId = defaultOrgId,
            RefreshToken = refreshRaw,
            SessionId = session.Id,
            SecurityStamp = user.SecurityStamp,
        };
    }

    private async Task RevokeAllSessionsInternalAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<PortalAuthSession> sessions = await _db.PortalAuthSessions
            .Where(x => x.UserId == userId && x.RevokedUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (PortalAuthSession session in sessions)
        {
            session.RevokedUtc = now;
        }
    }

    private async Task SendVerificationEmailAsync(string email, string rawToken, CancellationToken cancellationToken)
    {
        string baseUrl = string.IsNullOrWhiteSpace(_options.PublicPortalBaseUrl)
            ? "http://localhost:5175"
            : _options.PublicPortalBaseUrl.TrimEnd('/');
        string link =
            $"{baseUrl}/account/verify-email?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(rawToken)}";
        await _email.SendAsync(
            new EmailMessage
            {
                To = email,
                Subject = "Verify your UMBFY account",
                PlainTextBody =
                    $"Welcome to UMBFY.\n\nVerify your email by opening this link:\n{link}\n\nIf you did not create an account, ignore this message.",
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task SendPasswordResetEmailAsync(string email, string rawToken, CancellationToken cancellationToken)
    {
        string baseUrl = string.IsNullOrWhiteSpace(_options.PublicPortalBaseUrl)
            ? "http://localhost:5175"
            : _options.PublicPortalBaseUrl.TrimEnd('/');
        string link =
            $"{baseUrl}/account/reset-password?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(rawToken)}";
        await _email.SendAsync(
            new EmailMessage
            {
                To = email,
                Subject = "Reset your UMBFY password",
                PlainTextBody =
                    $"A password reset was requested for your UMBFY account.\n\nReset your password:\n{link}\n\nIf you did not request this, ignore this message.",
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task TryPublishAsync(NotificationPublishRequest request, CancellationToken cancellationToken)
    {
        try
        {
            await _notifications.PublishAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed publishing notification {EventType} DedupeKey={DedupeKey}",
                request.EventType,
                request.DedupeKey);
        }
    }

    private static void ValidateRegistration(
        string email,
        string displayName,
        string organizationName,
        string password)
    {
        if (string.IsNullOrWhiteSpace(email)
            || email.Length > PortalUser.EmailMaxLength
            || !email.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("A valid email address is required.");
        }

        if (string.IsNullOrWhiteSpace(displayName)
            || displayName.Length < 2
            || displayName.Length > PortalUser.DisplayNameMaxLength)
        {
            throw new ArgumentException("Display name must be between 2 and 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(organizationName)
            || organizationName.Length < 2
            || organizationName.Length > PortalUser.OrganizationNameMaxLength)
        {
            throw new ArgumentException("Organization name must be between 2 and 200 characters.");
        }

        if (!PortalPasswordPolicy.IsValid(password, out string? error))
        {
            throw new ArgumentException(error);
        }
    }

    private static PortalUserDto MapUser(PortalUser user) => new()
    {
        Id = user.Id,
        Email = user.Email,
        DisplayName = user.DisplayName,
        Status = user.Status.ToString(),
        EmailVerified = user.IsEmailVerified,
        EmailVerifiedUtc = user.EmailVerifiedUtc,
        PasswordChangedUtc = user.PasswordChangedUtc,
        CreatedUtc = user.CreatedUtc,
        LastLoginUtc = user.LastLoginUtc,
    };

    internal static string NormalizeEmail(string email) =>
        email.Trim().ToLowerInvariant();

    private static string HashRefreshToken(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : value.Length <= max ? value : value[..max];
}
