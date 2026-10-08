using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Security;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Security;

public sealed class RemoteEndpointValidatorTests
{
    [Fact]
    public void Rejects_FileScheme()
    {
        var result = Create().Validate(new Uri("file:///etc/passwd"));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Rejects_CredentialsInUrl()
    {
        var result = Create().Validate(new Uri("https://user:pass@example.com"));
        Assert.False(result.IsValid);
        Assert.Contains("Credentials", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_HttpForNonLocalhost()
    {
        var result = Create().Validate(new Uri("http://cms.example.com"));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Allows_Https()
    {
        var result = Create().Validate(new Uri("https://cms.example.com"));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Allows_HttpLocalhost_WhenEnabled()
    {
        var result = Create(allowHttp: true).Validate(new Uri("http://localhost:5000"));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Rejects_LinkLocalMetadataIp()
    {
        var result = Create().Validate(new Uri("http://169.254.169.254/latest/meta-data"));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Rejects_PrivateNetwork_ByDefault()
    {
        var result = Create().Validate(new Uri("https://10.0.0.5/umbraco"));
        Assert.False(result.IsValid);
        Assert.Contains("Private-network", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Allows_PrivateNetwork_WhenExplicitlyEnabled()
    {
        var result = Create(allowPrivate: true).Validate(new Uri("https://10.0.0.5/umbraco"));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Rejects_ResolvedPrivateAddress_DnsRebindingGuard()
    {
        var validator = Create();
        var result = validator.ValidateResolvedAddress(System.Net.IPAddress.Parse("192.168.1.10"));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Allows_ResolvedLoopback()
    {
        var result = Create().ValidateResolvedAddress(System.Net.IPAddress.Loopback);
        Assert.True(result.IsValid);
    }

    private static RemoteEndpointValidator Create(bool allowHttp = true, bool allowPrivate = false) =>
        new(Options.Create(new EnvironmentManagerOptions
        {
            AllowHttpForLocalhost = allowHttp,
            AllowPrivateNetworkEndpoints = allowPrivate,
            LocalIdentity = "ENV-TEST",
            LocalEnvironmentType = "Local",
        }));
}
