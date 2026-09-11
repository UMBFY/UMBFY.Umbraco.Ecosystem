using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Api.Endpoints;
using UMBFY.Ecosystem.Infrastructure.DependencyInjection;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;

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

WebApplication app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
    await db.Database.MigrateAsync().ConfigureAwait(false);
    await CatalogPackageSeeder.SeedAsync(db).ConfigureAwait(false);
}

app.UseRateLimiter();
app.UseMiddleware<InstallationAuthMiddleware>();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" }));
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Name == "db",
});
app.MapEcosystemEndpoints();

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
