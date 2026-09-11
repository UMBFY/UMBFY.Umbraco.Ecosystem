using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using UMBFY.Ecosystem.Portal;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Security;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<PortalOptions>(builder.Configuration.GetSection(PortalOptions.SectionName));
builder.Services.AddRazorPages();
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
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
        options.Cookie.Name = "umbfy.portal";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddTransient<PortalAuthHandler>();
builder.Services.AddHttpClient<IPortalApiClient, PortalApiClient>((sp, client) =>
{
    PortalOptions options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<PortalOptions>>().Value;
    string baseUrl = string.IsNullOrWhiteSpace(options.ApiBaseUrl)
        ? "http://localhost:5088/"
        : options.ApiBaseUrl.TrimEnd('/') + "/";
    client.BaseAddress = new Uri(baseUrl);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 60));
}).AddHttpMessageHandler<PortalAuthHandler>();

builder.Services.AddScoped<IOrganizationClient, OrganizationClient>();
builder.Services.AddScoped<IInstallationClient, InstallationClient>();
builder.Services.AddScoped<IPackageClient, PackageClient>();
builder.Services.AddScoped<ILicenseClient, LicenseClient>();
builder.Services.AddScoped<ISupportClient, SupportClient>();
builder.Services.AddScoped<IAccountClient, AccountClient>();
builder.Services.AddScoped<IDashboardClient, DashboardClient>();
builder.Services.AddScoped<PortalSession>();

WebApplication app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

await app.RunAsync().ConfigureAwait(false);

public partial class Program;
