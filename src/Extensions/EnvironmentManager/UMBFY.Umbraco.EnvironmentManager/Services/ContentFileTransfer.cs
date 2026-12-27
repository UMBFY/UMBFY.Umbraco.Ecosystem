using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Remote;
using UMBFY.Umbraco.EnvironmentManager.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <inheritdoc />
public sealed class ContentFileTransfer(
    IHttpClientFactory http,
    RemoteEndpointValidator endpoints,
    IEnvironmentCredentialStore credentials,
    ContentFileStore store,
    IOptionsMonitor<EnvironmentManagerOptions> options,
    ILogger<ContentFileTransfer> logger) : IContentFileTransfer
{
    public const string FileRoute = "content-file";

    private static readonly TimeSpan PerFile = TimeSpan.FromMinutes(10);

    public async Task<string?> TransferAsync(
        ManagedEnvironment source,
        ManagedEnvironment target,
        SnapshotItem item,
        IReadOnlyList<ContentPayloadFile> alreadyThere,
        CancellationToken cancellationToken = default)
    {
        foreach (ContentPayloadFile file in ContentPayload.Parse(item.CanonicalData).Files)
        {
            if (alreadyThere.Contains(file))
            {
                continue;
            }

            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(PerFile);
                string? problem = await SendAsync(source, target, item, file, timeout.Token).ConfigureAwait(false);
                if (problem is not null)
                {
                    return problem;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException
                || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                logger.LogWarning(ex, "File {Path} of {Item} was not transferred.", file.Path, item.StableKey);
                return $"{Path.GetFileName(file.Path)} could not be transferred.";
            }
        }

        return null;
    }

    private async Task<string?> SendAsync(
        ManagedEnvironment source,
        ManagedEnvironment target,
        SnapshotItem item,
        ContentPayloadFile file,
        CancellationToken cancellationToken)
    {
        string name = Path.GetFileName(file.Path);
        using HttpClient client = http.CreateClient(HttpRemoteEnvironmentClient.HttpClientName);
        client.Timeout = Timeout.InfiniteTimeSpan;

        HttpResponseMessage? download = null;
        try
        {
            Stream? content;
            if (DeploymentRuleResolver.IsThisSite(source, options.CurrentValue))
            {
                content = await store.OpenAsync(item.Kind, KeyOf(item), file.Path).ConfigureAwait(false);
            }
            else
            {
                using HttpRequestMessage get = await RequestAsync(
                    HttpMethod.Get,
                    source,
                    $"?kind={item.Kind}&key={KeyOf(item):D}&path={Uri.EscapeDataString(file.Path)}",
                    cancellationToken).ConfigureAwait(false);
                download = await client.SendAsync(get, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                content = download.IsSuccessStatusCode
                    ? await download.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false)
                    : null;
            }

            if (content is null)
            {
                return $"{name} could not be read from {source.Name}.";
            }

            await using (content)
            {
                if (DeploymentRuleResolver.IsThisSite(target, options.CurrentValue))
                {
                    return await store.SaveAsync(file.Path, file.Sha256, content, cancellationToken).ConfigureAwait(false);
                }

                using HttpRequestMessage put = await RequestAsync(
                    HttpMethod.Put,
                    target,
                    $"?path={Uri.EscapeDataString(file.Path)}&sha256={file.Sha256}",
                    cancellationToken).ConfigureAwait(false);
                put.Content = new StreamContent(content);
                put.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                put.Content.Headers.ContentLength = file.Length;
                using HttpResponseMessage response = await client.SendAsync(put, cancellationToken).ConfigureAwait(false);
                return response.StatusCode switch
                {
                    HttpStatusCode.NoContent => null,
                    HttpStatusCode.RequestEntityTooLarge => $"{name} is larger than {target.Name} accepts in one request.",
                    HttpStatusCode.UnprocessableEntity => await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false),
                    _ => $"{target.Name} did not take {name} (HTTP {(int)response.StatusCode}).",
                };
            }
        }
        finally
        {
            download?.Dispose();
        }
    }

    private async Task<HttpRequestMessage> RequestAsync(
        HttpMethod method,
        ManagedEnvironment site,
        string query,
        CancellationToken cancellationToken)
    {
        EndpointValidationResult validation = endpoints.Validate(site.Endpoint
            ?? throw new InvalidOperationException($"{site.Name} has no address."));
        if (!validation.IsValid || validation.Endpoint is null)
        {
            throw new InvalidOperationException(validation.Error ?? "Invalid endpoint.");
        }

        string root = validation.Endpoint.AbsoluteUri.TrimEnd('/') + "/"
            + EnvironmentManagerConstants.RemoteProtocolRoutePrefix.TrimStart('/');
        var request = new HttpRequestMessage(method, $"{root}/{FileRoute}{query}");
        if (site.Connection.AuthenticationType == AuthenticationType.ApiKey
            && !string.IsNullOrWhiteSpace(site.Connection.CredentialReference))
        {
            string? key = await credentials
                .GetApiKeyAsync(site.Id, site.Connection.CredentialReference, cancellationToken)
                .ConfigureAwait(false);
            request.Headers.TryAddWithoutValidation(EnvironmentManagerConstants.ApiKeyHeaderName, key);
        }

        return request;
    }

    private static Guid KeyOf(SnapshotItem item) => ContentPayload.Parse(item.CanonicalData).Key;
}
