using System.Net.Mail;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>
/// A bug report or suggestion sent by a website that is not connected to UMBFY. The editor ticked "Also send this
/// report to UMBFY" for this one report; nothing else about the site is known (no installation, no organisation).
/// </summary>
public sealed class PublicSupportReportRequest
{
    /// <summary>The Hub's local id of the report: repeats return the first submission (idempotent).</summary>
    public Guid ClientSubmissionId { get; init; }

    public SupportSubmissionType Type { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public SupportSeverity? Severity { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    /// <summary>Installed UMBFY packages as <c>id@version</c>.</summary>
    public IReadOnlyList<string>? InstalledPackages { get; init; }

    /// <summary>Optional address the reporter gave so UMBFY can reply. Never required.</summary>
    public string? ContactEmail { get; init; }

    public bool DiagnosticsIncluded { get; init; }

    public string? DiagnosticsJson { get; init; }
}

/// <summary>Limits and validation of public reports (pure; the endpoint and the tests share it).</summary>
public static class PublicSupportReportRules
{
    public const int TitleMin = 3;
    public const int TitleMax = 200;
    public const int DescriptionMin = 10;

    /// <summary>Leaves room in the stored description (8,000) for the context header the platform adds.</summary>
    public const int DescriptionMax = 6000;

    public const int EmailMax = 254;
    public const int PackageIdMax = 128;
    public const int VersionMax = 64;
    public const int MaxInstalledPackages = 40;
    public const int DiagnosticsMaxChars = 32_000;

    /// <summary>Problems with the request, empty when it can be stored.</summary>
    public static IReadOnlyList<string> Validate(PublicSupportReportRequest? request)
    {
        if (request is null)
        {
            return ["A report is required."];
        }

        List<string> errors = [];
        if (request.ClientSubmissionId == Guid.Empty)
        {
            errors.Add("clientSubmissionId is required.");
        }

        if (!Enum.IsDefined(request.Type))
        {
            errors.Add("type is invalid.");
        }

        if (request.Severity is { } severity && !Enum.IsDefined(severity))
        {
            errors.Add("severity is invalid.");
        }

        Length("title", request.Title, TitleMin, TitleMax, errors);
        Length("description", request.Description, DescriptionMin, DescriptionMax, errors);
        Optional("packageId", request.PackageId, PackageIdMax, errors);
        Optional("packageVersion", request.PackageVersion, VersionMax, errors);
        Optional("umbracoVersion", request.UmbracoVersion, VersionMax, errors);
        Optional("hubVersion", request.HubVersion, VersionMax, errors);

        if (request.InstalledPackages is { Count: > MaxInstalledPackages })
        {
            errors.Add($"installedPackages has more than {MaxInstalledPackages} entries.");
        }
        else if (request.InstalledPackages?.Any(p => p is null || p.Length > PackageIdMax + VersionMax + 1) == true)
        {
            errors.Add("installedPackages has an invalid entry.");
        }

        if (!string.IsNullOrWhiteSpace(request.ContactEmail) && !IsEmail(request.ContactEmail))
        {
            errors.Add("contactEmail is not a valid e-mail address.");
        }

        if (request.DiagnosticsIncluded && request.DiagnosticsJson is { Length: > DiagnosticsMaxChars })
        {
            errors.Add($"diagnosticsJson is longer than {DiagnosticsMaxChars} characters.");
        }

        return errors;
    }

    /// <summary>
    /// The stored description: who sent it and from what, then the reporter's text. The contact address is the only
    /// personal data and is present only when the reporter typed it.
    /// </summary>
    public static string ComposeDescription(PublicSupportReportRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<string> header = ["Source: public report from a website not connected to UMBFY."];
        if (!string.IsNullOrWhiteSpace(request.ContactEmail))
        {
            header.Add($"Reply to: {request.ContactEmail.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(request.UmbracoVersion) || !string.IsNullOrWhiteSpace(request.HubVersion))
        {
            header.Add($"Umbraco {request.UmbracoVersion?.Trim() ?? "?"} · Hub {request.HubVersion?.Trim() ?? "?"}");
        }

        if (request.InstalledPackages is { Count: > 0 } installed)
        {
            header.Add("Packages: " + string.Join(", ", installed.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim())));
        }

        return string.Join('\n', header) + "\n\n" + (request.Description ?? string.Empty).Trim();
    }

    private static void Length(string name, string? value, int min, int max, List<string> errors)
    {
        int length = value?.Trim().Length ?? 0;
        if (length < min || length > max)
        {
            errors.Add($"{name} must be {min}–{max} characters.");
        }
    }

    private static void Optional(string name, string? value, int max, List<string> errors)
    {
        if (value is { } v && v.Trim().Length > max)
        {
            errors.Add($"{name} is longer than {max} characters.");
        }
    }

    private static bool IsEmail(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length > EmailMax || trimmed.Contains(' ', StringComparison.Ordinal) || trimmed.Contains('\n', StringComparison.Ordinal))
        {
            return false;
        }

        return MailAddress.TryCreate(trimmed, out MailAddress? address) && string.Equals(address.Address, trimmed, StringComparison.OrdinalIgnoreCase);
    }
}
