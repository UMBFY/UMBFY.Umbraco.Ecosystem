using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.Inqivo.Licensing;

/// <summary>A detached, immutable capability decision; never copies licence identifiers or personal data.</summary>
internal sealed class InqivoEntitlementSnapshot
{
    private readonly HashSet<string> granted;
    private readonly DateTimeOffset? paidValidUntil;

    private InqivoEntitlementSnapshot(IEnumerable<string> capabilities, DateTimeOffset? paidValidUntil = null)
    {
        granted = new(capabilities, StringComparer.OrdinalIgnoreCase);
        this.paidValidUntil = paidValidUntil;
    }

    internal bool Allows(string capability) => granted.Contains(capability);

    // A worker may hold a detached snapshot across a database fence; never claim or reserve
    // a paid action after that snapshot's already-known usage expiry.
    internal bool AllowsAt(string capability, DateTimeOffset now) => Allows(capability)
        && (paidValidUntil is null || paidValidUntil > now
            || InqivoFeatures.All.Any(feature => feature.Core && string.Equals(feature.Key, capability, StringComparison.OrdinalIgnoreCase)));

    internal static InqivoEntitlementSnapshot Resolve(bool development, UmbfyLicenseInfo? licence, DateTimeOffset now)
    {
        if (development)
            return new(InqivoFeatures.All.Select(feature => feature.Key));

        // Recheck the expiry date even for a cached Hub response. No maintenance-date interpretation,
        // implicit plan name, wildcard or unrecognised key can grant paid access.
        bool usable = licence is not null
            && string.Equals(licence.PackageId, InqivoConstants.PackageId, StringComparison.OrdinalIgnoreCase)
            && licence.IsUsable
            && UmbfyLicenseMapper.IsUsableState(licence.State)
            && (licence.ValidUntil is null || licence.ValidUntil > now);
        IReadOnlyList<string> explicitCapabilities = usable ? licence!.Capabilities ?? [] : [];
        return new(InqivoFeatures.All.Where(feature => feature.Core
            || explicitCapabilities.Contains(feature.Key, StringComparer.OrdinalIgnoreCase)).Select(feature => feature.Key),
            usable ? licence!.ValidUntil : null);
    }
}

internal interface IInqivoEntitlements
{
    Task<InqivoEntitlementSnapshot> GetAsync(CancellationToken cancellationToken);
}

/// <summary>Uses only the shared Hub context. No connection, configuration or portal response is needed for Free.</summary>
internal sealed class InqivoEntitlements(IServiceProvider services, IConfiguration configuration,
    IHttpContextAccessor http, IHostEnvironment environment) : IInqivoEntitlements
{
    internal const string ApplicationUrl = "Umbraco:CMS:WebRouting:UmbracoApplicationUrl";

    public async Task<InqivoEntitlementSnapshot> GetAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (IsDevelopment(configuration[ApplicationUrl], http.HttpContext?.Request.Host.Host, environment.IsDevelopment()))
            return InqivoEntitlementSnapshot.Resolve(true, null, DateTimeOffset.UtcNow);

        UmbfyLicenseInfo? licence = null;
        try
        {
            if (services.GetService<IUmbfyLicenseContext>() is { } context)
                licence = await context.GetAsync(InqivoConstants.PackageId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // An unavailable licensing service must not break the backoffice or create paid entitlement.
            // Do not disclose remote exceptions or licence details in logs/responses.
        }
        cancellationToken.ThrowIfCancellationRequested();
        return InqivoEntitlementSnapshot.Resolve(false, licence, DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// An explicitly configured Umbraco application URL is the trusted host for worker and web requests.
    /// A public request cannot turn a configured production installation into a development installation.
    /// Without a configured URL, only interactive Development-environment requests on a recognised local
    /// host qualify; a background job or a production Host header alone never does.
    /// </summary>
    internal static bool IsDevelopment(string? applicationUrl, string? requestHost, bool developmentEnvironment)
    {
        if (!string.IsNullOrWhiteSpace(applicationUrl))
        {
            return Uri.TryCreate(applicationUrl, UriKind.Absolute, out Uri? uri)
                && (uri.Scheme is "http" or "https")
                && string.IsNullOrEmpty(uri.UserInfo)
                && UmbfyLicenseHosts.IsDevelopment(uri.Host)
                && (requestHost is null || UmbfyLicenseHosts.IsDevelopment(requestHost));
        }

        return developmentEnvironment && UmbfyLicenseHosts.IsDevelopment(requestHost);
    }
}
