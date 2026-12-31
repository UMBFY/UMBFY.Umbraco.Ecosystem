using System.Net;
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
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.DependencyInjection;
using UMBFY.Ecosystem.Infrastructure.Operations;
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

EcosystemHostingOptions hostingOptions = builder.Configuration
    .GetSection(EcosystemHostingOptions.SectionName)
    .Get<EcosystemHostingOptions>() ?? new EcosystemHostingOptions();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Clear defaults so unknown proxies are not trusted until configured.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    foreach (string raw in hostingOptions.TrustedProxyAddresses)
    {
        if (IPAddress.TryParse(raw.Trim(), out IPAddress? ip))
        {
            options.KnownProxies.Add(ip);
        }
    }
});

if (hostingOptions.CorsAllowedOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("ecosystem", policy =>
        {
            policy.WithOrigins(hostingOptions.CorsAllowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });
}

builder.Services.AddMemoryCache();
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

    // The public pricing page: anonymous, read-only and cached for a minute, so a generous per-address limit.
    options.AddPolicy("public-pricing", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            $"public-pricing:{ip}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsDevelopment() ? 10_000 : 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });
    });

    // Anonymous usage statistics: a site sends about once a week; many sites can share one NAT address.
    options.AddPolicy("public-usage", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            $"public-usage:{ip}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsDevelopment() ? 10_000 : 60,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });
    });

    // Public reports from websites that are not connected (no credential): a few per hour per address.
    options.AddPolicy("public-report", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            $"public-report:{ip}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsDevelopment() ? 10_000 : 10,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });
    });

    options.AddPolicy("admin-auth", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        string path = httpContext.Request.Path.Value?.ToLowerInvariant() ?? "/";
        string key = $"admin:{path}:{ip}";
        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Environment.IsDevelopment() ? 10_000 : 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });
    });
});
builder.Services.AddHealthChecks()
    .AddCheck<EcosystemDbHealthCheck>("db", tags: ["ready"]);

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

EcosystemAdminOptions adminOptions = builder.Configuration
    .GetSection(EcosystemAdminOptions.SectionName)
    .Get<EcosystemAdminOptions>() ?? new EcosystemAdminOptions();

if (builder.Environment.IsProduction()
    && (string.IsNullOrWhiteSpace(adminOptions.JwtSigningKey) || adminOptions.JwtSigningKey.Length < 32))
{
    throw new InvalidOperationException(
        "Ecosystem:Admin:JwtSigningKey must be configured with at least 32 characters in Production.");
}

string adminSigningKey = adminOptions.JwtSigningKey;
if (string.IsNullOrWhiteSpace(adminSigningKey) || adminSigningKey.Length < 32)
{
    if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Test"))
    {
        throw new InvalidOperationException("Ecosystem:Admin:JwtSigningKey is required.");
    }

    adminSigningKey = "dev-only-umbfy-admin-signing-key-32b!!";
    adminOptions.JwtSigningKey = adminSigningKey;
}

EcosystemCommerceOptions commerceOptions = builder.Configuration
    .GetSection(EcosystemCommerceOptions.SectionName)
    .Get<EcosystemCommerceOptions>() ?? new EcosystemCommerceOptions();

if (builder.Environment.IsProduction())
{
    if (string.Equals(commerceOptions.Provider, "Test", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Ecosystem:Commerce:Provider cannot be 'Test' in Production. Configure Stripe (or another live provider).");
    }

    if (string.Equals(commerceOptions.Provider, "Stripe", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrWhiteSpace(commerceOptions.StripeSecretKey)
        && commerceOptions.StripeSecretKey.StartsWith("sk_test_", StringComparison.Ordinal))
    {
        throw new InvalidOperationException(
            "Ecosystem:Commerce:StripeSecretKey appears to be a test key (sk_test_*) while running in Production. Use a live secret key.");
    }
}

// Critical readiness: Production email Provider must be configured for lifecycle notifications.
EcosystemEmailOptions emailOptions = builder.Configuration
    .GetSection(EcosystemEmailOptions.SectionName)
    .Get<EcosystemEmailOptions>() ?? new EcosystemEmailOptions();
if (builder.Environment.IsProduction() && string.IsNullOrWhiteSpace(emailOptions.Provider))
{
    throw new InvalidOperationException(
        "Critical readiness: Ecosystem:Email:Provider must be configured in Production for notification delivery.");
}

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "SmartBearer";
        options.DefaultChallengeScheme = "SmartBearer";
    })
    .AddPolicyScheme("SmartBearer", "SmartBearer", options =>
    {
        options.ForwardDefaultSelector = context =>
        {
            string path = context.Request.Path.Value ?? string.Empty;
            if (path.StartsWith("/api/admin/", StringComparison.OrdinalIgnoreCase))
            {
                return AdminAuthDefaults.Scheme;
            }

            if (path.StartsWith("/api/portal/", StringComparison.OrdinalIgnoreCase))
            {
                return PortalAuthDefaults.Scheme;
            }

            return PortalAuthDefaults.Scheme;
        };
    })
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
    })
    .AddJwtBearer(AdminAuthDefaults.Scheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            RequireSignedTokens = true,
            ValidIssuer = adminOptions.JwtIssuer,
            ValidAudience = adminOptions.JwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(adminSigningKey)),
            NameClaimType = AdminTokenService.OperatorIdClaimType,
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

    options.AddPolicy(AdminAuthDefaults.AdminRead, policy =>
        AdminAuthDefaults.RequireMinimumRole(policy, OperatorRole.ReadOnly));

    options.AddPolicy(AdminAuthDefaults.AdminSupport, policy =>
        AdminAuthDefaults.RequireMinimumRole(policy, OperatorRole.Support));

    options.AddPolicy(AdminAuthDefaults.AdminFinance, policy =>
        AdminAuthDefaults.RequireAnyRole(
            policy,
            OperatorRole.Finance,
            OperatorRole.Operations,
            OperatorRole.SuperAdmin));

    options.AddPolicy(AdminAuthDefaults.AdminReleaseManager, policy =>
        AdminAuthDefaults.RequireAnyRole(
            policy,
            OperatorRole.ReleaseManager,
            OperatorRole.SuperAdmin));

    options.AddPolicy(AdminAuthDefaults.AdminOperations, policy =>
        AdminAuthDefaults.RequireMinimumRole(policy, OperatorRole.Operations));

    options.AddPolicy(AdminAuthDefaults.AdminSuperAdmin, policy =>
        AdminAuthDefaults.RequireMinimumRole(policy, OperatorRole.SuperAdmin));
});

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseForwardedHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestMetricsMiddleware>();

if (hostingOptions.CorsAllowedOrigins.Length > 0)
{
    app.UseCors("ecosystem");
}

using (IServiceScope scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<EcosystemDatabaseStartupValidator>().Validate();

    ProductionStartupValidator validator = scope.ServiceProvider.GetRequiredService<ProductionStartupValidator>();
    StartupValidationState validationState = scope.ServiceProvider.GetRequiredService<StartupValidationState>();
    try
    {
        ProductionStartupReport report = validator.Validate();
        validationState.MarkValidated(report);
    }
    catch (InvalidOperationException ex)
    {
        validationState.MarkFailed(ex.Message);
        throw;
    }

    EcosystemDatabaseOptions databaseOptions = scope.ServiceProvider
        .GetRequiredService<IOptions<EcosystemDatabaseOptions>>().Value;
    EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
    if (databaseOptions.ApplyMigrationsOnStartup)
    {
        await db.Database.MigrateAsync().ConfigureAwait(false);
    }
    else if (!await db.Database.CanConnectAsync().ConfigureAwait(false))
    {
        throw new InvalidOperationException(
            "Database unavailable and Ecosystem:Database:ApplyMigrationsOnStartup is false.");
    }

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

    EcosystemAdminOptions runtimeAdmin = scope.ServiceProvider
        .GetRequiredService<IOptions<EcosystemAdminOptions>>().Value;
    bool allowAdminSeed = app.Environment.IsDevelopment()
        && runtimeAdmin.EnableDemoOperatorSeed
        && !app.Environment.IsProduction();
    if (allowAdminSeed)
    {
        ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
        ILoggerFactory loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        await AdminOperatorSeeder
            .SeedAsync(db, hasher, loggerFactory.CreateLogger("AdminOperatorSeeder"))
            .ConfigureAwait(false);
    }

    // Production bootstrap: the demo operator seeder never runs outside Development, and operator
    // creation otherwise requires an authenticated SuperAdmin, so a fresh Production database has no
    // way into the Admin portal. This provisions the first operator from configuration and refuses
    // to write once any operator exists.
    {
        ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
        ILoggerFactory loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        await BootstrapOperatorSeeder
            .SeedAsync(
                db,
                hasher,
                runtimeAdmin,
                loggerFactory.CreateLogger("BootstrapOperatorSeeder"))
            .ConfigureAwait(false);
    }
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<PortalSecurityStampMiddleware>();
app.UseMiddleware<AdminSecurityStampMiddleware>();
app.UseMiddleware<InstallationAuthMiddleware>();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready") || check.Name is "db" or "config" or "outbox",
    ResponseWriter = SanitizedHealthCheckResponseWriter.WriteAsync,
});
app.MapGet("/internal/version", (IOptions<EcosystemHostingOptions> hosting, IHostEnvironment env) =>
{
    EcosystemHostingOptions h = hosting.Value;
    return Results.Ok(new
    {
        service = "UMBFY.Ecosystem.Api",
        environment = env.EnvironmentName,
        version = h.BuildVersion ?? "local",
        commitSha = h.BuildCommitSha ?? "unknown",
        buildTimeUtc = h.BuildTimeUtc,
    });
}).RequireAuthorization(AdminAuthDefaults.AdminRead);
app.MapEcosystemEndpoints();
app.MapPortalEndpoints();
app.MapPublicEndpoints();
app.MapAdminEndpoints();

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
        try
        {
            bool canConnect = await _db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
            if (!canConnect)
            {
                return HealthCheckResult.Unhealthy("Database unavailable.");
            }

            // Schema + outbox access without exposing server/database names.
            _ = await _db.CommercialOutboxMessages
                .AsNoTracking()
                .Take(1)
                .CountAsync(cancellationToken)
                .ConfigureAwait(false);

            IEnumerable<string> pending = await _db.Database
                .GetPendingMigrationsAsync(cancellationToken)
                .ConfigureAwait(false);
            if (pending.Any())
            {
                return HealthCheckResult.Degraded("Database schema migrations pending.");
            }

            return HealthCheckResult.Healthy("Database connectivity and schema OK.");
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy("Database readiness check failed.");
        }
    }
}
