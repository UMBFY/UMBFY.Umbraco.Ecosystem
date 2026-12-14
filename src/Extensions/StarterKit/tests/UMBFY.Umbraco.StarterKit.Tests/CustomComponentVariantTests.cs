using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using System.Text.Json;
using System.Reflection;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.104 (#438): layouts a developer registers for a packaged component.</summary>
public sealed class CustomComponentVariantTests
{
    private const string Hero = "umbfy.component.hero";

    private static CustomComponentVariant Variant(string id, string component = Hero, string name = "Split hero") =>
        new(component, id, name);

    private static IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> Accept(
        params CustomComponentVariant[] variants)
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        MarketingComponentRegistration.RegisterAll(probe);
        Dictionary<string, IReadOnlyList<string>> known = probe.GetAll()
            .ToDictionary(c => c.Id, c => (IReadOnlyList<string>)[.. c.SupportedVariants.Select(v => v.Id)], StringComparer.Ordinal);
        return CustomComponentVariants.Accept(variants, id => known.TryGetValue(id, out IReadOnlyList<string>? ids) ? ids : null);
    }

    // ---------------------------------------------------------------- the id

    [Theory]
    [InlineData("acme.split-hero")]
    [InlineData("acme-studio.hero2")]
    [InlineData("a.b")]
    public void ANamespacedId_IsAccepted(string id) => Assert.Null(CustomComponentVariantRules.Reject(Variant(id)));

    [Theory]
    [InlineData("split-hero")]            // no vendor: two developers would collide
    [InlineData("Acme.SplitHero")]        // upper case: the id reaches a file path and a stored value
    [InlineData("acme.")]
    [InlineData(".split")]
    [InlineData("acme..split")]
    [InlineData("acme.split hero")]
    [InlineData("acme/../split")]
    public void AnIdThatIsNotNamespacedAndLowerCase_IsRefused(string id) =>
        Assert.NotNull(CustomComponentVariantRules.Reject(Variant(id)));

    [Fact]
    public void ThePackagesOwnVendor_IsNotForTheTaking() =>
        Assert.Contains("keeps for itself", CustomComponentVariantRules.Reject(Variant("umbfy.split-hero")), StringComparison.Ordinal);

    [Fact]
    public void ALayoutWithNoName_IsRefused() =>
        Assert.NotNull(CustomComponentVariantRules.Reject(new CustomComponentVariant(Hero, "acme.split", " ")));

    [Fact]
    public void ALayoutThatNamesNoComponent_IsRefused() =>
        Assert.NotNull(CustomComponentVariantRules.Reject(new CustomComponentVariant(" ", "acme.split", "Split")));

    // ---------------------------------------------------------------- what reaches a component

    [Fact]
    public void AGoodLayout_JoinsItsComponent()
    {
        IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> accepted = Accept(Variant("acme.split-hero"));
        Assert.Equal("acme.split-hero", Assert.Single(accepted[Hero]).Id);
    }

    [Fact]
    public void ALayoutForAComponentThatIsNotThere_IsLeftOut() =>
        Assert.Empty(Accept(Variant("acme.split-hero", component: "umbfy.component.nothing")));

    [Fact]
    public void ALayoutRegisteredTwice_CountsOnce() =>
        Assert.Single(Accept(Variant("acme.split-hero"), Variant("acme.split-hero", name: "Again"))[Hero]);

    [Fact]
    public void ALayoutIdTheComponentAlreadyUses_IsLeftOut()
    {
        // Not that a packaged id could be namespaced today, but the check is what keeps a built-in layout safe.
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        string taken = probe.GetRequired(Hero).SupportedVariants[0].Id;
        IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> accepted = CustomComponentVariants.Accept(
            [new CustomComponentVariant(Hero, "acme.split", "Split")],
            _ => [taken, "acme.split"]);

        Assert.Empty(accepted);
    }

    // ---------------------------------------------------------------- the component it joins

    [Fact]
    public void TheComponent_KeepsItsOwnLayouts_AndGainsTheNewOne()
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        IComponentDescriptor packaged = probe.GetRequired(Hero);

        IComponentDescriptor extended = CustomComponentVariants.Extend(
            packaged,
            [new CustomComponentVariant(Hero, "acme.split", "Split", AssetDependencies: ["acme-hero-css"])]);

        Assert.Equal(
            [.. packaged.SupportedVariants.Select(v => v.Id), "acme.split"],
            extended.SupportedVariants.Select(v => v.Id));
        Assert.Equal(packaged.DefaultVariantId, extended.DefaultVariantId);
        Assert.Equal(packaged.ViewFolder, extended.ViewFolder);
        Assert.Contains("acme-hero-css", extended.RequiredAssetDependencies);
        Assert.All(packaged.RequiredAssetDependencies, a => Assert.Contains(a, extended.RequiredAssetDependencies));

        // The packaged descriptor is untouched: the wrapper never writes back.
        Assert.DoesNotContain("acme.split", packaged.SupportedVariants.Select(v => v.Id));
    }

    [Fact]
    public void WithNothingRegistered_TheComponentIsTheSameObject()
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        IComponentDescriptor packaged = probe.GetRequired(Hero);
        Assert.Same(packaged, CustomComponentVariants.Extend(packaged, []));
    }

    // ---------------------------------------------------------------- the Razor partial it resolves to

    [Fact]
    public void ANamespacedLayout_ResolvesToItsVendorsOwnFolder()
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        IComponentDescriptor hero = probe.GetRequired(Hero);
        ComponentVariantResolver resolver = new();

        Assert.Equal(
            $"~/Views/Partials/Umbfy/Components/{hero.ViewFolder}/acme/SplitHero.cshtml",
            resolver.ResolveViewName(hero, new ComponentVariant("acme.split-hero", "Split hero", "")));

        // A packaged layout still resolves to the file the package deploys.
        Assert.Equal(
            $"~/Views/Partials/Umbfy/Components/{hero.ViewFolder}/Centered.cshtml",
            resolver.ResolveViewName(hero, new ComponentVariant("centered", "Centered", "")));
    }

    // ---------------------------------------------------------------- what the picker is told

    [Fact]
    public void ThePicker_IsGivenTheNameTheDeveloperWrote()
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        IComponentDescriptor extended = CustomComponentVariants.Extend(
            probe.GetRequired(Hero),
            [new CustomComponentVariant(Hero, "acme.split", "Split hero", "Beside a photo.")]);

        IReadOnlyDictionary<string, string> labels =
            StarterKitComponentSchemaInstaller.RegisteredLayoutLabels(extended)!;

        using JsonDocument written = JsonDocument.Parse(labels["customVariants"]);
        JsonElement only = Assert.Single(written.RootElement.EnumerateArray().ToArray());
        Assert.Equal("acme.split", only.GetProperty("id").GetString());
        Assert.Equal("Split hero", only.GetProperty("name").GetString());
        Assert.Equal("Beside a photo.", only.GetProperty("description").GetString());
    }

    [Fact]
    public void AComponentWithNoRegisteredLayout_TellsThePickerNothingExtra()
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        Assert.Null(StarterKitComponentSchemaInstaller.RegisteredLayoutLabels(probe.GetRequired(Hero)));
    }

    // ---------------------------------------------------------------- the schema stamp

    [Fact]
    public void RegisteringALayout_ChangesTheSchemaStamp_SoThePickerIsRewritten()
    {
        StarterKitOptions options = new();
        string none = StarterKitSchemaStartupHandler.CurrentStamp(options);
        string one = StarterKitSchemaStartupHandler.CurrentStamp(options, [Variant("acme.split-hero")]);
        string two = StarterKitSchemaStartupHandler.CurrentStamp(options, [Variant("acme.split-hero"), Variant("acme.wide")]);

        Assert.NotEqual(none, one);
        Assert.NotEqual(one, two);

        // Order and repetition are not a change: a restart must not look like an upgrade.
        Assert.Equal(
            two,
            StarterKitSchemaStartupHandler.CurrentStamp(options, [Variant("acme.wide"), Variant("acme.split-hero"), Variant("acme.wide")]));

        // An empty registration list is the same as none at all, so sites without any keep their stamp.
        Assert.Equal(none, StarterKitSchemaStartupHandler.CurrentStamp(options, []));

        // The demo suffix stays last, where the stamp's other readers expect it.
        Assert.EndsWith(
            "|demo",
            StarterKitSchemaStartupHandler.CurrentStamp(new StarterKitOptions { InstallDemoDocumentTypes = true }, [Variant("acme.split-hero")]),
            StringComparison.Ordinal);
    }

    [Theory]
    // A namespaced layout: the vendor's own folder first, then the component's default partial.
    [InlineData("acme.split-hero", "~/Views/Partials/Umbfy/Components/Hero/acme/SplitHero.cshtml;~/Views/Partials/Umbfy/Components/Hero/Default.cshtml")]
    // A packaged layout is unchanged.
    [InlineData("centered", "~/Views/Partials/Umbfy/Components/Hero/Centered.cshtml;~/Views/Partials/Umbfy/Components/Hero/Default.cshtml")]
    [InlineData("default", "~/Views/Partials/Umbfy/Components/Hero/Default.cshtml")]
    // Nothing a stored value can do reaches outside the component's folder.
    [InlineData("../../evil", "~/Views/Partials/Umbfy/Components/Hero/Evil.cshtml;~/Views/Partials/Umbfy/Components/Hero/Default.cshtml")]
    [InlineData("acme/../x.y", "~/Views/Partials/Umbfy/Components/Hero/acme/Xy.cshtml;~/Views/Partials/Umbfy/Components/Hero/Default.cshtml")]
    public void TheBlockRenderer_LooksForTheRightPartials(string variantId, string expected)
    {
        MethodInfo candidates = typeof(UmbfyBlockRenderer)
            .GetMethod("CandidateViews", BindingFlags.NonPublic | BindingFlags.Static)!;
        UmbfyBlockView view = new(null, "Hero", variantId, new object(), () => string.Empty);

        IEnumerable<string> paths = (IEnumerable<string>)candidates.Invoke(null, [view])!;

        Assert.Equal(expected.Split(';'), paths);
    }

    [Fact]
    public void AnUnknownLayoutId_FallsBackToTheComponentsDefault_AndKeepsNothingUnsafe()
    {
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        IComponentDescriptor hero = probe.GetRequired(Hero);
        ComponentVariantResolver resolver = new();

        // A layout whose package was removed: the stored id no longer matches, so the default renders.
        Assert.Equal(hero.DefaultVariantId, resolver.Resolve(hero, "acme.gone").Id);
    }
}
