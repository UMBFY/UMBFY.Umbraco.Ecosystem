using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalAuthService
{
    Task<PortalRegisterResult> RegisterAsync(PortalRegisterRequest request, CancellationToken cancellationToken = default);

    Task<PortalLoginOutcome> LoginAsync(PortalLoginRequest request, CancellationToken cancellationToken = default);

    Task<PortalUserDto?> GetUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<bool> VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default);

    Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default);

    Task RequestPasswordResetAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> ResetPasswordAsync(PortalResetPasswordRequest request, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(Guid userId, PortalChangePasswordRequest request, CancellationToken cancellationToken = default);

    Task<PortalAuthResult?> RefreshAsync(PortalRefreshRequest request, CancellationToken cancellationToken = default);

    Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeOtherSessionsAsync(Guid userId, Guid currentSessionId, CancellationToken cancellationToken = default);

    Task RevokeAllSessionsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalSessionDto>> ListSessionsAsync(Guid userId, Guid? currentSessionId, CancellationToken cancellationToken = default);
}

public interface IPortalTokenService
{
    string CreateAccessToken(Guid userId, string email, string securityStamp, out DateTimeOffset expiresUtc);

    bool TryValidateSecurityStamp(string? tokenSecurityStamp, string currentSecurityStamp);
}

public interface IPortalSecurityTokenService
{
    Task<string> IssueAsync(
        Guid userId,
        PortalSecurityTokenPurpose purpose,
        TimeSpan lifetime,
        CancellationToken cancellationToken = default);

    Task<Guid?> ConsumeAsync(
        string email,
        string rawToken,
        PortalSecurityTokenPurpose purpose,
        CancellationToken cancellationToken = default);
}
