using System.Reflection;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #436, first acceptance criterion: every component the registry actually ships, with the styles and
/// shared compositions it carries. The matrix is generated from the registry and the schema installer's own
/// composition targets, so it cannot drift from the code: changing either without regenerating fails this test.
/// Regenerate with UMBFY_UPDATE_GENERATED=1 dotnet test --filter ComponentMatrix.
/// </summary>
public sealed class ComponentMatrixTests
{
    [Fact]
    public void ComponentMatrix_DocIsInSyncWithTheRegistry()
    {
        string expected = Build();
        string path = Path.Combine(RepositoryRoot(), "docs", "packages", "StarterKit", "COMPONENT-MATRIX.md");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryComponent_HasAStyleItDefaultsTo_AndEveryStyleIsDistinct()
    {
        foreach (IComponentDescriptor component in Registry().GetAll())
        {
            string[] ids = [.. component.SupportedVariants.Select(v => v.Id)];
            Assert.Equal(ids.Length, ids.Distinct(StringComparer.Ordinal).Count());
            Assert.Contains(component.DefaultVariantId, ids, StringComparer.Ordinal);
            Assert.All(component.SupportedVariants, v => Assert.False(string.IsNullOrWhiteSpace(v.Name)));
        }
    }

    [Fact]
    public void EverySectionWithASectionHeader_CarriesTheIntroAndOutroSwitches()
    {
        // The intro/outro targets are derived from the heading targets, minus the two blocks whose heading is
        // their own content. This pins that the derivation still covers what the matrix claims.
        Assert.All(
            StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets,
            key => Assert.Contains(key, StarterKitComponentSchemaInstaller.HeadingCompositionTargets));
        Assert.DoesNotContain(ComponentSchemaAliases.HeroContentKey, StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets);
        Assert.DoesNotContain(ComponentSchemaAliases.CtaBannerContentKey, StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets);
    }

    [Fact]
    public void EveryComponentsContentElement_IsInTheAliasCatalogue()
    {
        // The matrix reads the shared compositions by content type key, so an alias the catalogue does not know
        // would silently read as "no heading, no intro" instead of failing.
        Dictionary<string, Guid> keys = ContentKeys();
        string[] withoutElement =
        [
            .. Registry().GetAll()
                .Where(c => !keys.ContainsKey(c.ContentElementAlias))
                .Select(c => c.Id)
                .Order(StringComparer.Ordinal),
        ];

        // Everything else is a block an editor adds to a Block Grid, so it must have an element type behind it;
        // without one the matrix would quietly read "no heading, no intro" instead of failing.
        Assert.Equal(NotBlocks.Order(StringComparer.Ordinal), withoutElement);
    }

    /// <summary>
    /// Registered components that are not blocks an editor adds to a Block Grid, so no element type stands
    /// behind them: the logo comes from Global Configuration, breadcrumbs are placed by the page layout, and a
    /// button group is a field inside other blocks.
    /// </summary>
    private static readonly HashSet<string> NotBlocks = new(StringComparer.Ordinal)
    {
        StarterKitConstants.BrandingComponentId,
        StarterKitConstants.BreadcrumbsComponentId,
        StarterKitConstants.ButtonGroupComponentId,
    };

    private static ComponentRegistry Registry()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        return registry;
    }

    [Fact]
    public void EveryStyleThePickerOffers_IsImplementedSomewhere()
    {
        // #436: a style an editor can pick must be implemented — a CSS modifier, a renderer branch or a Razor
        // partial. Without this a picker can offer a card that renders exactly like the default.
        string package = Path.Combine(RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit");
        string haystack = string.Concat(
            Directory.EnumerateFiles(Path.Combine(package, "Components"), "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles(Path.Combine(package, "SiteBuilder"), "*.cs", SearchOption.AllDirectories))
                .Concat(Directory.EnumerateFiles(Path.Combine(package, "Client", "public"), "*.css", SearchOption.AllDirectories))
                .Concat(Directory.EnumerateFiles(Path.Combine(package, "Views"), "*.cshtml", SearchOption.AllDirectories))
                .Select(File.ReadAllText));

        List<string> missing = [];
        foreach (IComponentDescriptor component in Registry().GetAll())
        {
            foreach (ComponentVariant variant in component.SupportedVariants)
            {
                if (!haystack.Contains(variant.Id, StringComparison.Ordinal))
                {
                    missing.Add(component.Id + " / " + variant.Id);
                }
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void EveryRegisteredComponent_HasAPreviewInTheComponentLibrary()
    {
        // #436: the Component Playground previews a component in each of its styles, and the render coverage
        // tests run off the same list. A registered component missing from it is a component nobody looks at.
        HashSet<string> previewed = new(
            new UMBFY.Umbraco.StarterKit.Components.Demo.ComponentLibraryDocument(
                    null!, null!, null!, null!, null!, null!, null!)
                .ExpectedVariants()
                .Select(v => v.ComponentId),
            StringComparer.Ordinal);

        string[] missing =
        [
            .. Registry().GetAll().Select(c => c.Id).Where(id => !previewed.Contains(id)).Order(StringComparer.Ordinal),
        ];

        Assert.Empty(missing);
    }

    /// <summary>Element alias -> content type key, read from the alias catalogue (`X` and `XKey` pairs).</summary>
    private static Dictionary<string, Guid> ContentKeys()
    {
        FieldInfo[] fields =
        [
            .. typeof(ComponentSchemaAliases).GetFields(BindingFlags.Public | BindingFlags.Static),
            .. typeof(UMBFY.Umbraco.StarterKit.SiteBuilder.SiteBuilderAliases).GetFields(BindingFlags.Public | BindingFlags.Static),
        ];
        Dictionary<string, Guid> keys = new(StringComparer.Ordinal);
        foreach (FieldInfo field in fields.Where(f => f.FieldType == typeof(string)))
        {
            FieldInfo? key = fields.FirstOrDefault(f => f.Name == field.Name + "Key" && f.FieldType == typeof(Guid));
            if (key is not null && field.GetValue(null) is string alias && !keys.ContainsKey(alias))
            {
                keys[alias] = (Guid)key.GetValue(null)!;
            }
        }

        return keys;
    }

    private static string Build()
    {
        Dictionary<string, Guid> keys = ContentKeys();
        StringBuilder sb = new();
        sb.Append("# Component matrix\n\n");
        sb.Append("Generated from the component registry and the schema installer's composition targets.\n");
        sb.Append("Do not edit by hand: `UMBFY_UPDATE_GENERATED=1 dotnet test ");
        sb.Append("src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter ComponentMatrix`.\n\n");
        sb.Append("**Intro/Outro** is the shared `umbfyBlockIntro` / `umbfyBlockOutro` pair (#435): a switch that\n");
        sb.Append("hides the section header, and an optional closing block. **Heading** is the shared heading\n");
        sb.Append("composition. Capabilities come from `ComponentCapability` on the descriptor.\n\n");

        foreach (IGrouping<string, IComponentDescriptor> category in Registry().GetAll()
            .GroupBy(c => c.Category, StringComparer.Ordinal)
            .OrderBy(g => g.Min(c => c.CatalogSortOrder)))
        {
            sb.Append("## ").Append(category.Key).Append("\n\n");
            sb.Append("| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |\n");
            sb.Append("| --- | --- | --- | --- | --- | --- | --- |\n");
            foreach (IComponentDescriptor c in category.OrderBy(c => c.CatalogSortOrder).ThenBy(c => c.Id, StringComparer.Ordinal))
            {
                bool known = keys.TryGetValue(c.ContentElementAlias, out Guid key);
                sb.Append("| ").Append(c.Name).Append(" (`").Append(c.Id).Append("`) ");
                sb.Append("| ").Append(known ? "`" + c.ContentElementAlias + "`" : "not a block").Append(' ');
                sb.Append("| ").Append(c.SupportedVariants.Count == 0 ? "—" : string.Join(", ", c.SupportedVariants.Select(v => "`" + v.Id + "`"))).Append(' ');
                sb.Append("| `").Append(c.DefaultVariantId).Append("` ");
                sb.Append("| ").Append(Mark(known && StarterKitComponentSchemaInstaller.HeadingCompositionTargets.Contains(key))).Append(' ');
                sb.Append("| ").Append(Mark(known && StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets.Contains(key))).Append(' ');
                sb.Append("| ").Append(Capabilities(c.Capabilities)).Append(" |\n");
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    private static string Mark(bool value) => value ? "yes" : "—";

    private static string Capabilities(ComponentCapability capabilities)
    {
        string[] names =
        [
            .. Enum.GetValues<ComponentCapability>()
                .Where(v => v != ComponentCapability.None && capabilities.HasFlag(v))
                .Select(v => v.ToString().Replace("Supports", string.Empty, StringComparison.Ordinal)),
        ];

        return names.Length == 0 ? "—" : string.Join(", ", names);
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
