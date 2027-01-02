using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Pages.Account;
using Xunit;
using PricingPage = UMBFY.Ecosystem.Portal.Pages.Pricing.IndexModel;

namespace UMBFY.Ecosystem.Portal.Tests;

public sealed class SignUpIntentTests
{
    [Theory]
    [InlineData("/products/7808b6d8-c928-4e13-8959-6cc941cf058b", true)]
    [InlineData("/", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("products/x", false)]
    [InlineData("//evil.example", false)]
    [InlineData("/\\evil.example", false)]
    [InlineData("https://evil.example/", false)]
    [InlineData("/redirect?to=https://evil.example", false)]
    [InlineData("/products/\nSet-Cookie:x", false)]
    public void OnlyAppRelativePaths_AreRemembered(string? path, bool safe) =>
        Assert.Equal(safe, SignUpIntent.IsSafeLocalPath(path));

    [Fact]
    public void Pricing_ListsFreeFirst_ThenCheapest_AndCustomLast()
    {
        PortalPlanDto Plan(string name, string billing, params long[] prices) => new()
        {
            Name = name,
            BillingType = billing,
            Prices = prices.Select(p => new PortalPriceDto { AmountMinorUnits = p, Currency = "GBP" }).ToList(),
        };

        string[] order = PricingPage.Order(
            [Plan("Custom", "Subscription"), Plan("Pro", "Subscription", 7900), Plan("Free", "Free"), Plan("Starter", "Subscription", 2900)])
            .Select(p => p.Name)
            .ToArray();

        Assert.Equal(["Free", "Starter", "Pro", "Custom"], order);
    }
}
