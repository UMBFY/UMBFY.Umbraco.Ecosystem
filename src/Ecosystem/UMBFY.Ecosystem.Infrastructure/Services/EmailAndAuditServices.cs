using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class DevelopmentEmailSender : IEmailSender
{
    private readonly ILogger<DevelopmentEmailSender> _logger;

    public DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool IsConfigured => true;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        // Never log token query values; log only destination + subject.
        _logger.LogInformation(
            "DEV EMAIL to {To} subject {Subject} (body length {Length})",
            message.To,
            message.Subject,
            message.PlainTextBody?.Length ?? 0);
        LastMessage = message;
        try
        {
            // Local/dev convenience for manual verification flows; never used in production provider.
            File.WriteAllText(
                Path.Combine(Path.GetTempPath(), "umbfy-dev-email-last.txt"),
                $"To: {message.To}\nSubject: {message.Subject}\n\n{message.PlainTextBody}");
        }
        catch
        {
            // best effort
        }

        return Task.CompletedTask;
    }

    /// <summary>Test hook for capturing the last message in-process.</summary>
    public static EmailMessage? LastMessage { get; set; }
}

public sealed class UnconfiguredEmailSender : IEmailSender
{
    public bool IsConfigured => false;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(
            "Email delivery is not configured. Set Ecosystem:Email:Provider for Production.");
}

public sealed class SecurityAuditLogger : ISecurityAuditLogger
{
    private readonly ILogger<SecurityAuditLogger> _logger;

    public SecurityAuditLogger(ILogger<SecurityAuditLogger> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task WriteAsync(SecurityAuditEvent auditEvent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        _logger.LogInformation(
            "SecurityAudit {Category} UserId={UserId} Email={Email} Detail={Detail} Ip={Ip} At={At}",
            auditEvent.Category,
            auditEvent.UserId,
            auditEvent.Email,
            auditEvent.Detail,
            auditEvent.IpAddress,
            auditEvent.AtUtc);
        return Task.CompletedTask;
    }
}

public static class EcosystemEmailSenderFactory
{
    public static IEmailSender Create(IServiceProvider services, IOptions<EcosystemEmailOptions> options)
    {
        string provider = options.Value.Provider?.Trim() ?? string.Empty;
        if (string.Equals(provider, "Development", StringComparison.OrdinalIgnoreCase)
            || string.Equals(provider, "Dev", StringComparison.OrdinalIgnoreCase)
            || string.Equals(provider, "Test", StringComparison.OrdinalIgnoreCase))
        {
            return services.GetRequiredService<DevelopmentEmailSender>();
        }

        return new UnconfiguredEmailSender();
    }
}
