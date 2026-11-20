using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Portal;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Security;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<PortalOptions>(builder.Configuration.GetSection(PortalOptions.SectionName));
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

if (builder.Environment.IsProduction())
{
    string? apiBaseUrl = builder.Configuration.GetSection(PortalOptions.SectionName)["ApiBaseUrl"];
    if (string.IsNullOrWhiteSpace(apiBaseUrl) || IsLocalhostUrl(apiBaseUrl))
    {
        throw new InvalidOperationException(
            "Portal:ApiBaseUrl must be set to a non-localhost URL in Production.");
    }
}

// Persisted data-protection key ring. The default ring is per-process/per-profile, so on IIS or any
// recycling host the auth cookies issued before a recycle stop validating. Keep this directory out of
// the deployment payload and back it up: losing it logs everyone out, leaking it forges cookies.
{
    string keysPath = builder.Configuration.GetSection(PortalOptions.SectionName)["DataProtectionKeysPath"] is { Length: > 0 } configured
        ? configured
        : "App_Data/keys";
    string keysRoot = Path.IsPathRooted(keysPath)
        ? keysPath
        : Path.Combine(builder.Environment.ContentRootPath, keysPath);
    Directory.CreateDirectory(keysRoot);
    builder.Services
        .AddDataProtection()
        .SetApplicationName("umbfy-ecosystem-portal")
        .PersistKeysToFileSystem(new DirectoryInfo(keysRoot));
}

builder.Services.AddRazorPages();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.Name = "umbfy.portal.af";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Strict;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/login";
        options.LogoutPath = "/account/logout";
        options.AccessDeniedPath = "/account/login";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.Cookie.Name = "umbfy.portal";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.Path = "/";
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddTransient<CorrelationIdHandler>();
builder.Services.AddTransient<PortalAuthHandler>();
builder.Services.AddHttpClient("PortalApiAnonymous", (sp, client) =>
{
    PortalOptions options = sp.GetRequiredService<IOptions<PortalOptions>>().Value;
    string baseUrl = string.IsNullOrWhiteSpace(options.ApiBaseUrl)
        ? "http://localhost:5088/"
        : options.ApiBaseUrl.TrimEnd('/') + "/";
    client.BaseAddress = new Uri(baseUrl);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 60));
}).AddHttpMessageHandler<CorrelationIdHandler>();

builder.Services.AddHttpClient<IPortalApiClient, PortalApiClient>((sp, client) =>
{
    PortalOptions options = sp.GetRequiredService<IOptions<PortalOptions>>().Value;
    string baseUrl = string.IsNullOrWhiteSpace(options.ApiBaseUrl)
        ? "http://localhost:5088/"
        : options.ApiBaseUrl.TrimEnd('/') + "/";
    client.BaseAddress = new Uri(baseUrl);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 60));
}).AddHttpMessageHandler<CorrelationIdHandler>()
    .AddHttpMessageHandler<PortalAuthHandler>();

builder.Services.AddScoped<IOrganizationClient, OrganizationClient>();
builder.Services.AddScoped<IInstallationClient, InstallationClient>();
builder.Services.AddScoped<IPackageClient, PackageClient>();
builder.Services.AddScoped<ILicenseClient, LicenseClient>();
builder.Services.AddScoped<ISupportClient, SupportClient>();
builder.Services.AddScoped<IAccountClient, AccountClient>();
builder.Services.AddScoped<IDashboardClient, DashboardClient>();
builder.Services.AddScoped<ICatalogClient, CatalogClient>();
builder.Services.AddScoped<ICommerceClient, CommerceClient>();
builder.Services.AddScoped<IBillingClient, BillingClient>();
builder.Services.AddScoped<PortalSession>();

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseMiddleware<PortalCorrelationMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        IHeaderDictionary headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["X-Frame-Options"] = "DENY";
        headers["Content-Security-Policy"] =
            "default-src 'self'; "
            + "script-src 'self' https://cdn.jsdelivr.net; "
            + "style-src 'self' https://cdn.jsdelivr.net https://fonts.googleapis.com 'unsafe-inline'; "
            + "font-src 'self' https://fonts.gstatic.com data:; "
            + "img-src 'self' data:; "
            + "connect-src 'self'; "
            + "frame-ancestors 'none'; "
            + "base-uri 'self'; "
            + "form-action 'self'";
        return Task.CompletedTask;
    });
    await next().ConfigureAwait(false);
});

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Health: Portal stays LIVE when API is down, but NOT READY (deliberate policy).
app.MapGet("/health/live", () => Results.Ok(new { status = "live" }))
    .AllowAnonymous();

app.MapGet("/health/ready", async (
    IHttpClientFactory httpClientFactory,
    IOptions<PortalOptions> portalOptions,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(portalOptions.Value.ApiBaseUrl))
    {
        return Results.Json(new { status = "not_ready", reason = "ApiBaseUrl_not_configured" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    try
    {
        HttpClient client = httpClientFactory.CreateClient("PortalApiAnonymous");
        using HttpResponseMessage response = await client
            .GetAsync("health/live", cancellationToken)
            .ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return Results.Ok(new { status = "ready" });
        }

        return Results.Json(
            new { status = "not_ready", reason = "api_unreachable" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch
    {
        return Results.Json(
            new { status = "not_ready", reason = "api_unreachable" },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous();

app.MapRazorPages();

await app.RunAsync().ConfigureAwait(false);

static bool IsLocalhostUrl(string url) =>
    url.Contains("localhost", StringComparison.OrdinalIgnoreCase)
    || url.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase)
    || url.Contains("0.0.0.0", StringComparison.OrdinalIgnoreCase)
    || url.Contains("[::1]", StringComparison.OrdinalIgnoreCase);

public partial class Program;
