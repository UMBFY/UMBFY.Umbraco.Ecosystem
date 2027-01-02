using System.Text;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 Phase 2: the Component Showcase is generated from the registry, so these tests are the acceptance record.
/// Every registered component produces a case, covered or not; a component that cannot be demonstrated must say
/// why. Regenerate the report with UMBFY_UPDATE_GENERATED=1 dotnet test --filter Showcase.
/// </summary>
public sealed class ShowcaseBlueprintTests
{
    private static ShowcasePlan Plan(bool allOptions = false)
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        return new ShowcaseBlueprintBuilder(registry, new EmbeddedStarterSiteCatalog(),
            Microsoft.Extensions.Options.Options.Create(new Core.StarterKitOptions { Showcase = { AllOptions = allOptions } })).Build();
    }

    [Fact]
    public void AllOptions_AddsPagesUnderEveryComponent_AndChangesNothingElse()
    {
        static BlueprintPage[] Pages(ShowcasePlan plan) => [.. plan.Pages.SelectMany(p => p.SelfAndDescendants())];
        ShowcasePlan all = Plan(allOptions: true);
        BlueprintPage[] plain = Pages(Plan());
        BlueprintPage[] full = Pages(all);

        // The option pages are extra: every page a website already has keeps its ref and its blocks.
        Assert.All(plain, p => Assert.Equal(p.Blocks?.ToJsonString(), full.Single(f => f.Ref == p.Ref).Blocks?.ToJsonString()));
        Assert.Equal(full.Length, full.Select(p => p.Ref).Distinct(StringComparer.Ordinal).Count());
        Assert.All(full, p => Assert.Equal(true, (bool?)p.Values[SiteBuilderAliases.NoIndex]));
        foreach (string suffix in new[] { "hero-media", "hero-backgrounds", "hero-settings", "hero-slider-settings", "team-backgrounds", "team-settings" })
        {
            Assert.Contains(full, p => p.Ref == "showcase-" + suffix);
        }

        // Every picture and the video exist, so no example shows an empty frame.
        HashSet<string> declared = [.. all.Media.Select(m => m.Ref)];
        Assert.All(MediaTokens(all), token => Assert.Contains(token.Ref, declared));
        EmbeddedStarterSiteCatalog catalog = new();
        Assert.All(all.Media, m => Assert.True(((IStarterSiteCatalog)catalog).HasMedia(m.Template), m.Template));
        Assert.Equal("umbracoMediaVideo", StarterMediaFiles.MediaType("motion.webm"));
    }

    [Fact]
    public void TheIndexAndCategoryPages_ListTheirOwnPages_NotTheWebsite()
    {
        foreach (BlueprintPage page in Plan().Pages.SelectMany(p => p.SelfAndDescendants()).Where(p => p.Children.Any(c => c.Ref != "showcase-design-system")))
        {
            if (page.Blocks?.OfType<JsonObject>().FirstOrDefault(b => (string?)b["type"] == "siteMap") is { } map)
            {
                Assert.Equal("$page:" + page.Ref, (string?)map["startPage"]);
            }
        }
    }

    [Fact]
    public void TheOptionPages_ShowEveryColourScheme_Look_AndSliderStyle()
    {
        Dictionary<string, string> text = Plan(allOptions: true).Pages.SelectMany(p => p.SelfAndDescendants())
            .Where(p => p.Blocks is not null).ToDictionary(p => p.Ref, p => p.Blocks!.ToJsonString());
        Assert.All(ThemeEngine.Designer.ColorSchemes.BuiltIn, s => Assert.Contains($"\"schemeId\":\"{s.Id}\"", text["showcase-team-backgrounds"], StringComparison.Ordinal));
        Assert.All(new[] { "card", "outlined", "elevated", "tinted", "inverted" }, l => Assert.Contains($"\"preset\":\"{l}\"", text["showcase-hero-backgrounds"], StringComparison.Ordinal));
        Assert.All(HeroSliderComponent.Instance.SupportedVariants, v => Assert.Contains($"\"variant\":\"{v.Id}\"", text["showcase-hero-slider-settings"], StringComparison.Ordinal));
    }

    /// <summary>Every <c>$media:</c> token anywhere in the plan, with the page it was found on.</summary>
    private static List<(string Page, string Ref)> MediaTokens(ShowcasePlan plan)
    {
        List<(string, string)> found = [];
        void Walk(string page, JsonNode? node)
        {
            switch (node)
            {
                case JsonArray array:
                    foreach (JsonNode? item in array)
                    {
                        Walk(page, item);
                    }

                    break;
                case JsonObject obj:
                    foreach (KeyValuePair<string, JsonNode?> pair in obj)
                    {
                        Walk(page, pair.Value);
                    }

                    break;
                case JsonValue value when value.TryGetValue(out string? text) && text is not null &&
                                          text.StartsWith(BlueprintTokens.Media, StringComparison.Ordinal):
                    found.Add((page, text[BlueprintTokens.Media.Length..]));
                    break;
            }
        }

        foreach (BlueprintPage page in plan.Pages.SelectMany(p => p.SelfAndDescendants()))
        {
            Walk(page.Name, page.Values);
            Walk(page.Name, page.Blocks);
        }

        return found;
    }

    [Fact]
    public void EveryPageAReferenceNames_IsOneThePlanCreates_SoAPageListingHasSomethingToList()
    {
        // A fixture harvested from a starter site named that site's pages ("content": "$page:insights"), which the
        // showcase does not create; the Page Listing then listed nothing and was hidden as empty.
        ShowcasePlan plan = Plan();
        HashSet<string> refs = plan.Pages.SelectMany(p => p.SelfAndDescendants()).Select(p => p.Ref).ToHashSet(StringComparer.Ordinal);
        List<string> dangling = [];
        void Walk(string page, JsonNode? node)
        {
            switch (node)
            {
                case JsonArray array:
                    foreach (JsonNode? item in array)
                    {
                        Walk(page, item);
                    }

                    break;
                case JsonObject obj:
                    foreach (KeyValuePair<string, JsonNode?> pair in obj)
                    {
                        Walk(page, pair.Value);
                    }

                    break;
                case JsonValue value when value.TryGetValue(out string? text) && text is not null &&
                                          text.StartsWith(BlueprintTokens.Page, StringComparison.Ordinal) &&
                                          !refs.Contains(text[BlueprintTokens.Page.Length..]):
                    dangling.Add($"{page}: {text}");
                    break;
            }
        }

        foreach (BlueprintPage page in plan.Pages.SelectMany(p => p.SelfAndDescendants()))
        {
            Walk(page.Name, page.Blocks);
        }

        Assert.Empty(dangling);
        Assert.Contains(
            plan.Pages.SelectMany(p => p.SelfAndDescendants()).Single(p => p.Name == "Page Listing").Blocks.OfType<JsonObject>(),
            b => (string?)b["type"] == "listing" && (string?)b["content"] == BlueprintTokens.Page + ShowcaseBlueprintBuilder.IndexRef);
    }

    [Fact]
    public void EveryDemonstrationImageThePagesAskFor_IsOneThePlanCreates()
    {
        // A reference the plan never creates is dropped on install (MediaItems skips it) or renders as a broken
        // image, and neither is caught by a page count: the install reports success either way.
        ShowcasePlan plan = Plan();
        HashSet<string> created = new(plan.Media.Select(m => m.Ref), StringComparer.Ordinal);
        List<(string Page, string Ref)> asked = MediaTokens(plan);

        Assert.NotEmpty(asked);
        string[] dangling = [.. asked.Where(a => !created.Contains(a.Ref)).Select(a => $"{a.Page} → {a.Ref}").Distinct()];
        Assert.Equal([], dangling);
    }

    [Fact]
    public void TheCardAndMediaPages_ActuallyShowAPicture()
    {
        // The pages whose whole point is a picture must carry one, or the showcase demonstrates an empty shell.
        ShowcasePlan plan = Plan();
        ILookup<string, string> byPage = MediaTokens(plan).ToLookup(t => t.Page, t => t.Ref, StringComparer.OrdinalIgnoreCase);

        foreach (string page in new[] { "Card Grid", "Image Gallery", "Logo Wall", "CTA Banner" })
        {
            BlueprintPage? found = plan.Pages
                .SelectMany(p => p.SelfAndDescendants())
                .FirstOrDefault(p => string.Equals(p.Name, page, StringComparison.OrdinalIgnoreCase));
            if (found is null)
            {
                continue;
            }

            Assert.True(byPage[page].Any(), $"the {page} page demonstrates no image");
        }
    }

    [Fact]
    public void EveryRegisteredComponent_HasAnExplicitResult()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        ShowcasePlan plan = Plan();

        foreach (IComponentDescriptor component in registry.GetAll())
        {
            Assert.Contains(plan.Cases, c => c.ComponentId == component.Id);
        }

        // A gap is allowed, silence is not.
        Assert.All(plan.Gaps, gap => Assert.False(string.IsNullOrWhiteSpace(gap.Reason)));
        Assert.All(plan.Covered, c => Assert.NotNull(c.VariantId));
    }

    [Fact]
    public void ACoveredComponent_ShowsEveryOneOfItsVariants_WithTheDefaultMarked()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        ShowcasePlan plan = Plan();

        foreach (IGrouping<string, ShowcaseCase> group in plan.Cases
                     .Where(c => c.VariantId is not null)
                     .GroupBy(c => c.ComponentId, StringComparer.Ordinal))
        {
            IComponentDescriptor component = registry.GetRequired(group.Key);

            // Every variant the descriptor declares has a result; one of them is marked as the default. A variant
            // the component's settings cannot store is a reported gap, not a silent omission.
            Assert.Equal(
                component.SupportedVariants.Select(v => v.Id).Order(StringComparer.Ordinal),
                group.Select(c => c.VariantId!).Order(StringComparer.Ordinal));
            Assert.Single(group, c => c.IsDefaultVariant);
            Assert.All(group.Where(c => !c.Covered), c => Assert.Equal(ShowcaseGaps.VariantNotStored, c.Reason));
        }
    }

    [Fact]
    public void ThePages_AreValidBlueprintPages_HiddenFromSearchEngines()
    {
        ShowcasePlan plan = Plan();
        StarterSiteBlueprint blueprint = AsBlueprint(plan);

        BlueprintValidationResult validation = BlueprintParser.Validate(blueprint, ((IStarterSiteCatalog)new EmbeddedStarterSiteCatalog()).HasMedia);
        Assert.True(validation.IsValid, string.Join(" ", validation.Errors));

        foreach (BlueprintPage page in blueprint.AllPages().Skip(1))
        {
            Assert.True((bool?)page.Values[SiteBuilderAliases.NoIndex] == true, page.Ref + " must be noindex");
        }
    }

    [Fact]
    public void EveryBlockItPlaces_IsAKnownBlockType_AndEveryMediaItUses_IsDeclared()
    {
        ShowcasePlan plan = Plan();
        HashSet<string> declared = plan.Media.Select(m => m.Ref).ToHashSet(StringComparer.Ordinal);

        foreach (BlueprintPage page in plan.Pages.SelectMany(p => p.SelfAndDescendants()))
        {
            Walk(page.Blocks, declared);
        }
    }

    private static void Walk(JsonNode? node, HashSet<string> declaredMedia)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["type"] is JsonValue typeValue && typeValue.TryGetValue(out string? type))
                {
                    Assert.True(BlueprintValueConverter.BlockTypes.ContainsKey(type), "Unknown block type " + type);
                }

                foreach (KeyValuePair<string, JsonNode?> pair in obj)
                {
                    if (pair.Value is JsonValue value && value.TryGetValue(out string? text) &&
                        text.StartsWith(BlueprintTokens.Media, StringComparison.Ordinal))
                    {
                        Assert.Contains(text[BlueprintTokens.Media.Length..], declaredMedia, StringComparer.Ordinal);
                        continue;
                    }

                    Walk(pair.Value, declaredMedia);
                }

                break;
            case JsonArray array:
                foreach (JsonNode? item in array)
                {
                    Walk(item, declaredMedia);
                }

                break;
        }
    }

    [Fact]
    public void TheAcceptanceReport_IsInSyncWithTheRegistry()
    {
        ShowcasePlan plan = Plan();
        string expected = Report(plan);
        string path = Path.Combine(RepositoryRoot(), "docs", "packages", "StarterKit", "SHOWCASE-ACCEPTANCE.md");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static StarterSiteBlueprint AsBlueprint(ShowcasePlan plan) =>
        new("showcase", "Component Showcase", "", "", "showcase", "blank", "Showcase", null, [], plan.Media, plan.Pages[0]);

    private static string Report(ShowcasePlan plan)
    {
        StringBuilder sb = new();
        sb.Append("# Component Showcase — acceptance\n\n");
        sb.Append("Generated from the component registry. Do not edit by hand:\n");
        sb.Append("`UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter Showcase`.\n\n");
        sb.Append("Every registered component appears below. **Covered** means the showcase renders that variant on\n");
        sb.Append("the component's page; a component that is not covered says why rather than disappearing.\n\n");
        sb.Append($"- Components: **{plan.Cases.Select(c => c.ComponentId).Distinct(StringComparer.Ordinal).Count()}**\n");
        sb.Append($"- Variants covered: **{plan.Covered.Count()}**\n");
        sb.Append($"- Components with no page at all: **{plan.Gaps.Count(c => c.VariantId is null)}**\n");
        sb.Append($"- Variants reported as gaps: **{plan.Gaps.Count(c => c.VariantId is not null)}**\n\n");

        foreach (IGrouping<string, ShowcaseCase> category in plan.Cases.GroupBy(c => c.Category, StringComparer.Ordinal))
        {
            sb.Append("## ").Append(category.Key).Append("\n\n");
            sb.Append("| Component | Variant | Result |\n| --- | --- | --- |\n");
            foreach (ShowcaseCase c in category)
            {
                string variant = c.VariantId is null ? "—" : "`" + c.VariantId + "`" + (c.IsDefaultVariant ? " (default)" : "");
                sb.Append("| ").Append(c.Name).Append(" | ").Append(variant).Append(" | ")
                  .Append(c.Covered ? "Covered" : "Not covered — " + c.Reason).Append(" |\n");
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    /// <summary>
    /// Removal is by recorded key, so a demonstration page the editor had moved out of the showcase — into
    /// their own part of the tree, because they wanted to keep it — was deleted with the rest. Only the index
    /// page and what still sits under it is removed now; anything moved out is kept and reported.
    /// </summary>
    [Fact]
    public void ADemonstrationPageMovedOutOfTheShowcase_IsNotRemovedWithIt()
    {
        string source = File.ReadAllText(Path.Combine(
            SourceRoot(),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Showcase/ShowcaseInstaller.cs"));

        int removal = source.IndexOf("public async Task<ShowcaseRemovalResult> RemoveAsync", StringComparison.Ordinal);
        Assert.True(removal > 0, "RemoveAsync was renamed; this guard has to move with it.");
        string body = source[removal..];

        Assert.Contains("ShowcaseBlueprintBuilder.IndexRef", body, StringComparison.Ordinal);
        Assert.Contains("!AncestorIds(node).Contains(indexPage.Id)", body, StringComparison.Ordinal);
        Assert.Contains("you moved it out of the showcase", body, StringComparison.Ordinal);
    }

    /// <summary>
    /// Merge blocker: removal read only the first 500 children of each page, so a customer page past them went
    /// unseen and was deleted with its parent. Every paged read now goes to the end.
    /// </summary>
    [Fact]
    public void Paged_reads_go_to_the_end_lazily_and_stop_on_an_empty_page()
    {
        int[] items = Enumerable.Range(0, 1201).ToArray();
        List<long> pagesRead = [];
        (IEnumerable<int>, long) Read(long page, int size)
        {
            pagesRead.Add(page);
            return (items.Skip((int)(page * size)).Take(size), items.Length);
        }

        Assert.Equal(items, ShowcaseInstaller.AllPages<int>(Read));
        Assert.Equal([0L, 1L, 2L], pagesRead);

        // A customer page on the third page is found.
        pagesRead.Clear();
        Assert.Equal(1100, ShowcaseInstaller.AllPages<int>(Read).First(i => i == 1100));
        Assert.Equal([0L, 1L, 2L], pagesRead);

        // Lazy: a hit on the first page reads no further.
        pagesRead.Clear();
        Assert.Equal(3, ShowcaseInstaller.AllPages<int>(Read).First(i => i == 3));
        Assert.Equal([0L], pagesRead);

        // A total that overstates what is there cannot loop forever.
        Assert.Empty(ShowcaseInstaller.AllPages<int>((_, _) => ([], 10_000)));
    }

    [Fact]
    public void No_showcase_read_stops_at_its_first_page()
    {
        string source = File.ReadAllText(Path.Combine(
            SourceRoot(),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Showcase/ShowcaseInstaller.cs"));

        // Only a count may read one fixed page (GetPagedChildren(id, 0, 1, out total)).
        string[] firstPageReads = System.Text.RegularExpressions.Regex
            .Matches(source, @"GetPaged\w+\([^,]+,\s*0\s*,\s*(\d+)")
            .Select(m => m.Value)
            .Where(m => !m.EndsWith(" 1", StringComparison.Ordinal) && !m.EndsWith(",1", StringComparison.Ordinal))
            .ToArray();
        Assert.Empty(firstPageReads);
    }

    /// <summary>
    /// A locked site database is the one showcase failure the person can act on, and it reached them as a raw
    /// SQLite string wrapped in an AggregateException. It is reported in plain words now, and anything else
    /// still reports what it actually said.
    /// </summary>
    [Fact]
    public void ALockedSiteDatabase_IsReportedInWordsThePersonCanAct0n()
    {
        Exception locked = new AggregateException(
            "One or more errors occurred.",
            new InvalidOperationException("SQLite Error 5: 'database is locked'."));

        string explained = ShowcaseInstaller.Explain(locked);

        Assert.Contains("locked by something else writing to it", explained, StringComparison.Ordinal);
        Assert.Contains("nothing was changed", explained, StringComparison.Ordinal);
        Assert.DoesNotContain("SQLite Error 5", explained, StringComparison.Ordinal);

        Assert.Equal("disk full", ShowcaseInstaller.Explain(new IOException("disk full")));
    }

    /// <summary>
    /// A late failure leaves what the install already wrote: pages are published through the content service,
    /// which commits as it goes. Reporting only "could not be installed" sent the person looking for a clean
    /// website that was not there, so the failure now reports what is standing on it.
    /// </summary>
    [Fact]
    public void AFailedInstall_SaysWhatItLeftOnTheWebsite()
    {
        string source = File.ReadAllText(Path.Combine(
            SourceRoot(),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Showcase/ShowcaseInstaller.cs"));

        int at = source.IndexOf("The Component Showcase could not be installed for", StringComparison.Ordinal);
        Assert.True(at > 0, "the install's failure path was renamed; this guard has to move with it.");
        string handler = source[at..(at + 1800)];

        Assert.Contains("ShowcaseStatus left = Status(homeKey);", handler, StringComparison.Ordinal);
        Assert.Contains("were written to the website before this failed", handler, StringComparison.Ordinal);
        Assert.Contains("remove the showcase to clear them", handler, StringComparison.Ordinal);
    }

    private static string SourceRoot()
    {
        string dir = Path.GetDirectoryName(typeof(ShowcaseBlueprintTests).Assembly.Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
