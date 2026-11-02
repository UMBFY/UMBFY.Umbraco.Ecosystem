using System.Net;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace UMBFY.Ecosystem.Portal.Tests;

public sealed class PortalProductionFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("UMBFY:Portal:ApiBaseUrl", "https://api.umbfy.com/");
    }
}

public sealed class PortalSecurityTests : IClassFixture<PortalWebApplicationFactory>, IClassFixture<PortalProductionFactory>
{
    private readonly PortalWebApplicationFactory _factory;
    private readonly PortalProductionFactory _productionFactory;

    public PortalSecurityTests(PortalWebApplicationFactory factory, PortalProductionFactory productionFactory)
    {
        _factory = factory;
        _productionFactory = productionFactory;
    }

    [Fact]
    public async Task Login_post_without_antiforgery_is_rejected()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = "nobody@example.com",
            ["Input.Password"] = "Password12345!",
        });
        using HttpResponseMessage response = await client.PostAsync("/account/login", content);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_get_requires_auth_and_does_not_accept_anonymous_post_without_token()
    {
        HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage get = await client.GetAsync("/account/logout");
        Assert.Equal(HttpStatusCode.Redirect, get.StatusCode);
        Assert.Contains("/account/login", get.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);

        using HttpResponseMessage post = await client.PostAsync("/account/logout", new StringContent(string.Empty));
        // Unauthenticated POST hits authorize challenge before antiforgery body validation.
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Contains("/account/login", post.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_form_includes_antiforgery_token()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/account/login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.True(
            html.Contains("__RequestVerificationToken", StringComparison.Ordinal)
            || html.Contains("name=\"__RequestVerificationToken\"", StringComparison.Ordinal),
            "login form should include antiforgery token field");
    }

    [Fact]
    public async Task Register_and_forgot_password_pages_render_with_org_and_security_copy()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage register = await client.GetAsync("/account/register");
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        string registerHtml = await register.Content.ReadAsStringAsync();
        Assert.Contains("Organization", registerHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("12", registerHtml, StringComparison.Ordinal);

        using HttpResponseMessage forgot = await client.GetAsync("/account/forgot-password");
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        string forgotHtml = await forgot.Content.ReadAsStringAsync();
        Assert.Contains("Forgot", forgotHtml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Security_headers_are_present()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/account/login");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Content-Security-Policy", out _));
        Assert.True(response.Headers.TryGetValues("X-Content-Type-Options", out IEnumerable<string>? nosniff));
        Assert.Contains("nosniff", nosniff!, StringComparer.OrdinalIgnoreCase);
        Assert.True(response.Headers.TryGetValues("X-Frame-Options", out IEnumerable<string>? frame));
        Assert.Contains("DENY", frame!, StringComparer.OrdinalIgnoreCase);
        Assert.True(response.Headers.TryGetValues("Referrer-Policy", out _));
    }

    [Fact]
    public void Production_auth_cookie_requires_secure()
    {
        using IServiceScope scope = _productionFactory.Services.CreateScope();
        IOptionsMonitor<CookieAuthenticationOptions> options =
            scope.ServiceProvider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>();
        CookieAuthenticationOptions cookie = options.Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.Equal("umbfy.portal", cookie.Cookie.Name);
        Assert.True(cookie.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, cookie.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Lax, cookie.Cookie.SameSite);
    }
}
