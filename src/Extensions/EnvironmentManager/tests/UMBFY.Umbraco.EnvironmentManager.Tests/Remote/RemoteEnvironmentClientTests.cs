using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Remote;
using UMBFY.Umbraco.EnvironmentManager.Security;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Remote;

public sealed class RemoteEnvironmentClientTests
{
    [Fact]
    public async Task GetIdentity_Success()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"identity":"ENV-B","displayName":"B","environmentType":"Staging","protocolVersion":1,"packageVersion":"0.2.0","umbracoVersion":"18.1.1"}""",
                Encoding.UTF8,
                "application/json"),
        });

        IRemoteEnvironmentClient client = CreateClient(handler);
        RemoteIdentityResponse identity = await client.GetIdentityAsync(
            new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.ApiKey, "key"));

        Assert.Equal("ENV-B", identity.Identity);
        Assert.Equal(1, identity.ProtocolVersion);
    }

    [Fact]
    public async Task GetIdentity_Unauthorized()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        IRemoteEnvironmentClient client = CreateClient(handler);

        RemoteEnvironmentClientException ex = await Assert.ThrowsAsync<RemoteEnvironmentClientException>(() =>
            client.GetIdentityAsync(new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.ApiKey, "bad")));

        Assert.Equal(ConnectionStatus.Unauthorized, ex.Status);
    }

    [Fact]
    public async Task GetIdentity_NotFound_MeansMissingPackage()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        IRemoteEnvironmentClient client = CreateClient(handler);

        RemoteEnvironmentClientException ex = await Assert.ThrowsAsync<RemoteEnvironmentClientException>(() =>
            client.GetIdentityAsync(new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.None, null)));

        Assert.Equal(ConnectionStatus.Unavailable, ex.Status);
        Assert.Contains("not installed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetIdentity_InvalidJson()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{not-json", Encoding.UTF8, "application/json"),
        });
        IRemoteEnvironmentClient client = CreateClient(handler);

        RemoteEnvironmentClientException ex = await Assert.ThrowsAsync<RemoteEnvironmentClientException>(() =>
            client.GetIdentityAsync(new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.None, null)));

        Assert.Contains("invalid JSON", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetIdentity_RejectsDangerousRedirect()
    {
        var handler = new StubHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Redirect);
            response.Headers.Location = new Uri("https://evil.example/steal");
            return response;
        });

        // Use real SameHostRedirectHandler over stub that returns redirect.
        var pipeline = new SameHostRedirectHandler { InnerHandler = handler };
        var factory = new SimpleFactory(new HttpClient(pipeline));
        var client = new HttpRemoteEnvironmentClient(
            factory,
            new RemoteEndpointValidator(EnvironmentManagerOptionsFor(new EnvironmentManagerOptions { LocalIdentity = "A", LocalEnvironmentType = "Local" })),
            EnvironmentManagerOptionsFor(new EnvironmentManagerOptions { LocalIdentity = "A", LocalEnvironmentType = "Local", ConnectionTimeoutSeconds = 5 }),
            NullLogger<HttpRemoteEnvironmentClient>.Instance);

        RemoteEnvironmentClientException ex = await Assert.ThrowsAsync<RemoteEnvironmentClientException>(() =>
            client.GetIdentityAsync(new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.None, null)));

        Assert.Equal(ConnectionStatus.Unavailable, ex.Status);
        Assert.Contains("Redirect", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetIdentity_HonorsCancellation()
    {
        var handler = new StubHandler(async (request, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        IRemoteEnvironmentClient client = CreateClient(handler);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.GetIdentityAsync(
                new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.None, null),
                cts.Token));
    }

    [Fact]
    public async Task GetSnapshot_Success_DeserializesItems()
    {
        string body = """
            {
              "snapshotId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
              "environmentId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
              "capturedUtc":"2026-10-02T12:00:00Z",
              "schemaVersion":"1",
              "status":"Completed",
              "remoteEnvironmentIdentity":"ENV-B",
              "umbracoVersion":"18.1.1",
              "packageVersion":"0.2.0",
              "stateFingerprint":"abc",
              "items":[
                {
                  "kind":"Language",
                  "stableKey":"language:cccccccc-cccc-cccc-cccc-cccccccccccc",
                  "displayName":"en-US",
                  "fingerprint":"def",
                  "canonicalData":"{\"isoCode\":\"en-US\"}",
                  "logicalAlias":"en-US"
                }
              ]
            }
            """;
        // Fingerprint must match for integrity in capture path; client itself only maps.
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });

        IRemoteEnvironmentClient client = CreateClient(handler);
        EnvironmentSnapshot snapshot = await client.GetSnapshotAsync(
            new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.ApiKey, "key"));

        Assert.Equal("1", snapshot.SchemaVersion);
        Assert.Equal("ENV-B", snapshot.RemoteEnvironmentIdentity);
        Assert.Single(snapshot.Items);
        Assert.Equal(SnapshotItemKind.Language, snapshot.Items[0].Kind);
    }

    [Fact]
    public async Task GetSnapshot_IncompatibleSchema_Throws()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"snapshotId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","environmentId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","capturedUtc":"2026-10-02T12:00:00Z","schemaVersion":"99","status":"Completed","stateFingerprint":"x","items":[]}""",
                Encoding.UTF8,
                "application/json"),
        });

        IRemoteEnvironmentClient client = CreateClient(handler);
        RemoteEnvironmentClientException ex = await Assert.ThrowsAsync<RemoteEnvironmentClientException>(() =>
            client.GetSnapshotAsync(new RemoteConnectionRequest(new Uri("https://remote.example"), AuthenticationType.ApiKey, "key")));

        Assert.Equal(ConnectionStatus.Incompatible, ex.Status);
    }

    private static IRemoteEnvironmentClient CreateClient(HttpMessageHandler handler)
    {
        var client = new HttpClient(handler);
        return new HttpRemoteEnvironmentClient(
            new SimpleFactory(client),
            new RemoteEndpointValidator(EnvironmentManagerOptionsFor(new EnvironmentManagerOptions
            {
                LocalIdentity = "ENV-A",
                LocalEnvironmentType = "Local",
                AllowHttpForLocalhost = true,
            })),
            EnvironmentManagerOptionsFor(new EnvironmentManagerOptions
            {
                LocalIdentity = "ENV-A",
                LocalEnvironmentType = "Local",
                ConnectionTimeoutSeconds = 5,
            }),
            NullLogger<HttpRemoteEnvironmentClient>.Instance);
    }

    private sealed class SimpleFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            : this((req, _) => Task.FromResult(responder(req)))
        {
        }

        public StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
            : this((req, _) => responder(req))
        {
        }

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            _responder(request, cancellationToken);
    }
}
