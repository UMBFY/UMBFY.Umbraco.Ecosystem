using System.Text;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class NotificationTemplateRenderer : INotificationTemplateRenderer
{
    private readonly EcosystemPortalOptions _portal;
    private readonly EcosystemEmailOptions _email;

    public NotificationTemplateRenderer(
        IOptions<EcosystemPortalOptions> portal,
        IOptions<EcosystemEmailOptions> email)
    {
        _portal = portal?.Value ?? throw new ArgumentNullException(nameof(portal));
        _email = email?.Value ?? throw new ArgumentNullException(nameof(email));
    }

    public NotificationRenderedTemplate Render(string templateKey, IReadOnlyDictionary<string, string?> model)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateKey);
        model ??= new Dictionary<string, string?>();

        string portalBase = string.IsNullOrWhiteSpace(_portal.PublicPortalBaseUrl)
            ? "https://portal.umbfy.com"
            : _portal.PublicPortalBaseUrl.TrimEnd('/');
        string supportUrl = string.IsNullOrWhiteSpace(_email.SupportUrl)
            ? $"{portalBase}/support"
            : _email.SupportUrl.Trim();
        string docsUrl = string.IsNullOrWhiteSpace(_email.DocsUrl)
            ? "https://docs.umbfy.com"
            : _email.DocsUrl.Trim();

        var enriched = new Dictionary<string, string?>(model, StringComparer.OrdinalIgnoreCase)
        {
            ["PortalBaseUrl"] = portalBase,
            ["SupportUrl"] = supportUrl,
            ["DocsUrl"] = docsUrl,
            ["Brand"] = "UMBFY",
        };

        (string subject, string headline, string body) = ContentFor(templateKey, enriched);
        string ctaUrl = enriched.GetValueOrDefault("CtaUrl") ?? portalBase;
        string ctaLabel = enriched.GetValueOrDefault("CtaLabel") ?? "Open portal";

        string plain = UmbfyEmailLayout.BuildPlain(headline, body, ctaLabel, ctaUrl, supportUrl, docsUrl);
        string html = UmbfyEmailLayout.BuildHtml(headline, body, ctaLabel, ctaUrl, supportUrl, docsUrl);
        return new NotificationRenderedTemplate
        {
            Subject = subject,
            PlainTextBody = plain,
            HtmlBody = html,
        };
    }

    private static (string Subject, string Headline, string Body) ContentFor(
        string templateKey,
        IReadOnlyDictionary<string, string?> m)
    {
        string org = m.GetValueOrDefault("OrganizationName") ?? "your organization";
        string days = m.GetValueOrDefault("DaysRemaining") ?? "soon";
        string package = m.GetValueOrDefault("PackageId") ?? "a package";
        string version = m.GetValueOrDefault("Version") ?? string.Empty;
        string title = m.GetValueOrDefault("SupportTitle") ?? "your request";

        return templateKey.ToLowerInvariant() switch
        {
            "welcome" => (
                "Welcome to UMBFY",
                "Welcome to UMBFY",
                "Your email is verified and your account is ready. Finish onboarding in the portal to connect an installation and activate a license."),
            "email-verification" => (
                "Verify your UMBFY account",
                "Verify your email",
                "Confirm your email address to activate your UMBFY account. Use the link below — it expires soon."),
            "email-verified" => (
                "Email verified",
                "Email verified",
                "Thanks — your email is confirmed. You can sign in and continue setup."),
            "trial-started" => (
                "Your UMBFY trial has started",
                "Trial started",
                $"A trial for {org} is now active. Explore products and connect an installation before the trial ends."),
            "trial-ending" => (
                "Your UMBFY trial ends soon",
                "Trial ending soon",
                $"The trial for {org} ends in {days} day(s). Convert to a paid plan to keep access."),
            "trial-expired" => (
                "Your UMBFY trial has ended",
                "Trial ended",
                $"The trial for {org} has ended. Choose a plan to restore access."),
            "trial-converted" => (
                "Welcome aboard — trial converted",
                "Trial converted",
                $"The trial for {org} was converted to a paid subscription."),
            "subscription-started" => (
                "Subscription started",
                "Subscription started",
                $"A subscription for {org} is now active."),
            "payment-failed" => (
                "Payment failed",
                "Payment failed",
                $"We could not collect payment for {org}. Update your payment method to avoid interruption."),
            "grace-started" => (
                "Billing grace period started",
                "Grace period started",
                $"Access for {org} is in a grace period while we retry payment. Update billing details soon."),
            "grace-ending" => (
                "Billing grace period ending soon",
                "Grace period ending",
                $"The billing grace period for {org} ends soon. Update payment to avoid suspension."),
            "payment-recovered" => (
                "Payment recovered",
                "Payment recovered",
                $"Payment for {org} succeeded and access is restored."),
            "entitlement-suspended" => (
                "Access suspended for non-payment",
                "Access suspended",
                $"Entitlements for {org} were suspended after the grace period ended. Update billing to restore access."),
            "license-issued" => (
                "License issued",
                "License issued",
                $"A license was issued for {org}."),
            "license-activated" => (
                "License activated",
                "License activated",
                $"A license for {org} is now active on an installation."),
            "critical-update" => (
                "Critical update available",
                "Critical update available",
                $"A critical update for {package}{(string.IsNullOrWhiteSpace(version) ? "" : $" ({version})")} is available. Update as soon as possible."),
            "security-update" => (
                "Security update available",
                "Security update available",
                $"A security update for {package}{(string.IsNullOrWhiteSpace(version) ? "" : $" ({version})")} is available. Update promptly."),
            "update-available" => (
                "Package update available",
                "Update available",
                $"An update for {package} is available in the portal."),
            "support-created" => (
                "Support request received",
                "Support request received",
                $"We received your support request: {title}. We will follow up in the portal."),
            "support-reply" => (
                "New reply on your support request",
                "Support reply",
                $"There is a new reply on {title}. Open the portal to read it."),
            "support-status" => (
                "Support request status updated",
                "Support status updated",
                $"The status of {title} was updated."),
            "support-resolved" => (
                "Support request resolved",
                "Support resolved",
                $"{title} was marked resolved."),
            _ => (
                $"UMBFY notification: {templateKey}",
                "UMBFY notification",
                m.GetValueOrDefault("Message") ?? "You have a new notification from UMBFY."),
        };
    }
}

public static class UmbfyEmailLayout
{
    public static string BuildPlain(
        string headline,
        string body,
        string ctaLabel,
        string ctaUrl,
        string supportUrl,
        string docsUrl)
    {
        var sb = new StringBuilder();
        sb.AppendLine("UMBFY");
        sb.AppendLine();
        sb.AppendLine(headline);
        sb.AppendLine();
        sb.AppendLine(body);
        sb.AppendLine();
        sb.AppendLine($"{ctaLabel}: {ctaUrl}");
        sb.AppendLine();
        sb.AppendLine($"Support: {supportUrl}");
        sb.AppendLine($"Docs: {docsUrl}");
        sb.AppendLine();
        sb.AppendLine("— The UMBFY team");
        return sb.ToString();
    }

    public static string BuildHtml(
        string headline,
        string body,
        string ctaLabel,
        string ctaUrl,
        string supportUrl,
        string docsUrl)
    {
        string esc(string s) => System.Net.WebUtility.HtmlEncode(s);
        return $"""
<!DOCTYPE html>
<html><head><meta charset="utf-8" /></head>
<body style="margin:0;padding:0;background:#0f172a;font-family:Segoe UI,Helvetica,Arial,sans-serif;color:#e2e8f0;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background:linear-gradient(160deg,#0f172a,#1e293b);padding:32px 16px;">
    <tr><td align="center">
      <table role="presentation" width="560" cellspacing="0" cellpadding="0" style="background:#111827;border:1px solid #334155;border-radius:12px;overflow:hidden;">
        <tr><td style="padding:24px 28px;background:#0b1220;border-bottom:1px solid #334155;">
          <div style="font-size:20px;font-weight:700;letter-spacing:0.04em;color:#38bdf8;">UMBFY</div>
        </td></tr>
        <tr><td style="padding:28px;">
          <h1 style="margin:0 0 12px;font-size:22px;color:#f8fafc;">{esc(headline)}</h1>
          <p style="margin:0 0 20px;line-height:1.55;color:#cbd5e1;">{esc(body)}</p>
          <p style="margin:0 0 24px;">
            <a href="{esc(ctaUrl)}" style="display:inline-block;background:#0284c7;color:#fff;text-decoration:none;padding:10px 18px;border-radius:8px;font-weight:600;">{esc(ctaLabel)}</a>
          </p>
          <p style="margin:0;font-size:13px;color:#94a3b8;">
            <a href="{esc(supportUrl)}" style="color:#7dd3fc;">Support</a>
            &nbsp;·&nbsp;
            <a href="{esc(docsUrl)}" style="color:#7dd3fc;">Docs</a>
          </p>
        </td></tr>
      </table>
    </td></tr>
  </table>
</body></html>
""";
    }
}
