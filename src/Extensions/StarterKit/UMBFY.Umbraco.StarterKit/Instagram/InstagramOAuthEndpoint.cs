using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>
/// Public OAuth callback for Instagram Login. Completes the authorization-code exchange server-side
/// (App Secret never leaves the server) and redirects back into the Umbraco backoffice Site Settings workspace.
/// </summary>
public static class InstagramOAuthEndpointExtensions
{
    public const string CallbackPath = "/umbraco/umbfy/instagram/callback";

    public static IEndpointRouteBuilder MapUmbfyInstagramOAuth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(CallbackPath, (Delegate)((HttpContext http) => HandleAsync(http)));
        return endpoints;
    }

    private static async Task<IResult> HandleAsync(HttpContext http)
    {
        ILogger logger = http.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("UMBFY.Instagram.OAuth");
        IInstagramConnectionService connections = http.RequestServices.GetRequiredService<IInstagramConnectionService>();

        string? error = http.Request.Query["error"].FirstOrDefault()
            ?? http.Request.Query["error_reason"].FirstOrDefault();
        string? errorDescription = http.Request.Query["error_description"].FirstOrDefault();
        string? state = http.Request.Query["state"].FirstOrDefault();
        string? code = http.Request.Query["code"].FirstOrDefault();
        Guid? siteSettingsId = connections.PeekOAuthState(state)?.SiteSettingsId;

        if (!string.IsNullOrWhiteSpace(error))
        {
            logger.LogWarning("Instagram OAuth denied: {Error}", error);
            return Results.Redirect(BackofficeResultUrl(
                siteSettingsId,
                success: false,
                message: string.IsNullOrWhiteSpace(errorDescription)
                    ? "Instagram permission was denied."
                    : errorDescription!));
        }

        if (string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(code))
        {
            return Results.Redirect(BackofficeResultUrl(siteSettingsId, success: false, message: "Instagram OAuth callback was incomplete."));
        }

        // Meta sometimes appends #_ to the code.
        code = code.Trim().TrimEnd('#', '_');

        try
        {
            InstagramOAuthCompletion completion = await connections
                .CompleteOAuthAsync(state, code, http.RequestAborted)
                .ConfigureAwait(false);
            return Results.Redirect(BackofficeResultUrl(
                completion.SiteSettingsId,
                success: true,
                message: "Connected @" + completion.Connection.Username));
        }
        catch (InstagramApiException ex)
        {
            logger.LogWarning("Instagram OAuth exchange failed: {Message}", ex.Message);
            return Results.Redirect(BackofficeResultUrl(siteSettingsId, success: false, message: ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Instagram OAuth callback failed.");
            return Results.Redirect(BackofficeResultUrl(siteSettingsId, success: false, message: "Instagram connection failed."));
        }
    }

    /// <summary>
    /// Back to the Site Settings › Instagram tab the editor started from (Content when unknown). The result rides in
    /// the query string; the Instagram tab shows it once and removes it. The target is always a backoffice path.
    /// </summary>
    internal static string BackofficeResultUrl(Guid? siteSettingsId, bool success, string message)
    {
        string path = siteSettingsId is Guid key
            ? "/umbraco/section/content/workspace/document/edit/" + key.ToString("D") + "/invariant/view/instagram"
            : "/umbraco/section/content";
        string text = message.Length > 300 ? message[..300] : message;
        return path + "?umbfyIg=" + (success ? "ok" : "err") + "&umbfyIgMsg=" + Uri.EscapeDataString(text);
    }
}
