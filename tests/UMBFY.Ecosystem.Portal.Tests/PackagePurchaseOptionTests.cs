using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Pages.Installations;
using Xunit;

namespace UMBFY.Ecosystem.Portal.Tests;

/// <summary>
/// What a package card offers when the organisation does not own the package yet.
/// </summary>
/// <remarks>
/// The card previously had no branch for this. A licensed package showed its status and one that was
/// owned but unassigned offered Activate, but a package nobody had bought showed "not activated on
/// this site" next to a Details link — a dead end at the moment someone wants to pay.
/// </remarks>
public sealed class PackagePurchaseOptionTests
{
    [Fact]
    public void A_single_plan_needs_no_choice()
    {
        PackagePurchaseOption option = Option(Plan("Pro", 2900));

        // One plan means there is nothing for the customer to decide, so the card buys in one click.
        Assert.NotNull(option.OnlyPlan);
        Assert.Equal("Pro", option.OnlyPlan!.Name);
    }

    [Fact]
    public void Several_plans_must_be_chosen_between()
    {
        PackagePurchaseOption option = Option(Plan("Pro", 2900), Plan("Agency", 9900));

        // Picking for them could land someone in Professional checkout when they wanted Agency, which
        // is worse than one more click.
        Assert.Null(option.OnlyPlan);
    }

    [Fact]
    public void A_plan_that_costs_nothing_is_the_free_one()
    {
        PackagePurchaseOption option = Option(Plan("Community", 0), Plan("Pro", 2900));

        // Free is a price of zero rather than a flag, so nothing in the schema says "free".
        Assert.NotNull(option.FreePlan);
        Assert.Equal("Community", option.FreePlan!.Name);
    }

    [Fact]
    public void No_plan_is_free_when_every_plan_costs_something()
    {
        PackagePurchaseOption option = Option(Plan("Pro", 2900), Plan("Agency", 9900));

        Assert.Null(option.FreePlan);
    }

    [Fact]
    public void The_from_price_is_the_cheapest_across_every_plan()
    {
        PackagePurchaseOption option = Option(Plan("Agency", 9900), Plan("Pro", 2900));

        // The card shows "from ...", so the order the plans arrive in must not decide it.
        Assert.Equal(2900, option.CheapestPrice!.AmountMinorUnits);
    }

    [Fact]
    public void A_plan_with_no_price_does_not_count_as_free()
    {
        // A plan with no active price cannot be checked out at all. Treating a missing price as zero
        // would advertise "Free" and then fail after the click.
        PackagePurchaseOption option = Option(PlanWithoutPrices("Unpriced"), Plan("Pro", 2900));

        Assert.Null(option.FreePlan);
        Assert.Equal(2900, option.CheapestPrice!.AmountMinorUnits);
    }

    [Fact]
    public void An_option_with_no_plans_at_all_offers_nothing()
    {
        PackagePurchaseOption option = Option();

        Assert.Null(option.OnlyPlan);
        Assert.Null(option.FreePlan);
        Assert.Null(option.CheapestPrice);
    }

    [Theory]
    [InlineData("FreePlan", false)]
    [InlineData("Subscription", true)]
    public void A_free_licence_is_never_capacity_to_assign(string sourceType, bool expected)
    {
        var entitlement = new PortalEntitlementDto { SourceType = sourceType, Quantity = 3, AssignedQuantity = 1 };

        // It covers any number of sites by itself, so "2 places free" would be a question with no answer.
        Assert.Equal(expected, entitlement.HasFreeCapacity);
    }

    private static PackagePurchaseOption Option(params PortalPlanDto[] plans) =>
        new(Guid.NewGuid(), "UMBFY Content Guard", plans);

    private static PortalPlanDto Plan(string name, long amountMinor) =>
        new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Prices =
            [
                new PortalPriceDto
                {
                    Id = Guid.NewGuid(),
                    AmountMinorUnits = amountMinor,
                    Currency = "GBP",
                    BillingInterval = "Monthly",
                },
            ],
        };

    private static PortalPlanDto PlanWithoutPrices(string name) =>
        new() { Id = Guid.NewGuid(), Name = name };
}
