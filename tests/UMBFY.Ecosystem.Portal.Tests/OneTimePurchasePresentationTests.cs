using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using Xunit;

namespace UMBFY.Ecosystem.Portal.Tests;

public sealed class OneTimePurchasePresentationTests : IClassFixture<PortalWebApplicationFactory>
{
    private readonly PortalWebApplicationFactory _factory;

    public OneTimePurchasePresentationTests(PortalWebApplicationFactory factory) => _factory = factory;

    [Theory]
    [InlineData("None", "one-time")]
    [InlineData("Monthly", "/ month")]
    [InlineData("Yearly", "/ year")]
    [InlineData(null, "")]
    public void Price_terms_distinguish_one_time_from_recurring(string? interval, string term) =>
        Assert.Equal(term, PortalMoneyDisplay.PriceTerm(interval));

    [Fact]
    public void One_time_checkout_never_offers_trial_or_nonpurchase_prices()
    {
        PortalPlanDto plan = PurchasePlan();
        Assert.True(plan.IsPerpetualPurchase);
        Assert.True(plan.CanCheckout);
        Assert.False(plan.CanStartTrial);
        Assert.Equal(15900, Assert.Single(plan.CheckoutPrices).AmountMinorUnits);
        Assert.True(RecurringPlan().CanStartTrial);
    }

    [Fact]
    public void One_time_checkout_requires_positive_nonrecurring_price_and_capacity()
    {
        var plan = new PortalPlanDto
        {
            BillingType = "PerpetualPurchase",
            BillingInterval = "None",
            InstallationLimit = 0,
            Prices = [Price(0, "None"), Price(2900, "Monthly")],
        };
        Assert.False(plan.CanCheckout);
        Assert.Empty(plan.CheckoutPrices);
    }

    [Fact]
    public void Purchase_history_preserves_revoked_records_and_excludes_recurring_and_free_grants()
    {
        var older = new PortalEntitlementDto
        {
            Id = Guid.NewGuid(),
            SourceType = "Purchase",
            Status = "Revoked",
            ValidFromUtc = DateTimeOffset.UnixEpoch,
            Quantity = 1,
        };
        var recent = new PortalEntitlementDto
        {
            Id = Guid.NewGuid(),
            SourceType = "Purchase",
            Status = "Active",
            ValidFromUtc = DateTimeOffset.UnixEpoch.AddDays(1),
        };
        var rows = PurchasedLicenseHistory.FromEntitlements(new[]
        {
            older, recent,
            new PortalEntitlementDto { SourceType = "Subscription", Status = "Active" },
            new PortalEntitlementDto { SourceType = "FreePlan", Status = "Active" },
        });
        Assert.Equal(new[] { recent.Id, older.Id }, rows.Select(x => x.Id));
        Assert.False(rows[1].IsActive);
        Assert.True(rows[0].IsActive);
    }

    [Fact]
    public async Task Public_pricing_renders_one_time_and_recurring_terms_without_purchase_trial()
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICatalogClient>();
            services.AddSingleton<ICatalogClient>(new FixtureCatalog());
        }));
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using HttpResponseMessage response = await client.GetAsync("/pricing");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("One-time fixture", html, StringComparison.Ordinal);
        Assert.Contains("one-time", html, StringComparison.Ordinal);
        Assert.Contains("/ month", html, StringComparison.Ordinal);
        Assert.DoesNotContain("99-day trial", html, StringComparison.Ordinal);
        Assert.Contains("14-day trial", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/subscriptions")]
    [InlineData("/subscriptions/checkout-complete?testCheckout=1")]
    public async Task History_and_checkout_return_require_sign_in(string route)
    {
        using HttpClient client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using HttpResponseMessage response = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
    }

    private static PortalPriceDto Price(long amount, string interval) => new()
    {
        Id = Guid.NewGuid(), AmountMinorUnits = amount, Currency = "GBP", BillingInterval = interval,
    };

    private static PortalPlanDto PurchasePlan() => new()
    {
        Id = Guid.NewGuid(), Name = "One-time fixture", BillingType = "PerpetualPurchase",
        BillingInterval = "None", InstallationLimit = 1, TrialDays = 99,
        Prices = [Price(0, "None"), Price(100, "Monthly"), Price(15900, "None")],
    };

    private static PortalPlanDto RecurringPlan() => new()
    {
        Id = Guid.NewGuid(), Name = "Recurring fixture", BillingType = "Subscription",
        BillingInterval = "Monthly", InstallationLimit = 1, TrialDays = 14, Prices = [Price(2900, "Monthly")],
    };

    private sealed class FixtureCatalog : ICatalogClient
    {
        public Task<IReadOnlyList<PublicPricingProductDto>> GetPublicPricingAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublicPricingProductDto>>(
                [new PublicPricingProductDto { Id = Guid.NewGuid(), Name = "Fixture package", Plans = [PurchasePlan(), RecurringPlan()] }]);

        public Task<IReadOnlyList<PortalProductDto>> ListProductsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PortalProductDto>>([]);

        public Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PortalProductDto?>(null);

        public Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PortalPlanDto>>([]);
    }
}
