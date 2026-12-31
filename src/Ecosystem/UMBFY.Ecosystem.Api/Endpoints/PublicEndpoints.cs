using Microsoft.Extensions.Caching.Memory;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Api.Endpoints;

/// <summary>
/// Endpoints anyone may call without signing in. Read-only, rate limited per address, and limited to what the
/// public pricing page shows.
/// </summary>
public static class PublicEndpoints
{
    internal const string PricingCacheKey = "umbfy:public-pricing";
    internal static readonly TimeSpan PricingCacheDuration = TimeSpan.FromMinutes(1);

    public static IEndpointRouteBuilder MapPublicEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/public/v1")
            .AllowAnonymous()
            .RequireRateLimiting("public-pricing");
        group.MapGet("/pricing", GetPricingAsync);
        return app;
    }

    private static async Task<IResult> GetPricingAsync(
        HttpContext httpContext,
        ICatalogService catalog,
        IMemoryCache cache,
        CancellationToken cancellationToken)
    {
        // Anonymous traffic must not reach the database on every request; prices change rarely, a minute is fine.
        IReadOnlyList<PublicPricingProductDto>? pricing = await cache.GetOrCreateAsync(
            PricingCacheKey,
            async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = PricingCacheDuration;
                return await BuildAsync(catalog, cancellationToken).ConfigureAwait(false);
            }).ConfigureAwait(false);

        httpContext.Response.Headers.CacheControl = "public, max-age=60";
        return Results.Ok(pricing ?? []);
    }

    internal static async Task<IReadOnlyList<PublicPricingProductDto>> BuildAsync(
        ICatalogService catalog,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PortalProductDto> products = await catalog.ListActiveProductsAsync(cancellationToken)
            .ConfigureAwait(false);
        List<PublicPricingProductDto> result = new(products.Count);
        foreach (PortalProductDto product in products)
        {
            IReadOnlyList<PortalPlanDto> plans = await catalog.ListPlansAsync(product.Id, cancellationToken)
                .ConfigureAwait(false);
            List<PublicPricingPlanDto> visible = plans
                .Where(p => string.Equals(p.Status, "Active", StringComparison.OrdinalIgnoreCase))
                .Select(ToPublic)
                .ToList();
            if (visible.Count == 0)
            {
                // A product with nothing to choose would only be a dead end on the pricing page.
                continue;
            }

            result.Add(new PublicPricingProductDto
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                PackageId = product.PackageId,
                DocumentationUrl = product.DocumentationUrl,
                IconUrl = product.IconUrl,
                Plans = visible,
            });
        }

        return result;
    }

    private static PublicPricingPlanDto ToPublic(PortalPlanDto plan) => new()
    {
        Id = plan.Id,
        Name = plan.Name,
        Description = plan.Description,
        BillingType = plan.BillingType,
        BillingInterval = plan.BillingInterval,
        TrialDays = plan.TrialDays,
        InstallationLimit = plan.InstallationLimit,
        RequiresManualProvisioning = plan.RequiresManualProvisioning,
        Features = plan.Features,
        Capabilities = plan.Capabilities,
        Prices = plan.Prices
            .Select(p => new PublicPricingPriceDto
            {
                AmountMinorUnits = p.AmountMinorUnits,
                Currency = p.Currency,
                BillingInterval = p.BillingInterval,
            })
            .ToList(),
    };
}
