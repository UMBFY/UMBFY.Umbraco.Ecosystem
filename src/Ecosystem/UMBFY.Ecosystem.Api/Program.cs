using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Api.Endpoints;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Infrastructure.DependencyInjection;
using UMBFY.Ecosystem.Infrastructure.Options;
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
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", limiter =>
    {
        limiter.PermitLimit = 120;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
        limiter.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});
builder.Services.AddHealthChecks()
    .AddCheck<EcosystemDbHealthCheck>("db");

EcosystemPortalOptions portalOptions = builder.Configuration
    .GetSection(EcosystemPortalOptions.SectionName)
    .Get<EcosystemPortalOptions>() ?? new EcosystemPortalOptions();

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
            ValidIssuer = portalOptions.JwtIssuer,
            ValidAudience = portalOptions.JwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    string.IsNullOrWhiteSpace(portalOptions.JwtSigningKey)
                        ? "dev-only-umbfy-portal-signing-key-32b!"
                        : portalOptions.JwtSigningKey)),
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

using (IServiceScope scope = app.Services.CreateScope())
{
    EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
    await db.Database.MigrateAsync().ConfigureAwait(false);
    await CatalogPackageSeeder.SeedAsync(db).ConfigureAwait(false);
    if (app.Environment.IsDevelopment())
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
