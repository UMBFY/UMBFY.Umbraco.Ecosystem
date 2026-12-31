using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

internal interface IWorkflowEmailTransport
{
    string? ConfiguredFrom { get; }
    Task SendAsync(WorkflowEmailMessage message, CancellationToken cancellationToken);
}

// No notification handlers or pickup directory: use the native direct SMTP path only.
// The native sender does not expose cancellation; await its result, never detach a send.
internal sealed class NativeWorkflowEmailTransport(IEmailSender sender, IOptionsMonitor<GlobalSettings> globals) : IWorkflowEmailTransport
{
    public string? ConfiguredFrom
    {
        get
        {
            GlobalSettings settings = globals.CurrentValue;
            return settings.IsSmtpServerConfigured && !settings.IsPickupDirectoryLocationConfigured && sender.IsEmailConfigured()
                ? settings.Smtp?.From : null;
        }
    }

    public async Task SendAsync(WorkflowEmailMessage message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(ConfiguredFrom, message.From, StringComparison.Ordinal))
            throw new InvalidOperationException("Inqivo email transport unavailable.");

        var native = new EmailMessage(message.From, message.To, null, null, null, message.Subject, message.Body, false, null);
        await sender.SendAsync(native, "InqivoWorkflow", enableNotification: false, expires: null).ConfigureAwait(false);
    }
}

internal sealed class WorkflowEmailDelivery(IConfiguration configuration, IWorkflowEmailTransport transport)
{
    internal WorkflowEmailPolicy? GetPolicy(Guid root) =>
        WorkflowProcessorSettings.ReadEnabledSites(configuration).Contains(root)
            ? WorkflowEmailPolicy.Read(configuration, root, transport.ConfiguredFrom) : null;

    internal async Task<bool> SendAsync(WorkflowEmailMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await transport.SendAsync(message, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception)
        {
            // Failure may have occurred after SMTP acceptance. Never retry or retain transport exception details.
            return false;
        }
    }
}
