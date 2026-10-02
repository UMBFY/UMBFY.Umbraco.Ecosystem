namespace UMBFY.Umbraco.EnvironmentManager.Security;

/// <summary>
/// Follows a bounded number of same-host redirects only (SSRF hardening).
/// Requires the primary handler to disable automatic redirects.
/// </summary>
public sealed class SameHostRedirectHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Uri? original = request.RequestUri;
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        int hops = 0;
        while (IsRedirect(response.StatusCode) && hops < 3)
        {
            Uri? location = response.Headers.Location;
            response.Dispose();

            if (location is null || original is null)
            {
                throw new HttpRequestException("Redirect response did not include a Location header.");
            }

            if (!location.IsAbsoluteUri)
            {
                location = new Uri(original, location);
            }

            if (!string.Equals(location.Scheme, original.Scheme, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(location.Host, original.Host, StringComparison.OrdinalIgnoreCase)
                || location.Port != original.Port)
            {
                throw new HttpRequestException(
                    "Redirect to a different host was blocked for SSRF protection.");
            }

            if (!string.IsNullOrEmpty(location.UserInfo))
            {
                throw new HttpRequestException("Redirect target contained embedded credentials.");
            }

            using HttpRequestMessage redirectRequest = new(request.Method, location);
            foreach (KeyValuePair<string, IEnumerable<string>> header in request.Headers)
            {
                redirectRequest.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            response = await base.SendAsync(redirectRequest, cancellationToken).ConfigureAwait(false);
            original = location;
            hops++;
        }

        return response;
    }

    private static bool IsRedirect(System.Net.HttpStatusCode statusCode) =>
        statusCode is System.Net.HttpStatusCode.Moved
            or System.Net.HttpStatusCode.Redirect
            or System.Net.HttpStatusCode.RedirectMethod
            or System.Net.HttpStatusCode.TemporaryRedirect
            or System.Net.HttpStatusCode.PermanentRedirect;
}
