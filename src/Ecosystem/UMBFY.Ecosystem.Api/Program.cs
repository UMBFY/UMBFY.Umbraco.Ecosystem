using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Api.Endpoints;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Infrastructure.DependencyInjection;
using UMBFY.Ecosystem.Infrastructure.Options;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using UMBFY.Ecosystem.Infrastructure.Services;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    options.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
});
builder.Services.AddEcosystemInfrastructure(builder.Configuration);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Clear defaults so unknown proxies are not trusted until configured.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsJsonAsync(
            new { error = "Too many requests. Please try again later." },
            token).ConfigureAwait(false);
    };

    options.AddFixedWindowLimiter("api", limiter =>
    {
        limiter.PermitLimit = 10_000;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });

    options.AddPolicy("portal-auth", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        string path = httpContext.Request.Path.Value?.ToLowerInvariant() ?? "/";
        // Partition by endpoint + IP so one attacker cannot exhaust a global bucket for all users.
        string key = $"{path}:{ip}";
        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsDevelopment() ? 10_000 : 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });
    });
});
builder.Services.AddHealthChecks()
    .AddCheck<EcosystemDbHealthCheck>("db");

EcosystemPortalOptions portalOptions = builder.Configuration
    .GetSection(EcosystemPortalOptions.SectionName)
    .Get<EcosystemPortalOptions>() ?? new EcosystemPortalOptions();

if (builder.Environment.IsProduction()
    && (string.IsNullOrWhiteSpace(portalOptions.JwtSigningKey) || portalOptions.JwtSigningKey.Length < 32))
{
    throw new InvalidOperationException(
        "Ecosystem:Portal:JwtSigningKey must be configured with at least 32 characters in Production.");
}

string signingKey = portalOptions.JwtSigningKey;
if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
{
    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Test"))
    {
        throw new InvalidOperationException("Ecosystem:Portal:JwtSigningKey is required.");
    }

    signingKey = "dev-only-umbfy-portal-signing-key-32b!";
    portalOptions.JwtSigningKey = signingKey;
}

builder.Services
    .AddAuthentication()
    .AddJwtBearer(PortalAuthDefaults.Scheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireSignedTokens = true,
            ValidIssuer = portalOptions.JwtIssuer,
            ValidAudience = portalOptions.JwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            NameClaimType = PortalTokenService.UserIdClaimType,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PortalAuthDefaults.Scheme, policy =>
    {
        policy.AddAuthenticationSchemes(PortalAuthDefaults.Scheme);
        policy.RequireAuthenticatedUser();
    });
});

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseForwardedHeaders();

using (IServiceScope scope = app.Services.CreateScope())
{
    EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
    await db.Database.MigrateAsync().ConfigureAwait(false);
    await CatalogPackageSeeder.SeedAsync(db).ConfigureAwait(false);

    EcosystemCommerceOptions runtimeCommerce = scope.ServiceProvider
        .GetRequiredService<IOptions<EcosystemCommerceOptions>>().Value;
    bool allowCatalogSeed = (app.Environment.IsDevelopment() || runtimeCommerce.EnableDemoCatalogSeed)
        && !app.Environment.IsProduction();
    if (allowCatalogSeed)
    {
        await CommercialCatalogSeeder.SeedAsync(db).ConfigureAwait(false);
    }

    EcosystemReleaseOptions runtimeReleases = scope.ServiceProvider
        .GetRequiredService<IOptions<EcosystemReleaseOptions>>().Value;
    bool allowReleaseSeed = (app.Environment.IsDevelopment() || runtimeReleases.EnableDemoReleaseSeed)
        && !app.Environment.IsProduction();
    if (allowReleaseSeed)
    {
        await PackageReleaseSeeder.SeedAsync(db).ConfigureAwait(false);
    }

    EcosystemPortalOptions runtimePortal = scope.ServiceProvider
        .GetRequiredService<IOptions<EcosystemPortalOptions>>().Value;
    bool allowDemoSeed = app.Environment.IsDevelopment()
        && runtimePortal.EnableDemoSeed
        && !app.Environment.IsProduction();
    if (allowDemoSeed)
    {
        ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
        ILoggerFactory loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        await PortalDemoSeeder
            .SeedAsync(db, hasher, loggerFactory.CreateLogger("PortalDemoSeeder"))
            .ConfigureAwait(false);
    }
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<PortalSecurityStampMiddleware>();
app.UseMiddleware<InstallationAuthMiddleware>();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Name == "db",
});
app.MapEcosystemEndpoints();
app.MapPortalEndpoints();

await app.RunAsync().ConfigureAwait(false);

public partial class Program;

internal sealed class EcosystemDbHealthCheck : IHealthCheck
{
    private readonly EcosystemDbContext _db;

    public EcosystemDbHealthCheck(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        bool canConnect = await _db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        return canConnect
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Database unavailable.");
    }
}
