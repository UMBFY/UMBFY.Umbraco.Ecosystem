using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace UMBFY.Ecosystem.Portal.Tests;

public sealed class PortalWebApplicationFactory : WebApplicationFactory<Program>
{
}

public sealed class PortalSmokeTests : IClassFixture<PortalWebApplicationFactory>
{
    private readonly PortalWebApplicationFactory _factory;

    public PortalSmokeTests(PortalWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_page_renders()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage response = await client.GetAsync("/account/login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Sign in", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("UMBFY", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Pricing_page_renders_without_signing_in()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        // No API runs in this test: the page must still render (with its "can't be loaded" notice), never redirect to login.
        using HttpResponseMessage response = await client.GetAsync("/pricing");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Plans and pricing", html, StringComparison.Ordinal);
        Assert.Contains("/account/register", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unauthorized_dashboard_redirects_to_login()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage response = await client.GetAsync("/dashboard");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Contains("/account/login", response.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_page_route_renders()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage response = await client.GetAsync("/account/register");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Create your account", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unauthorized_licenses_redirects_to_login()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage response = await client.GetAsync("/licenses");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Contains("/account/login", response.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Root_anonymous_redirects_to_pricing()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage response = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Contains("/pricing", response.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
    }
}
