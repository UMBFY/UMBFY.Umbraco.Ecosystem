using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiOutboundEndpointValidatorTests
{
    private static AiOutboundEndpointValidator Validator(Action<ContentStudioAiOptions>? configure = null)
    {
        var options = new ContentStudioAiOptions { AllowedOutboundHosts = ["api.provider.example", "*.models.example", "gateway.example:8443"] };
        configure?.Invoke(options);
        return new AiOutboundEndpointValidator(new StaticOptionsMonitor<ContentStudioAiOptions>(options));
    }

    [Theory]
    [InlineData("https://api.provider.example/v1")]
    [InlineData("https://API.Provider.Example/v1/")]
    [InlineData("https://eu.models.example/v1")]
    [InlineData("https://gateway.example:8443/v1")]
    public void AllowlistedHttpsEndpoints_AreAccepted(string endpoint)
    {
        Assert.True(Validator().ValidateEndpoint(endpoint).IsValid);
    }

    [Theory]
    [InlineData("http://api.provider.example/v1")]
    [InlineData("ftp://api.provider.example/v1")]
    [InlineData("https://api.provider.example:444/v1")]
    [InlineData("https://gateway.example/v1")]
    [InlineData("https://models.example/v1")]
    [InlineData("https://evil-api.provider.example/v1")]
    [InlineData("https://api.provider.example.evil.example/v1")]
    [InlineData("https://user:pass@api.provider.example/v1")]
    [InlineData("https://api.provider.example/v1?api_key=x")]
    [InlineData("https://api.provider.example/v1#fragment")]
    [InlineData("/relative/path")]
    [InlineData("")]
    [InlineData(null)]
    public void EndpointsOutsideTheAllowlistOrScheme_AreRejected(string? endpoint)
    {
        AiEndpointValidationResult result = Validator().ValidateEndpoint(endpoint);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void AnEmptyAllowlist_BlocksEverything()
    {
        Assert.False(Validator(o => o.AllowedOutboundHosts = []).ValidateEndpoint("https://api.provider.example/v1").IsValid);
    }

    [Theory]
    [InlineData("https://api.package.example/v1", true)]
    [InlineData("https://API.package.example/", true)]
    [InlineData("https://api.package.example:8443/v1", false)]
    [InlineData("http://api.package.example/v1", false)]
    [InlineData("https://eu.api.package.example/v1", false)]
    [InlineData("https://api.package.example.evil.example/v1", false)]
    [InlineData("https://other.example/v1", false)]
    public void TheHostOfAnInstalledProviderPackage_IsAllowed_ExactlyAndOnlyOverHttps(string endpoint, bool allowed)
    {
        var options = new ContentStudioAiOptions();
        var validator = new AiOutboundEndpointValidator(
            new StaticOptionsMonitor<ContentStudioAiOptions>(options), [new AiProviderHost("api.package.example")]);

        Assert.Equal(allowed, validator.ValidateEndpoint(endpoint).IsValid);
        Assert.False(validator.ValidateResolvedAddress(IPAddress.Parse("10.0.0.5"), "api.package.example").IsValid);

        options.AllowProviderPackageHosts = false;
        Assert.False(validator.ValidateEndpoint(endpoint).IsValid);
    }

    [Theory]
    [InlineData("*.example.com")]
    [InlineData("localhost")]
    [InlineData("10.0.0.5")]
    [InlineData("https://api.example.com")]
    [InlineData("api.example.com:8443")]
    [InlineData("")]
    public void AProviderPackage_CanOnlyDeclareOneFullHostName(string host) =>
        Assert.ThrowsAny<ArgumentException>(() => new AiProviderHost(host));

    [Theory]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    [InlineData("https://metadata.google.internal/computeMetadata")]
    [InlineData("https://100.100.100.200/")]
    [InlineData("https://[fe80::1]/")]
    [InlineData("https://0.0.0.0/")]
    [InlineData("https://224.0.0.1/")]
    public void MetadataAndLinkLocalTargets_AreAlwaysBlocked_EvenWhenAllowlisted(string endpoint)
    {
        var uri = new Uri(endpoint);
        AiOutboundEndpointValidator validator = Validator(o =>
        {
            o.AllowedOutboundHosts = [uri.Host.Trim('[', ']'), uri.Authority];
            o.AllowPrivateNetworkEndpoints = true;
            o.AllowLocalOllamaEndpoints = true;
        });

        Assert.False(validator.ValidateEndpoint(endpoint).IsValid);
    }

    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("172.16.4.4")]
    [InlineData("192.168.1.10")]
    [InlineData("100.64.0.1")]
    public void PrivateAddresses_RequireTheDeploymentFlag(string address)
    {
        string endpoint = $"https://{address}/v1";

        Assert.False(Validator(o => o.AllowedOutboundHosts = [address]).ValidateEndpoint(endpoint).IsValid);
        Assert.True(Validator(o =>
        {
            o.AllowedOutboundHosts = [address];
            o.AllowPrivateNetworkEndpoints = true;
        }).ValidateEndpoint(endpoint).IsValid);
    }

    [Fact]
    public void LoopbackEndpoints_RequireTheLocalFlag_AndMayUseHttp()
    {
        const string endpoint = "http://localhost:11434";

        Assert.False(Validator(o => o.AllowedOutboundHosts = ["localhost:11434"]).ValidateEndpoint(endpoint).IsValid);
        Assert.True(Validator(o =>
        {
            o.AllowedOutboundHosts = ["localhost:11434"];
            o.AllowLocalOllamaEndpoints = true;
        }).ValidateEndpoint(endpoint).IsValid);
    }

    [Fact]
    public void APublicNameResolvingToLoopbackOrPrivate_IsRejectedAtConnectTime()
    {
        AiOutboundEndpointValidator validator = Validator(o => o.AllowLocalOllamaEndpoints = true);

        Assert.False(validator.ValidateResolvedAddress(IPAddress.Loopback, "api.provider.example").IsValid);
        Assert.False(validator.ValidateResolvedAddress(IPAddress.Parse("10.1.2.3"), "api.provider.example").IsValid);
        Assert.False(validator.ValidateResolvedAddress(IPAddress.Parse("169.254.169.254"), "api.provider.example").IsValid);
        Assert.True(validator.ValidateResolvedAddress(IPAddress.Parse("203.0.113.10"), "api.provider.example").IsValid);
        Assert.True(validator.ValidateResolvedAddress(IPAddress.Loopback, "localhost").IsValid);
    }
}

public sealed class AiEgressConnectionGuardTests
{
    [Fact]
    public async Task DnsRebindingToAPrivateAddress_IsBlocked()
    {
        AiEgressConnectionGuard guard = Guard((_, _) => Task.FromResult(new[] { IPAddress.Parse("203.0.113.10"), IPAddress.Parse("10.0.0.7") }));

        await Assert.ThrowsAsync<AiEgressBlockedException>(
            () => guard.ResolveAndValidateAsync("api.provider.example", 443, Uri.UriSchemeHttps, CancellationToken.None));
    }

    [Fact]
    public async Task DnsRebindingToMetadata_IsBlocked()
    {
        AiEgressConnectionGuard guard = Guard((_, _) => Task.FromResult(new[] { IPAddress.Parse("169.254.169.254") }));

        await Assert.ThrowsAsync<AiEgressBlockedException>(
            () => guard.ResolveAndValidateAsync("api.provider.example", 443, Uri.UriSchemeHttps, CancellationToken.None));
    }

    [Fact]
    public async Task PublicResolution_IsAllowed()
    {
        AiEgressConnectionGuard guard = Guard((_, _) => Task.FromResult(new[] { IPAddress.Parse("203.0.113.10") }));

        IPAddress[] addresses = await guard.ResolveAndValidateAsync("api.provider.example", 443, Uri.UriSchemeHttps, CancellationToken.None);

        Assert.Equal([IPAddress.Parse("203.0.113.10")], addresses);
    }

    [Fact]
    public async Task HostsOutsideTheAllowlist_AreNeverResolved()
    {
        bool resolved = false;
        AiEgressConnectionGuard guard = Guard((_, _) =>
        {
            resolved = true;
            return Task.FromResult(new[] { IPAddress.Parse("203.0.113.10") });
        });

        await Assert.ThrowsAsync<AiEgressBlockedException>(
            () => guard.ResolveAndValidateAsync("other.example", 443, Uri.UriSchemeHttps, CancellationToken.None));
        Assert.False(resolved);
    }

    private static AiEgressConnectionGuard Guard(Func<string, CancellationToken, Task<IPAddress[]>> resolve) =>
        new(
            new AiOutboundEndpointValidator(new StaticOptionsMonitor<ContentStudioAiOptions>(
                new ContentStudioAiOptions { AllowedOutboundHosts = ["api.provider.example"] })),
            resolve);
}

public sealed class AiEgressHandlerTests
{
    [Fact]
    public async Task Redirects_ToAnotherHost_AreBlocked()
    {
        var terminal = new StubHandler(_ => Redirect("https://attacker.example/steal"));
        using var client = new HttpClient(new AiSameHostRedirectHandler { InnerHandler = terminal });

        await Assert.ThrowsAsync<AiEgressBlockedException>(() => client.GetAsync("https://api.provider.example/v1/models"));
        Assert.Single(terminal.Requests);
    }

    [Fact]
    public async Task SameHostRedirects_StripCredentialHeaders()
    {
        var terminal = new StubHandler(r => r.RequestUri!.AbsolutePath == "/v1/models"
            ? Redirect("/v1/models/")
            : new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(new AiSameHostRedirectHandler { InnerHandler = terminal });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.provider.example/v1/models");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AiTestContext.TestSecret);
        request.Headers.TryAddWithoutValidation("x-api-key", AiTestContext.TestSecret);
        request.Headers.TryAddWithoutValidation("x-trace", "keep");
        request.Options.Set(AiEgressRequestOptions.CredentialHeaderNames, ["x-api-key"]);

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, terminal.Requests.Count);
        CapturedRequest followed = terminal.Requests[1];
        Assert.DoesNotContain(followed.Headers, h => h.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(followed.Headers, h => h.Key.Equals("x-api-key", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(followed.Headers, h => h.Key.Equals("x-trace", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Redirects_ForPost_AreNeverFollowed()
    {
        var terminal = new StubHandler(_ => Redirect("/v1/other"));
        using var client = new HttpClient(new AiSameHostRedirectHandler { InnerHandler = terminal });

        await Assert.ThrowsAsync<AiEgressBlockedException>(
            () => client.PostAsync("https://api.provider.example/v1/chat", new StringContent("{}")));
    }

    [Fact]
    public async Task RedirectLoops_StopAfterThreeHops()
    {
        int count = 0;
        var terminal = new StubHandler(_ => Redirect($"/v1/hop{++count}"));
        using var client = new HttpClient(new AiSameHostRedirectHandler { InnerHandler = terminal });

        await Assert.ThrowsAsync<AiEgressBlockedException>(() => client.GetAsync("https://api.provider.example/v1"));
        Assert.Equal(4, terminal.Requests.Count);
    }

    [Fact]
    public async Task OversizedResponses_AreRejected()
    {
        var declared = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[64]) });
        var streamed = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new NonSeekableStream(new byte[64])),
        });
        using var declaredClient = new HttpClient(new AiResponseSizeLimitHandler(16) { InnerHandler = declared });
        using var streamedClient = new HttpClient(new AiResponseSizeLimitHandler(16) { InnerHandler = streamed });

        await Assert.ThrowsAsync<AiEgressBlockedException>(() => declaredClient.GetAsync("https://api.provider.example/"));
        using HttpResponseMessage response = await streamedClient.GetAsync(
            "https://api.provider.example/", HttpCompletionOption.ResponseHeadersRead);
        await Assert.ThrowsAnyAsync<Exception>(() => response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task PolicyHandler_BlocksRequestsOutsideTheAllowlist()
    {
        var terminal = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var validator = new AiOutboundEndpointValidator(new StaticOptionsMonitor<ContentStudioAiOptions>(
            new ContentStudioAiOptions { AllowedOutboundHosts = ["api.provider.example"] }));
        using var client = new HttpClient(new AiEgressPolicyHandler(validator) { InnerHandler = terminal });

        await Assert.ThrowsAsync<AiEgressBlockedException>(() => client.GetAsync("https://169.254.169.254/latest"));
        await Assert.ThrowsAsync<AiEgressBlockedException>(() => client.GetAsync("https://other.example/"));
        Assert.Empty(terminal.Requests);
    }

    private static HttpResponseMessage Redirect(string location)
    {
        var response = new HttpResponseMessage(HttpStatusCode.Redirect);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }
}

public sealed class AiOutboundHttpGatewayTests
{
    [Fact]
    public async Task Gateway_AttachesTheApiKeyHeader_AndReturnsTheBody()
    {
        var terminal = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json"),
        });
        AiOutboundHttpGateway gateway = Gateway(terminal);

        AiOutboundResponse response = await gateway.SendAsync(new AiOutboundRequest(
            HttpMethod.Get,
            new Uri("https://api.provider.example/v1/models"),
            Credential: new AiApiKeyCredential(AiTestContext.TestSecret),
            ApiKeyHeaderName: "x-api-key"));

        Assert.Equal(200, response.StatusCode);
        Assert.Equal("{\"ok\":true}", response.Body);
        Assert.Contains(terminal.Requests[0].Headers, h => h.Key == "x-api-key" && h.Value == AiTestContext.TestSecret);
    }

    [Fact]
    public async Task Gateway_RefusesCallerSuppliedCredentialHeaders()
    {
        AiOutboundHttpGateway gateway = Gateway(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));

        await Assert.ThrowsAsync<AiEgressBlockedException>(() => gateway.SendAsync(new AiOutboundRequest(
            HttpMethod.Get,
            new Uri("https://api.provider.example/v1/models"),
            Headers: new Dictionary<string, string> { ["Authorization"] = "Bearer x" })));
    }

    [Fact]
    public async Task Gateway_BlocksDisallowedDestinations_BeforeSending()
    {
        var terminal = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        AiOutboundHttpGateway gateway = Gateway(terminal);

        await Assert.ThrowsAsync<AiEgressBlockedException>(
            () => gateway.SendAsync(new AiOutboundRequest(HttpMethod.Get, new Uri("https://other.example/"))));
        Assert.Empty(terminal.Requests);
    }

    [Fact]
    public async Task Gateway_MapsTransportFailures_WithoutLeakingTheCredential()
    {
        AiOutboundHttpGateway gateway = Gateway(new StubHandler(_ =>
            throw new HttpRequestException($"connection reset while sending {AiTestContext.TestSecret}")));

        AiOutboundRequestException ex = await Assert.ThrowsAsync<AiOutboundRequestException>(() => gateway.SendAsync(
            new AiOutboundRequest(
                HttpMethod.Get,
                new Uri("https://api.provider.example/v1/models"),
                Credential: new AiBearerTokenCredential(AiTestContext.TestSecret))));

        Assert.Equal(AiProviderErrorKind.ProviderUnavailable, ex.Kind);
        Assert.DoesNotContain(AiTestContext.TestSecret, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Composer_RegistersTheNamedEgressClient_WithAGuardedPrimaryHandler()
    {
        var services = new ServiceCollection();
        services.AddSingleton<Microsoft.Extensions.Options.IOptionsMonitor<ContentStudioAiOptions>>(
            new StaticOptionsMonitor<ContentStudioAiOptions>(new ContentStudioAiOptions { AllowedOutboundHosts = ["api.provider.example"] }));
        services.AddContentStudioAiEgress();
        using ServiceProvider provider = services.BuildServiceProvider();

        HttpClient client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ContentStudioAiConstants.EgressHttpClientName);

        Assert.Equal(TimeSpan.FromSeconds(120), client.Timeout);
        Assert.NotNull(provider.GetRequiredService<IAiOutboundHttpGateway>());
    }

    private static AiOutboundHttpGateway Gateway(HttpMessageHandler terminal)
    {
        var options = new StaticOptionsMonitor<ContentStudioAiOptions>(
            new ContentStudioAiOptions { AllowedOutboundHosts = ["api.provider.example"] });
        var validator = new AiOutboundEndpointValidator(options);
        HttpMessageHandler pipeline = new AiEgressPolicyHandler(validator)
        {
            InnerHandler = new AiSameHostRedirectHandler
            {
                InnerHandler = new AiResponseSizeLimitHandler(options.CurrentValue.MaxResponseBytes) { InnerHandler = terminal },
            },
        };
        return new AiOutboundHttpGateway(new SingleClientFactory(pipeline), validator, options);
    }

    private sealed class SingleClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}

public sealed class AiErrorSanitizerTests
{
    [Theory]
    [InlineData("Authorization: Bearer abcdefghijklmnopqrstuvwxyz0123")]
    [InlineData("invalid key sk-" + "abcdefghijklmnopqrstuvwxyz0123456789")]
    [InlineData("https://api.provider.example/v1?key=abcdefghijklmnop123456")]
    public void Sanitize_RemovesTokenShapedValues(string message)
    {
        string sanitized = AiErrorSanitizer.Sanitize(message);

        Assert.DoesNotContain("abcdefghijklmnop", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void Sanitize_RemovesKnownSecrets_ControlCharacters_AndCapsLength()
    {
        string sanitized = AiErrorSanitizer.Sanitize($"bad {AiTestContext.TestSecret}\r\n{new string('x', 1000)}", AiTestContext.TestSecret);

        Assert.DoesNotContain(AiTestContext.TestSecret, sanitized, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', sanitized);
        Assert.True(sanitized.Length <= ContentStudioAiConstants.MaxSanitizedMessageLength);
    }
}

internal sealed record CapturedRequest(HttpMethod Method, Uri RequestUri, IReadOnlyList<KeyValuePair<string, string>> Headers);

internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<CapturedRequest> Requests { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(new CapturedRequest(
            request.Method,
            request.RequestUri!,
            request.Headers.SelectMany(h => h.Value.Select(v => new KeyValuePair<string, string>(h.Key, v))).ToArray()));
        HttpResponseMessage response = respond(request);
        response.RequestMessage ??= request;
        return Task.FromResult(response);
    }
}

internal sealed class NonSeekableStream(byte[] data) : Stream
{
    private readonly MemoryStream _inner = new(data);

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
