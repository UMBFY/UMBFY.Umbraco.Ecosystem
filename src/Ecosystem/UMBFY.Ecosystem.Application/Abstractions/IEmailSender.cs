namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IEmailSender
{
    bool IsConfigured { get; }

    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class EmailMessage
{
    public required string To { get; init; }

    public required string Subject { get; init; }

    public required string PlainTextBody { get; init; }

    public string? HtmlBody { get; init; }
}

public interface ISecurityAuditLogger
{
    Task WriteAsync(SecurityAuditEvent auditEvent, CancellationToken cancellationToken = default);
}

public sealed class SecurityAuditEvent
{
    public required string Category { get; init; }

    public Guid? UserId { get; init; }

    public string? Email { get; init; }

    public string? Detail { get; init; }

    public string? IpAddress { get; init; }

    public DateTimeOffset AtUtc { get; init; } = DateTimeOffset.UtcNow;
}

public static class SecurityAuditCategories
{
    public const string AccountRegistered = "AccountRegistered";
    public const string EmailVerified = "EmailVerified";
    public const string EmailVerificationResent = "EmailVerificationResent";
    public const string LoginSucceeded = "LoginSucceeded";
    public const string LoginFailed = "LoginFailed";
    public const string AccountLocked = "AccountLocked";
    public const string PasswordResetRequested = "PasswordResetRequested";
    public const string PasswordResetCompleted = "PasswordResetCompleted";
    public const string PasswordChanged = "PasswordChanged";
    public const string SessionRevoked = "SessionRevoked";
    public const string OrganizationSwitched = "OrganizationSwitched";
    public const string RateLimited = "RateLimited";
}
