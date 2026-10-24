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

        if (!string.IsNullOrWhiteSpace(error))
        {
            logger.LogWarning("Instagram OAuth denied: {Error}", error);
            return Results.Redirect(BackofficeResultUrl(
                success: false,
                message: string.IsNullOrWhiteSpace(errorDescription)
                    ? "Instagram permission was denied."
                    : errorDescription!));
        }

        if (string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(code))
        {
            return Results.Redirect(BackofficeResultUrl(success: false, message: "Instagram OAuth callback was incomplete."));
        }

        // Meta sometimes appends #_ to the code.
        code = code.Trim().TrimEnd('#', '_');

        try
        {
            InstagramConnectionSummary summary = await connections
                .CompleteOAuthAsync(state, code, http.RequestAborted)
                .ConfigureAwait(false);
            return Results.Redirect(BackofficeResultUrl(
                success: true,
                message: "Connected @" + summary.Username,
                websiteId: summary.WebsiteId,
                connectionId: summary.ConnectionId));
        }
        catch (InstagramApiException ex)
        {
            logger.LogWarning("Instagram OAuth exchange failed: {Message}", ex.Message);
            return Results.Redirect(BackofficeResultUrl(success: false, message: ex.Message));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Instagram OAuth callback failed.");
            return Results.Redirect(BackofficeResultUrl(success: false, message: "Instagram connection failed."));
        }
    }

    private static string BackofficeResultUrl(
        bool success,
        string message,
        Guid? websiteId = null,
        Guid? connectionId = null)
    {
        // Return to Content; editors reopen Site Settings › Instagram to see the connection.
        _ = websiteId;
        _ = connectionId;
        return "/umbraco#/content?umbfyIg=" + Uri.EscapeDataString(success ? "ok" : "err")
               + "&umbfyIgMsg=" + Uri.EscapeDataString(message);
    }
}
