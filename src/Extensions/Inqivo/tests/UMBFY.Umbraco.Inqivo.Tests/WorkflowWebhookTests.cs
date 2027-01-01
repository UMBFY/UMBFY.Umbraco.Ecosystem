using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class WorkflowWebhookTests
{
    [Theory]
    [InlineData("http://hooks.example.com/events")]
    [InlineData("https://hooks.example.com:8443/events")]
    [InlineData("https://127.0.0.1/events")]
    [InlineData("https://[::1]/events")]
    [InlineData("https://localhost/events")]
    [InlineData("https://host.internal/events")]
    [InlineData("https://user:secret@hooks.example.com/events")]
    [InlineData("https://@hooks.example.com/events")]
    [InlineData("https://hooks.example.com/events?token=secret")]
    [InlineData("https://hooks.example.com/events#fragment")]
    [InlineData("https://hooks.example.com./events")]
    [InlineData("https://hooks.example.com/events\r\n")]
    public void Endpoint_RejectsUnsafeSyntax(string endpoint) =>
        Assert.False(WorkflowWebhookPolicy.TryEndpoint(endpoint, out _));

    [Theory]
    [InlineData("0.1.2.3")]
    [InlineData("10.1.2.3")]
    [InlineData("100.64.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("172.16.0.1")]
    [InlineData("192.0.0.1")]
    [InlineData("192.0.2.1")]
    [InlineData("192.88.99.1")]
    [InlineData("192.168.0.1")]
    [InlineData("198.18.0.1")]
    [InlineData("198.51.100.1")]
    [InlineData("203.0.113.1")]
    [InlineData("224.1.2.3")]
    [InlineData("240.1.2.3")]
    [InlineData("::1")]
    [InlineData("::ffff:8.8.8.8")]
    public void Connect_RejectsNonPublicOrNonIPv4(string address) =>
        Assert.False(NativeWorkflowWebhookTransport.IsPublicIPv4(IPAddress.Parse(address)));

    [Fact]
    public void Connect_RejectsMixedAnswersAndDoesNotFallbackToIPv6()
    {
        IPAddress publicAddress = IPAddress.Parse("8.8.8.8");
        Assert.Equal(publicAddress, NativeWorkflowWebhookTransport.SelectPublicAddress([publicAddress]));
        Assert.Null(NativeWorkflowWebhookTransport.SelectPublicAddress([publicAddress, IPAddress.Loopback]));
        Assert.Null(NativeWorkflowWebhookTransport.SelectPublicAddress([IPAddress.IPv6Loopback]));
        Assert.Null(NativeWorkflowWebhookTransport.SelectPublicAddress(Enumerable.Repeat(publicAddress, 65)));
    }

    [Fact]
    public void Policy_RequiresExplicitSiteAndWorkerOptIn_AndSignsOnlyMetadata()
    {
        Guid root = Guid.NewGuid();
        byte[] key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();
        string path = $"{WorkflowWebhookPolicy.Path}:{root:D}";
        IConfigurationRoot config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{path}:Enabled"] = "true",
            [$"{path}:Endpoint"] = "https://hooks.example.com/events",
            [$"{path}:SigningKey"] = Convert.ToBase64String(key),
            [$"{WorkflowProcessorSettings.Path}:SiteRootKeys:0"] = root.ToString("D"),
        }).Build();
        var delivery = new WorkflowWebhookDelivery(config, new NeverTransport());
        Assert.Null(delivery.GetPolicy(root));
        config[$"{WorkflowProcessorSettings.Path}:Enabled"] = "true";
        Assert.Null(delivery.GetPolicy(Guid.NewGuid()));
        config[$"{path}:SigningKey"] = "not-a-key";
        Assert.Null(delivery.GetPolicy(root));
        config[$"{path}:SigningKey"] = Convert.ToBase64String(key);
        WorkflowWebhookPolicy policy = Assert.IsType<WorkflowWebhookPolicy>(delivery.GetPolicy(root));

        Guid id = Guid.NewGuid(), form = Guid.NewGuid(), version = Guid.NewGuid();
        DateTime utc = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        WorkflowWebhookRequest request = policy.CreateRequest(id, form, version, utc);
        Assert.Equal(id, request.DeliveryId);
        Assert.Equal("1798761600", request.Timestamp);
        using var json = JsonDocument.Parse(request.Body);
        JsonElement obj = json.RootElement;
        Assert.Equal(new[] { "deliveryId", "eventType", "formId", "formVersionId" },
            obj.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("inqivo.form.submitted", obj.GetProperty("eventType").GetString());
        Assert.Equal(id, obj.GetProperty("deliveryId").GetGuid());
        Assert.Equal(form, obj.GetProperty("formId").GetGuid());
        Assert.Equal(version, obj.GetProperty("formVersionId").GetGuid());
        byte[] signed = Encoding.UTF8.GetBytes(request.Timestamp + "." + Encoding.UTF8.GetString(request.Body));
        Assert.Equal("sha256=" + Convert.ToHexString(HMACSHA256.HashData(key, signed)).ToLowerInvariant(), request.Signature);
        Assert.Equal(request.Signature, policy.CreateRequest(id, form, version, utc).Signature);
        Assert.DoesNotContain("hooks.example.com", request.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(request.Signature, request.ToString(), StringComparison.Ordinal);
    }

    private sealed class NeverTransport : IWorkflowWebhookTransport
    {
        public Task<bool> SendAsync(WorkflowWebhookRequest request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No actual network use in policy tests.");
    }
}
