using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.Composers;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.7: requests are held back (503) only while an upgrade runs at startup.</summary>
public sealed class ProvisioningGateTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 11, 8, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Gate_IsOpenByDefault_ClosesAndReopens_AndNeverStaysClosedForever()
    {
        Clock clock = new();
        StarterKitProvisioningGate gate = new(clock);
        Assert.False(gate.IsClosed);

        gate.Close();
        Assert.True(gate.IsClosed);
        gate.Open();
        Assert.False(gate.IsClosed);

        gate.Close();
        clock.Now += StarterKitProvisioningGate.MaxClosed + TimeSpan.FromSeconds(1);
        Assert.False(gate.IsClosed);
    }

    [Theory]
    [InlineData("/", true)]
    [InlineData("/features/", true)]
    [InlineData("/umbraco/management/api/v1/document/abc", true)]
    [InlineData("/App_Plugins/UMBFY.StarterKit/umbfy-site.css", false)]
    [InlineData("/assets/umbfy/themes/umbfy-theme.0123456789abcdef.css", false)]
    [InlineData("/media/abc/logo.svg", false)]
    public void Gate_AppliesToPages_NotToStaticFiles(string path, bool applies) =>
        Assert.Equal(applies, StarterKitProvisioningGate.AppliesTo(new PathString(path)));

    [Fact]
    public async Task Middleware_Answers503WithRetryAfter_OnlyWhileClosed()
    {
        StarterKitProvisioningGate gate = new();
        bool reachedNext = false;
        StarterKitProvisioningGateMiddleware middleware = new(_ => { reachedNext = true; return Task.CompletedTask; }, gate);

        DefaultHttpContext open = new();
        open.Request.Path = "/";
        await middleware.InvokeAsync(open);
        Assert.True(reachedNext);

        gate.Close();
        reachedNext = false;
        DefaultHttpContext closed = new();
        closed.Request.Path = "/";
        closed.Response.Body = new MemoryStream();
        await middleware.InvokeAsync(closed);
        Assert.False(reachedNext);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, closed.Response.StatusCode);
        Assert.Equal("10", closed.Response.Headers.RetryAfter.ToString());
        Assert.Equal("no-store", closed.Response.Headers.CacheControl.ToString());

        DefaultHttpContext asset = new();
        asset.Request.Path = "/App_Plugins/UMBFY.StarterKit/umbfy-site.css";
        await middleware.InvokeAsync(asset);
        Assert.True(reachedNext);
    }
}
