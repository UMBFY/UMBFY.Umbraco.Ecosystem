using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.77: every block's settings as pictures, in the same tabs and order, with nothing rewritten on each upgrade.</summary>
public sealed partial class Sk077SettingsTests
{
    private static readonly string Schema = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema");
    private static readonly string Pictures = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/visual-choices.ts"));

    [Fact]
    public void EveryVisualChoiceDataType_HasAPictureSet()
    {
        string installers = string.Concat(Directory.GetFiles(Schema, "*.cs").Select(File.ReadAllText));
        string[] visuals = VisualName().Matches(installers).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Distinct().ToArray();

        Assert.Superset(
            new HashSet<string>(["column-ratio", "media-width", "footer-columns", "footer-phone", "item-align", "header-shape", "header-height", "header-edge", "contact-form", "newsletter"]),
            visuals.ToHashSet());
        foreach (string visual in visuals)
        {
            Assert.True(Pictures.Contains($"\"{visual}\"", StringComparison.Ordinal), $"No picture set \"{visual}\" in visual-choices.ts");
        }
    }

    /// <summary>
    /// V1 issue #434: the Theme Designer's own drop-downs are drawn by the same shared Visual Choice editor as a
    /// block's settings. A set that names a picture set must have one, and a theme field's Default tile must
    /// mean empty — folding a stored value into it would tell the compiler nothing where the editor picked one.
    /// </summary>
    [GeneratedRegex("value: \"([a-z0-9-]+)\"")]
    private static partial Regex DrawnValues();

    [Fact]
    public void EveryThemeChoiceSetWithPictures_HasThem_AndKeepsDefaultMeaningEmpty()
    {
        string[] drawn = ThemeChoiceSets.All
            .Where(s => s.Visual is not null)
            .Select(s => s.Visual!)
            .ToArray();

        Assert.Equal(drawn.Length, drawn.Distinct(StringComparer.Ordinal).Count());
        Assert.Superset(
            new HashSet<string>(["button-kind", "button-corners", "button-padding", "section-space", "border-width"]),
            drawn.ToHashSet(StringComparer.Ordinal));

        foreach (string visual in drawn)
        {
            int at = Pictures.IndexOf($"id: \"{visual}\"", StringComparison.Ordinal);
            Assert.True(at >= 0, $"No picture set \"{visual}\" in visual-choices.ts");

            // The set declares no defaultValues, i.e. nothing folds into the Default tile, which for a theme
            // field means "follow the theme" rather than a value of its own.
            string block = Pictures[at..Pictures.IndexOf("\n};", at, StringComparison.Ordinal)];
            Assert.DoesNotContain("defaultValues", block, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// V1 issue #434: a picture set must never offer a value its drop-down does not allow, or an editor could pick
    /// something the compiler discards. This reads the source, where a set built from a shared step list names only
    /// the values it adds, so it checks that direction only; the client's own test reads the built sets and holds
    /// the full lists in step.
    /// </summary>
    /// <summary>
    /// V1 issue #434: the end state. Every theme drop-down an editor meets is a selector with pictures, except the
    /// three whose values are words with nothing to draw — a colour scheme id (the palettes themselves are the
    /// picture), a style id, and where the fonts are hosted.
    /// </summary>
    [Fact]
    public void EveryThemeChoice_IsDrawn_NoPlainDropdownsRemain()
    {
        string[] plain = [.. ThemeChoiceSets.All
            .Where(s => s.Visual is null && s.EditorUi is null)
            .Select(s => s.Id)
            .Order(StringComparer.Ordinal)];

        // The two colour-scheme sets are drawn too, by the Scheme Picker: their values are this theme's own
        // schemes, which no fixed picture set can draw. 0.105: the font host, the last word-only set, has tiles.
        Assert.Empty(plain);
        Assert.Equal(
            ThemeChoiceSets.All.Count - plain.Length,
            ThemeChoiceSets.All.Count(s => s.Visual is not null || s.EditorUi is not null));
    }

    [Fact]
    public void NoPictureSet_OffersAValueItsDropdownRejects()
    {
        foreach (ThemeChoiceSet set in ThemeChoiceSets.All.Where(s => s.Visual is not null))
        {
            int at = Pictures.IndexOf($"id: \"{set.Visual}\"", StringComparison.Ordinal);
            Assert.True(at >= 0, $"No picture set \"{set.Visual}\" in visual-choices.ts");

            string block = Pictures[at..Pictures.IndexOf("\n};", at, StringComparison.Ordinal)];
            string[] drawn = [.. DrawnValues()
                .Matches(block)
                .Select(m => m.Groups[1].Value)];

            Assert.All(drawn, value => Assert.Contains(value, set.Values));
        }
    }

    [Fact]
    public void ChromeComposition_UsesTheSameTabsAsEveryBlock()
    {
        // Composed tabs merge by name in the backoffice: "Appearance" next to "Design" made a fourth tab.
        Assert.Equal(
            [("appearance", "Design", "background"), ("layout", "Layout", "spacing"), ("responsive", "Responsive", "responsive")],
            StarterKitComponentSchemaInstaller.ChromeCompositionTabs.Select(t => (t.Alias, t.Name, t.Property)));
        foreach ((string alias, _, string property, int sort) in StarterKitComponentSchemaInstaller.ChromeCompositionTabs)
        {
            Assert.Equal(alias, StarterKitComponentSchemaInstaller.SettingsTabOf[property]);
            Assert.Equal(StarterKitComponentSchemaInstaller.SettingsOrder[property], sort);
        }

        Assert.Equal("Visibility", StarterKitComponentSchemaInstaller.SettingsLabels["responsive"].Name);
        Assert.Equal("Body text override", StarterKitComponentSchemaInstaller.SettingsLabels["typography"].Name);
    }

    [Fact]
    public void Settings_StyleComesFirst_SharedLayoutLast()
    {
        IReadOnlyDictionary<string, int> order = StarterKitComponentSchemaInstaller.SettingsOrder;
        // 0.105: Design holds Style, Section style (composition), Background and Design & Motion; the text overrides
        // moved to Advanced, after the anchor id and CSS class, since the theme's libraries style text.
        string[] design = ["variant", "background", SiteBuilderAliases.ComponentDesign];
        Assert.Equal(design, design.OrderBy(a => order[a]));
        Assert.All(design, a => Assert.Equal("appearance", StarterKitComponentSchemaInstaller.SettingsTabOf[a]));
        string[] overrides = [SiteBuilderAliases.HeadingStyle, SiteBuilderAliases.TextStyle, "typography"];
        Assert.All(overrides, a => Assert.Equal("advanced", StarterKitComponentSchemaInstaller.SettingsTabOf[a]));
        Assert.Equal(overrides, overrides.OrderBy(a => StarterKitComponentSchemaInstaller.AdvancedOrder[a]));

        // A block's own layout choices (sort 0–4) come before Gap, Spacing and Width.
        Assert.True(order["gap"] > 4 && order["gap"] < order["spacing"] && order["spacing"] < order["alignment"]);
        Assert.Equal("layout", StarterKitComponentSchemaInstaller.SettingsTabOf[FooterBuilderAliases.Align]);
        Assert.Equal("responsive", StarterKitComponentSchemaInstaller.SettingsTabOf[HeaderBuilderAliases.InPhoneMenu]);
        Assert.Contains(SiteBuilderAliases.ImageBlockSettingsKey, StarterKitComponentSchemaInstaller.BuilderSettingsKeys);
        Assert.Contains(HeaderBuilderAliases.RowSettingsKey, StarterKitComponentSchemaInstaller.BuilderSettingsKeys);
        Assert.Contains(FooterBuilderAliases.ItemSettingsKey, StarterKitComponentSchemaInstaller.BuilderSettingsKeys);
    }

    [Fact]
    public void HidingABlockSitsWithVisibility_AndAdvancedIsOnlyForDevelopers()
    {
        // Hiding a block is the first thing an editor reaches for; it was filed under Advanced beside the CSS
        // class. It belongs after the per-device Visibility it extends.
        Assert.Equal("responsive", StarterKitComponentSchemaInstaller.SettingsTabOf[SiteBuilderAliases.HideBlock]);
        Assert.True(
            StarterKitComponentSchemaInstaller.SettingsOrder[SiteBuilderAliases.HideBlock] >
            StarterKitComponentSchemaInstaller.SettingsOrder["responsive"],
            "Visibility comes before Hide This Block");

        // Advanced holds what its name promises: an anchor id, a CSS class and (0.105) the per-block text overrides
        // that are normally left empty.
        string[] advanced = [.. StarterKitComponentSchemaInstaller.SettingsTabOf
            .Where(p => p.Value == "advanced")
            .Select(p => p.Key)
            .OrderBy(a => a, StringComparer.Ordinal)];
        Assert.Equal(
            new[] { SiteBuilderAliases.AnchorId, SiteBuilderAliases.CssClass, SiteBuilderAliases.HeadingStyle, SiteBuilderAliases.TextStyle, "typography" }
                .OrderBy(a => a, StringComparer.Ordinal),
            advanced);

        // Every place that installs the property agrees with the map, so an upgraded site is reconciled to it.
        string[] sources =
        [
            "StarterKitComponentSchemaInstaller.Marketing.cs", "StarterKitComponentSchemaInstaller.HeaderBuilder.cs",
            "StarterKitComponentSchemaInstaller.SiteBuilder.cs", "StarterKitComponentSchemaInstaller.FooterBuilder.cs",
        ];
        int placements = 0;
        foreach (string file in sources)
        {
            string text = File.ReadAllText(Path.Combine(
                SourceRoot(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema", file));
            foreach (string piece in text.Split("SiteBuilderAliases.HideBlock")[1..])
            {
                string head = piece[..Math.Min(piece.Length, 220)];
                if (!head.Contains("\"Hide This", StringComparison.Ordinal))
                {
                    continue;
                }

                placements++;
                Assert.DoesNotContain("\"Advanced\"", head, StringComparison.Ordinal);
                Assert.Contains("\"Responsive\"", head, StringComparison.Ordinal);
            }
        }

        Assert.Equal(8, placements);
    }

    private static string SourceRoot()
    {
        string dir = Path.GetDirectoryName(typeof(Sk077SettingsTests).Assembly.Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }

    [Fact]
    public void Upgrade_DoesNotRewriteLabelsOrButtonEditors()
    {
        // The heading help ContentLabels sets is the one the Heading editor step sets (they took turns on every run).
        foreach ((Guid element, IReadOnlyDictionary<string, (string Name, string Description)> labels) in StarterKitComponentSchemaInstaller.ContentLabels)
        {
            if (!labels.TryGetValue("heading", out (string Name, string Description) heading))
            {
                continue;
            }

            bool eyebrow = StarterKitComponentSchemaInstaller.EyebrowInHeadingElements.Contains(element);
            Assert.Equal(eyebrow ? "Title, HTML tag, optional eyebrow, weight and line." : "Title text and the HTML tag (h1–h6 or paragraph).", heading.Description);
        }

        // Button Size stores what the renderer reads, in both installer steps (sm/md/lg was rewritten each run).
        Assert.Equal(["small", "medium", "large"], StarterKitDataTypeCatalog.ButtonSizeItems);
        string siteBuilder = File.ReadAllText(Path.Combine(Schema, "StarterKitComponentSchemaInstaller.SiteBuilder.cs"));
        Assert.Contains("StarterKitDataTypeCatalog.ButtonSizeItems, PropertyEditorCatalog.DropdownChipPicker", siteBuilder, StringComparison.Ordinal);
        Assert.Contains("StarterKitDataTypeCatalog.IconPositionItems, PropertyEditorCatalog.DropdownChipPicker", siteBuilder, StringComparison.Ordinal);
    }

    [Fact]
    public void HeadingStyle_LeavesTagSizeAndAlignmentToTheHeadingEditor()
    {
        string design = File.ReadAllText(Path.Combine(Schema, "StarterKitComponentSchemaInstaller.Design.cs"));
        Assert.Contains("\"UMBFY - Heading Style\", \"h1,h2,h3,h4,h5,h6,p\", \"h2\", created, skipped, cancellationToken, headingEditor: true)", design, StringComparison.Ordinal);
        Assert.DoesNotContain("\"UMBFY - Card Title Style\", \"h2,h3,h4,h5,h6,p\", \"h3\", created, skipped, cancellationToken, headingEditor", design, StringComparison.Ordinal);
        Assert.Contains("Content › Heading", StarterKitComponentSchemaInstaller.HeadingStyleHelp, StringComparison.Ordinal);
        Assert.Equal(StarterKitComponentSchemaInstaller.HeadingStyleHelp, StarterKitComponentSchemaInstaller.SettingsLabels[SiteBuilderAliases.HeadingStyle].Description);
    }

    [Fact]
    public void BackgroundEditor_KnowsTheHero()
    {
        // The overlay for a photo or video from Content is offered on the Hero only (and wherever a value uses it).
        string choices = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/background-choices.ts"));
        Assert.Contains($"HERO_CONTENT_TYPE_KEY = \"{ComponentSchemaAliases.HeroContentKey:D}\"", choices, StringComparison.Ordinal);
    }

    [GeneratedRegex("""visual: "([a-z-]+)"|, "([a-z-]+)"\)\.ConfigureAwait""")]
    private static partial Regex VisualName();

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
    /// <summary>
    /// A fresh install and an upgraded site have to show the same backoffice. The declarations a new element is
    /// built from now come from the same two maps the upgrade reconciler applies, so Alignment and Gap cannot
    /// sit under Design on one site and under Layout on another, as they did before 0.105.
    /// </summary>
    [Fact]
    public void AFreshInstall_PutsEverySettingsFieldWhereTheUpgradeWouldPutIt()
    {
        foreach (string alias in StarterKitComponentSchemaInstaller.AppearanceFields)
        {
            Assert.True(StarterKitComponentSchemaInstaller.SettingsTabOf.ContainsKey(alias), alias + " has no tab");
            Assert.True(StarterKitComponentSchemaInstaller.SettingsOrder.ContainsKey(alias), alias + " has no position");
            Assert.True(StarterKitComponentSchemaInstaller.SettingsLabels.ContainsKey(alias), alias + " has no label");

            (string name, string help) = StarterKitComponentSchemaInstaller.SettingsLabels[alias];
            Assert.False(string.IsNullOrWhiteSpace(name));
            Assert.False(string.IsNullOrWhiteSpace(help), alias + " has no help text");
        }

        // The two that moved: arranging a block is Layout's business, not Design's.
        Assert.Equal("layout", StarterKitComponentSchemaInstaller.SettingsTabOf["alignment"]);
        Assert.Equal("layout", StarterKitComponentSchemaInstaller.SettingsTabOf["gap"]);
        Assert.Equal("appearance", StarterKitComponentSchemaInstaller.SettingsTabOf["variant"]);
    }
    /// <summary>
    /// Help written after a release has to reach sites that already have the field. Before 0.105 the installer
    /// only set Description when it created a property, so every sentence added later appeared on new installs
    /// alone. The branch that brings an existing property's help up to the package's belongs to the upgrade
    /// path, so it is pinned here: a definition with help wins, a definition without help changes nothing.
    /// </summary>
    [Fact]
    public void TheInstaller_BringsHelpTextToSitesThatAlreadyHaveTheField()
    {
        string installer = File.ReadAllText(Path.Combine(
            PackageDirectory(), "Components/Schema/StarterKitComponentSchemaInstaller.cs"));
        int body = installer.IndexOf("private async Task<bool> EnsureMissingPropertiesAsync", StringComparison.Ordinal);
        Assert.True(body > 0, "EnsureMissingPropertiesAsync is where the upgrade path lives");
        string method = installer[body..(body + 6000)];

        Assert.Contains("definition.Description is { Length: > 0 } help", method, StringComparison.Ordinal);
        Assert.Contains("present.Description = help;", method, StringComparison.Ordinal);
        // Legacy fields are never touched, and neither is a field the package ships no help for.
        Assert.Contains("!definition.IsLegacy &&", method, StringComparison.Ordinal);
    }

    private static string PackageDirectory()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return Path.Combine(
            dir ?? throw new InvalidOperationException("Repository root not found."),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit");
    }
    /// <summary>
    /// 0.105: every field the installer declares carries help, or is covered by a label map. Twelve shipped
    /// with none, which an editor meets as a control with no explanation. The check reads the installer's own
    /// source, so a new field without help fails here rather than in a backoffice.
    /// </summary>
    [Fact]
    public void NoSettingsField_ShipsWithoutHelpText()
    {
        // Fields whose name is the whole explanation, or whose text comes from a label map applied afterwards.
        string[] documentedElsewhere = ["sectionStyle", "background", "spacing", "responsive"];
        List<string> bare = [];

        foreach (string file in Directory.GetFiles(
            Path.Combine(PackageDirectory(), "Components/Schema"), "StarterKitComponentSchemaInstaller.*.cs"))
        {
            foreach (string line in File.ReadAllLines(file))
            {
                string text = line.Trim();
                Match match = BareProp().Match(text);
                if (!match.Success || text.Contains("isLegacy", StringComparison.Ordinal))
                {
                    continue;
                }

                string alias = match.Groups[1].Value;
                if (!documentedElsewhere.Contains(alias, StringComparer.Ordinal))
                {
                    bare.Add($"{Path.GetFileName(file)}: {alias}");
                }
            }
        }

        Assert.True(bare.Count == 0, "Fields declared without help: " + string.Join(", ", bare));
    }

    /// <summary>A one-line Prop(...) that stops at the sort order, i.e. one declared with no help text.</summary>
    [GeneratedRegex("""^(?:props\.Add\()?(?:FullWidth)?Prop\(\s*(?:[A-Za-z.]*Aliases\.)?"?(\w+)"?\s*,\s*"[^"]*"\s*,\s*[^,]+,\s*"\w+"\s*,\s*"[^"]*"\s*,\s*[^,"]+\)[,)]*$""")]
    private static partial Regex BareProp();
}