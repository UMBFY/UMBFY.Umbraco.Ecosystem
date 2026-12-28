namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>
/// A plan that another plan includes, so one purchase licenses several packages.
/// </summary>
/// <remarks>
/// A bundle is a commerce idea, not a packaging one: the packages stay independent on NuGet
/// (ADR-0001) and each still finds its own licence by its own package id. Buying the bundle creates
/// one entitlement per included plan, so nothing about licensing, the Hub or any package changes.
///
/// Bundles are deliberately flat. A bundle that included another bundle would make "what did this
/// customer actually buy" a graph walk, for a saving an operator can get by listing the plans.
/// </remarks>
public sealed class PlanBundleItem
{
    public Guid Id { get; set; }

    /// <summary>The plan being sold.</summary>
    public Guid BundlePlanId { get; set; }

    /// <summary>A plan the customer receives by buying <see cref="BundlePlanId"/>.</summary>
    public Guid IncludedPlanId { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
}
