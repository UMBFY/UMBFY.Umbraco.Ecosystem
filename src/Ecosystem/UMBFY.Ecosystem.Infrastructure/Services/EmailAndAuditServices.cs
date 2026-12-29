using System.Collections.Concurrent;
using System.Net;
using System.Net.Mail;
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
        Record(message);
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

    private const int MaxRecipients = 1024;
    private static readonly ConcurrentDictionary<string, EmailMessage> LastByRecipient = new(StringComparer.OrdinalIgnoreCase);
    private static EmailMessage? _lastMessage;

    /// <summary>
    /// Test hook: the last message sent in-process, to anyone. Background work (the commercial outbox) also sends
    /// email, so a test that waits for a particular message should use <see cref="LastMessageTo"/>. Setting this to
    /// <c>null</c> also forgets the per-recipient messages.
    /// </summary>
    public static EmailMessage? LastMessage
    {
        get => _lastMessage;
        set
        {
            _lastMessage = value;
            if (value is null)
            {
                LastByRecipient.Clear();
            }
        }
    }

    /// <summary>Test hook: the last message sent in-process to <paramref name="to"/> (case-insensitive), if any.</summary>
    public static EmailMessage? LastMessageTo(string to) =>
        LastByRecipient.TryGetValue(to.Trim(), out EmailMessage? message) ? message : null;

    private static void Record(EmailMessage message)
    {
        _lastMessage = message;
        if (string.IsNullOrWhiteSpace(message.To))
        {
            return;
        }

        // Development only, but a long-running dev host should not grow without bound.
        if (LastByRecipient.Count >= MaxRecipients)
        {
            LastByRecipient.Clear();
        }

        LastByRecipient[message.To.Trim()] = message;
    }
}

public sealed class UnconfiguredEmailSender : IEmailSender
{
    public bool IsConfigured => false;

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException(
            "Email delivery is not configured. Set Ecosystem:Email:Provider for Production.");
}

/// <summary>SMTP delivery for staging/production when <c>Ecosystem:Email:Provider=Smtp</c>.</summary>
public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EcosystemEmailOptions _options;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EcosystemEmailOptions> options, ILogger<SmtpEmailSender> logger)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.SmtpHost)
        && !string.IsNullOrWhiteSpace(_options.FromAddress);

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "SMTP email is not configured. Set Ecosystem:Email:SmtpHost and FromAddress.");
        }

        using var client = new SmtpClient(_options.SmtpHost!, _options.SmtpPort)
        {
            EnableSsl = _options.SmtpEnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };
        if (!string.IsNullOrWhiteSpace(_options.SmtpUsername))
        {
            client.Credentials = new NetworkCredential(_options.SmtpUsername, _options.SmtpPassword);
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(_options.FromAddress, _options.FromName),
            Subject = message.Subject,
            Body = string.IsNullOrWhiteSpace(message.HtmlBody) ? message.PlainTextBody : message.HtmlBody,
            IsBodyHtml = !string.IsNullOrWhiteSpace(message.HtmlBody),
        };
        mail.To.Add(message.To);
        if (!string.IsNullOrWhiteSpace(message.HtmlBody)
            && !string.IsNullOrWhiteSpace(message.PlainTextBody))
        {
            mail.AlternateViews.Add(
                AlternateView.CreateAlternateViewFromString(message.PlainTextBody, null, "text/plain"));
        }

        await client.SendMailAsync(mail, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "SMTP email sent to {To} subject {Subject}",
            message.To,
            message.Subject);
    }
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

        if (string.Equals(provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            return services.GetRequiredService<SmtpEmailSender>();
        }

        return new UnconfiguredEmailSender();
    }
}
