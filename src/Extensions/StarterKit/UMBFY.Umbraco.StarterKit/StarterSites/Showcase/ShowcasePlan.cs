
namespace UMBFY.Umbraco.StarterKit.StarterSites.Showcase;

/// <summary>
/// One demonstration case: a component, or one of its variants. Every registered component produces at least one
/// case, covered or not, so a component that cannot be demonstrated is reported rather than quietly missing.
/// </summary>
/// <param name="ComponentId">Registry id, e.g. <c>umbfy.component.hero</c>.</param>
/// <param name="Name">Component name as the catalogue shows it.</param>
/// <param name="Category">Registry category, which is also the showcase section.</param>
/// <param name="VariantId">The variant demonstrated, or null when the whole component has no demonstration.</param>
/// <param name="IsDefaultVariant">True for the component's default variant.</param>
/// <param name="Covered">True when the showcase renders this case.</param>
/// <param name="Reason">Why an uncovered case is not covered. Null when covered.</param>
public sealed record ShowcaseCase(
    string ComponentId,
    string Name,
    string Category,
    string? VariantId,
    bool IsDefaultVariant,
    bool Covered,
    string? Reason);

/// <summary>Reasons a case is not covered. Fixed strings so the acceptance report can group them.</summary>
public static class ShowcaseGaps
{
    /// <summary>Site chrome (header, navigation, footer, branding, social links, breadcrumbs): shown on its own
    /// preview page, never as three competing headers on one content page.</summary>
    public const string Chrome = "site chrome — demonstrated by the site's own header and footer, not as a block";

    /// <summary>The component has no Block Grid element, so there is nothing to place on a page.</summary>
    public const string NotABlock = "not a Block Grid component";

    /// <summary>No starter site ships a block of this type, so there is no realistic content to copy.</summary>
    public const string NoFixture = "no demonstration fixture in the shipped starter sites";

    /// <summary>
    /// The registry advertises this variant, but the component's settings element has no variant property, so the
    /// variant cannot be chosen on a block. The descriptor and the schema disagree: #265 owns the reconciliation.
    /// </summary>
    public const string VariantNotStored = "the registry advertises this variant but the component's settings store none";
}

/// <summary>
/// What the showcase would create: the pages, the media those pages reference, and the acceptance result for
/// every registered component and variant. Building a plan touches no database.
/// </summary>
public sealed record ShowcasePlan(
    IReadOnlyList<BlueprintPage> Pages,
    IReadOnlyList<BlueprintMedia> Media,
    IReadOnlyList<ShowcaseCase> Cases)
{
    /// <summary>Cases the showcase renders.</summary>
    public IEnumerable<ShowcaseCase> Covered => Cases.Where(c => c.Covered);

    /// <summary>Cases it does not, each with its reason.</summary>
    public IEnumerable<ShowcaseCase> Gaps => Cases.Where(c => !c.Covered);
}
