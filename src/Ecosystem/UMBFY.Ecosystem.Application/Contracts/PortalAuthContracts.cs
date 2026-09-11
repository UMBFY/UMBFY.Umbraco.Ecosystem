namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class PortalRegisterRequest
{
    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string Password { get; init; }

    public required string OrganizationName { get; init; }
}

public sealed class PortalLoginRequest
{
    public required string Email { get; init; }

    public required string Password { get; init; }

    public string? UserAgent { get; init; }

    public string? IpAddress { get; init; }
}

public sealed class PortalAuthResult
{
    public required Guid UserId { get; init; }

    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string AccessToken { get; init; }

    public required DateTimeOffset ExpiresUtc { get; init; }

    public required Guid DefaultOrganizationId { get; init; }

    public required string RefreshToken { get; init; }

    public required Guid SessionId { get; init; }

    public required string SecurityStamp { get; init; }
}

public sealed class PortalRegisterResult
{
    public required Guid UserId { get; init; }

    public required string Email { get; init; }

    public required string Status { get; init; }

    public required bool VerificationRequired { get; init; }
}

public enum PortalLoginFailureReason
{
    InvalidCredentials = 0,
    EmailVerificationRequired = 1,
    Locked = 2,
    Suspended = 3,
    Disabled = 4,
}

public sealed class PortalLoginOutcome
{
    public PortalAuthResult? Success { get; init; }

    public PortalLoginFailureReason? Failure { get; init; }

    public static PortalLoginOutcome Ok(PortalAuthResult result) => new() { Success = result };

    public static PortalLoginOutcome Fail(PortalLoginFailureReason reason) => new() { Failure = reason };
}

public sealed class PortalUserDto
{
    public required Guid Id { get; init; }

    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string Status { get; init; }

    public bool EmailVerified { get; init; }

    public DateTimeOffset? EmailVerifiedUtc { get; init; }

    public DateTimeOffset? PasswordChangedUtc { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastLoginUtc { get; init; }
}

public sealed class PortalSessionDto
{
    public required Guid Id { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }

    public DateTimeOffset? LastSeenUtc { get; init; }

    public string? UserAgent { get; init; }

    public bool IsCurrent { get; init; }
}

public sealed class PortalChangePasswordRequest
{
    public required string CurrentPassword { get; init; }

    public required string NewPassword { get; init; }
}

public sealed class PortalResetPasswordRequest
{
    public required string Email { get; init; }

    public required string Token { get; init; }

    public required string NewPassword { get; init; }
}

public sealed class PortalRefreshRequest
{
    public required string RefreshToken { get; init; }

    public string? UserAgent { get; init; }

    public string? IpAddress { get; init; }
}
