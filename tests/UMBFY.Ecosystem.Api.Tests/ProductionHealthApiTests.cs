using System.Net;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

public sealed class ProductionHealthApiTests : IClassFixture<EcosystemApiFactory>
{
    private readonly EcosystemApiFactory _factory;

    public ProductionHealthApiTests(EcosystemApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Live_and_ready_are_distinct_and_sanitized()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        string liveBody = await live.Content.ReadAsStringAsync();
        Assert.Contains("live", liveBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connection", liveBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("exception", liveBody, StringComparison.OrdinalIgnoreCase);

        using HttpResponseMessage ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        string readyBody = await ready.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Data Source=", readyBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password=", readyBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("stack", readyBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Correlation_id_is_echoed_on_responses()
    {
        HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add("X-Correlation-ID", "hub10-correlation-test");

        using HttpResponseMessage response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out IEnumerable<string>? values));
        Assert.Contains("hub10-correlation-test", values!);
    }
}
