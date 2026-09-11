using UMBFY.Ecosystem.Application.Abstractions;

namespace UMBFY.Ecosystem.Api.Auth;

public sealed class InstallationAuthMiddleware
{
    private readonly RequestDelegate _next;

    public InstallationAuthMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context, IInstallationService installations)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(installations);

        string path = context.Request.Path.Value ?? string.Empty;
        if (RequiresAuth(path, context.Request.Method))
        {
            if (!TryReadCredentials(context.Request, out Guid installationKey, out string credential))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Missing installation credentials." })
                    .ConfigureAwait(false);
                return;
            }

            bool valid = await installations
                .ValidateCredentialAsync(installationKey, credential, context.RequestAborted)
                .ConfigureAwait(false);
            if (!valid)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid installation credentials." })
                    .ConfigureAwait(false);
                return;
            }

            var installation = await installations
                .FindByKeyAsync(installationKey, context.RequestAborted)
                .ConfigureAwait(false);
            if (installation is null)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            context.Items[InstallationAuthDefaults.HttpContextInstallationIdItem] = installation.Id;
            context.Items[InstallationAuthDefaults.HttpContextInstallationKeyItem] = installation.InstallationKey;
        }

        await _next(context).ConfigureAwait(false);
    }

    private static bool RequiresAuth(string path, string method)
    {
        if (path.StartsWith("/api/portal/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/portal", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (path.StartsWith("/api/admin/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (HttpMethods.IsPost(method)
            && path.Equals("/api/v1/installations/register", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (HttpMethods.IsGet(method)
            && path.StartsWith("/api/v1/packages", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!path.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith("/api/ecosystem/v1/installations/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return path.Contains("/heartbeat", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/v1/support/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/v1/ratings/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/ecosystem/v1/installations/", StringComparison.OrdinalIgnoreCase)
            || (path.StartsWith("/api/v1/installations/", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith("/register", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool TryReadCredentials(HttpRequest request, out Guid installationKey, out string credential)
    {
        installationKey = Guid.Empty;
        credential = string.Empty;

        if (request.Headers.TryGetValue(InstallationAuthDefaults.InstallationKeyHeader, out var keyHeader)
            && request.Headers.TryGetValue(InstallationAuthDefaults.InstallationCredentialHeader, out var credHeader)
            && Guid.TryParse(keyHeader.ToString(), out installationKey)
            && !string.IsNullOrWhiteSpace(credHeader.ToString()))
        {
            credential = credHeader.ToString();
            return true;
        }

        string? authorization = request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authorization))
        {
            return false;
        }

        if (!authorization.StartsWith(InstallationAuthDefaults.InstallationSchemePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string token = authorization[InstallationAuthDefaults.InstallationSchemePrefix.Length..].Trim();
        int separator = token.IndexOf(':');
        if (separator <= 0)
        {
            return false;
        }

        if (!Guid.TryParse(token[..separator], out installationKey))
        {
            return false;
        }

        credential = token[(separator + 1)..];
        return !string.IsNullOrWhiteSpace(credential);
    }
}

public static class InstallationAuthHttpContextExtensions
{
    public static Guid GetInstallationId(this HttpContext context)
    {
        if (context.Items.TryGetValue(InstallationAuthDefaults.HttpContextInstallationIdItem, out object? value)
            && value is Guid id)
        {
            return id;
        }

        throw new InvalidOperationException("Installation identity is not available on this request.");
    }
}
