using System.Text;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Demo;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #265: an explicit acceptance result for every registered component and every registered variant.
///
/// The matrix in COMPONENT-MATRIX.md says what exists; this says what is proven. Both the result and the inventory
/// are derived from the registry, so a new variant appears here the moment it is registered — as PENDING until
/// something demonstrates it. Nothing is skipped: a case with no evidence is reported, not omitted.
///
/// Regenerate with
/// UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter ComponentAcceptance
/// </summary>
public sealed class ComponentAcceptanceTests
{
    /// <summary>What one registered variant is, and what was found for it.</summary>
    private sealed record Case(
        string ComponentId,
        string ComponentName,
        string Category,
        string VariantId,
        bool IsDefault,
        bool Renders,
        string? RenderNote,
        bool InShowcase,
        string? ShowcaseNote)
    {
        /// <summary>
        /// Accepted needs markup from the real renderer carrying this variant's own marker. The showcase is what a
        /// customer can see and click, so a variant that renders but is in no showcase page is said to be exactly
        /// that rather than counted as accepted.
        /// </summary>
        public string Result =>
            (Renders, InShowcase) switch
            {
                (true, true) => "Accepted",
                (true, false) => "Renders, not demonstrated — " + (ShowcaseNote ?? "not in a showcase page"),
                (false, _) => "PENDING — " + (RenderNote ?? "no markup"),
            };
    }

    [Fact]
    public async Task EveryRegisteredVariantHasAnAcceptanceResult()
    {
        IReadOnlyList<Case> cases = await BuildAsync();

        // The report is only honest if it covers the registry exactly: no case invented, none dropped.
        ComponentRegistry registry = Registry();
        int registered = registry.GetAll().Sum(c => c.SupportedVariants.Count);
        Assert.Equal(registered, cases.Count);

        foreach (IComponentDescriptor component in registry.GetAll())
        {
            foreach (ComponentVariant variant in component.SupportedVariants)
            {
                Assert.Contains(
                    cases,
                    c => c.ComponentId == component.Id && c.VariantId == variant.Id);
            }
        }
    }

    [Fact]
    public async Task EveryRegisteredVariantRendersMarkupOfItsOwn()
    {
        // The strong half of the result, asserted rather than only reported: all 185 go through the real renderer.
        IReadOnlyList<Case> cases = await BuildAsync();
        string[] notRendering =
        [
            .. cases.Where(c => !c.Renders).Select(c => $"{c.ComponentId}/{c.VariantId}: {c.RenderNote}"),
        ];

        Assert.Empty(notRendering);
    }

    [Fact]
    public async Task TheAcceptanceReport_IsInSyncWithTheRegistry()
    {
        string expected = Report(await BuildAsync());
        string path = Path.Combine(RepositoryRoot(), "docs", "packages", "StarterKit", "COMPONENT-ACCEPTANCE.md");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static async Task<IReadOnlyList<Case>> BuildAsync()
    {
        ComponentRegistry registry = Registry();
        ComponentLibraryDocument library = ComponentLibraryDocumentTests.CreateLibrary();
        ShowcasePlan showcase = new ShowcaseBlueprintBuilder(registry, new EmbeddedStarterSiteCatalog()).Build();

        List<Case> cases = [];
        foreach (IComponentDescriptor component in registry.GetAll())
        {
            foreach (ComponentVariant variant in component.SupportedVariants)
            {
                (bool renders, string? renderNote) = await RenderAsync(library, component.Id, variant.Id);

                // A component the showcase cannot place at all reports one case with no variant id (site chrome,
                // not a block, no fixture). Fall back to it so every row carries that real reason.
                ShowcaseCase? shown = showcase.Cases.FirstOrDefault(
                        c => c.ComponentId == component.Id && c.VariantId == variant.Id)
                    ?? showcase.Cases.FirstOrDefault(
                        c => c.ComponentId == component.Id && c.VariantId is null);

                cases.Add(new Case(
                    component.Id,
                    component.Name,
                    component.Category,
                    variant.Id,
                    variant.Id == component.DefaultVariantId,
                    renders,
                    renderNote,
                    shown?.Covered == true,
                    shown is null ? "no showcase case at all" : shown.Reason));
            }
        }

        return cases;
    }

    private static async Task<(bool Renders, string? Note)> RenderAsync(
        ComponentLibraryDocument library,
        string componentId,
        string variantId)
    {
        string? html;
        try
        {
            html = await library.RenderComponentHtmlAsync(componentId, variantId);
        }
        catch (Exception ex)
        {
            return (false, ex.GetType().Name + ": " + ex.Message);
        }

        if (string.IsNullOrWhiteSpace(html))
        {
            return (false, "the renderer returned nothing");
        }

        // Markup alone is not enough: the page chrome renders even when the component inside it does not, so the
        // variant has to name itself in the output.
        return html.Contains($"data-umbfy-variant=\"{variantId}\"", StringComparison.Ordinal)
            ? (true, null)
            : (false, "markup carried no data-umbfy-variant=\"" + variantId + "\"");
    }

    private static string Report(IReadOnlyList<Case> cases)
    {
        StringBuilder sb = new();
        sb.Append("# Component acceptance (V1 issue #265)\n\n");
        sb.Append("Generated from the component registry. Do not edit by hand:\n");
        sb.Append("`UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter ComponentAcceptance`.\n\n");
        sb.Append("[COMPONENT-MATRIX.md](./COMPONENT-MATRIX.md) says what exists; this says what is **proven**, one\n");
        sb.Append("row per registered variant. A case with no evidence reads PENDING — it is never left out.\n\n");
        sb.Append("- **Renders** — the real renderer produced markup carrying that variant's own\n");
        sb.Append("  `data-umbfy-variant`, on both Umbraco channels. Asserted, so this is always every row.\n");
        sb.Append("- **Showcase** — the Component Showcase puts that variant on a page a customer can open. Derived\n");
        sb.Append("  from the same plan as [SHOWCASE-ACCEPTANCE.md](./SHOWCASE-ACCEPTANCE.md).\n");
        sb.Append("- **Accepted** — both. Anything else says which half is missing and why.\n\n");

        sb.Append($"- Components: **{cases.Select(c => c.ComponentId).Distinct(StringComparer.Ordinal).Count()}**\n");
        sb.Append($"- Variants: **{cases.Count}**\n");
        sb.Append($"- Accepted: **{cases.Count(c => c.Result == "Accepted")}**\n");
        sb.Append($"- Render but are not demonstrated: **{cases.Count(c => c.Renders && !c.InShowcase)}**\n");
        sb.Append($"- PENDING: **{cases.Count(c => !c.Renders)}**\n\n");

        Case[] notShown = [.. cases.Where(c => c.Renders && !c.InShowcase)];
        if (notShown.Length > 0)
        {
            sb.Append("### Why a variant is not demonstrated\n\n");
            sb.Append("| Reason | Variants |\n| --- | --- |\n");
            foreach (IGrouping<string, Case> reason in notShown
                         .GroupBy(c => c.ShowcaseNote ?? "no reason recorded", StringComparer.Ordinal)
                         .OrderByDescending(g => g.Count()))
            {
                sb.Append("| ").Append(reason.Key).Append(" | ").Append(reason.Count()).Append(" |\n");
            }

            sb.Append('\n');
        }

        sb.Append("## The variants that are not demonstrated\n\n");
        sb.Append("All of them render; none is an unknown. They fall into two kinds, and #265 checked each:\n\n");
        sb.Append("1. **Site chrome** — header, footer, navigation, branding, breadcrumbs, social links. One header\n");
        sb.Append("   is in force at a time, chosen in Site Settings, so the showcase shows the site's own chrome on\n");
        sb.Append("   every page rather than stacking eight headers on one. Switch the variant in Site Settings to\n");
        sb.Append("   see another; the Theme Designer previews them.\n");
        sb.Append("2. **Button Group** — the shared button editor other components use for their own button fields.\n");
        sb.Append("   There is no `umbfyButtonGroup` element type, so it is not a block an editor adds to a page, and\n");
        sb.Append("   its catalogue description now says so. Its two designs are exercised wherever buttons appear.\n");

        sb.Append("#265 closed two mismatches between the registry and the schema rather than reporting them again.\n");
        sb.Append("The Columns component advertised a one-column and a four-column design that no block could store;\n");
        sb.Append("it now advertises the five ratios the two-column block really accepts, written to its own Column\n");
        sb.Append("Widths setting, plus the three-column design, demonstrated with the Three Columns block.\n");
        sb.Append("On the 0.106.0 release candidate the blocks also name that design in `data-umbfy-variant`, so the\n");
        sb.Append("browser pass can tell the six apart (RELEASE-GATES section 25).\n\n");

        sb.Append("## What this does not prove\n\n");
        sb.Append("Rendering markup is not the same as looking right. The browser pass (`04-component-render`) finds\n");
        sb.Append("every Accepted variant on a page on both channels, and `21-variant-gallery` takes a picture of each\n");
        sb.Append("for a person to review (RELEASE-GATES section 25). No row here claims a human has signed one off.\n\n");

        foreach (IGrouping<string, Case> group in cases.GroupBy(c => c.Category, StringComparer.Ordinal))
        {
            sb.Append("## ").Append(group.Key).Append("\n\n");
            sb.Append("| Component | Variant | Renders | Showcase | Result |\n");
            sb.Append("| --- | --- | --- | --- | --- |\n");
            foreach (Case c in group)
            {
                sb.Append("| ").Append(c.ComponentName)
                  .Append(" | `").Append(c.VariantId).Append('`').Append(c.IsDefault ? " (default)" : string.Empty)
                  .Append(" | ").Append(c.Renders ? "yes" : "**no**")
                  .Append(" | ").Append(c.InShowcase ? "yes" : "no")
                  .Append(" | ").Append(c.Result)
                  .Append(" |\n");
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    private static ComponentRegistry Registry()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        return registry;
    }

    private static string RepositoryRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
