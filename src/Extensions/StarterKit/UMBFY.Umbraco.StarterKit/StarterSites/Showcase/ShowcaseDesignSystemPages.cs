using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.StarterSites.Showcase;

/// <summary>
/// The global design-system pages: colours, typography, buttons, sections and spacing, backgrounds and motion,
/// and the shared intro/outro. They are built from the catalogues the theme itself is built from
/// (<see cref="DesignTokenIds"/>, <see cref="TypographyRoles"/>, <see cref="ButtonStyleCatalog"/>,
/// <see cref="SpacingPreset"/>), and they carry no CSS of their own: every swatch is a real section whose
/// background is a semantic token, every button is a real button, so editing the theme on its native tabs changes
/// these pages at the next render with nothing to regenerate.
/// </summary>
internal static class ShowcaseDesignSystemPages
{
    internal const string IndexRef = "showcase-design";

    /// <summary>Surface tokens, in the order the Colours tab lists them.</summary>
    private static readonly (string Token, string Name, string What)[] Surfaces =
    [
        (DesignTokenIds.ColorSurfacePage, "Page", "the colour behind ordinary content"),
        (DesignTokenIds.ColorSurfaceSecondary, "Secondary", "a quiet band that separates one section from the next"),
        (DesignTokenIds.ColorSurfaceMuted, "Muted", "the softest background, for asides and notes"),
        (DesignTokenIds.ColorSurfaceElevated, "Elevated", "cards and panels that sit above the page"),
        (DesignTokenIds.ColorSurfaceInverse, "Inverse", "the dark band, with light text chosen for contrast"),
        (DesignTokenIds.ColorPrimary, "Brand", "the brand colour as a full-width background, with the text colour it resolves"),
    ];

    /// <summary>The media ref the parallax band uses; declared so the plan ships the image with it.</summary>
    internal const string ParallaxMediaRef = "hero";

    internal static BlueprintPage Build(ISet<string> mediaRefs)
    {
        mediaRefs.Add(ParallaxMediaRef);

        List<BlueprintPage> pages =
        [
            Colours(),
            Typography(),
            Buttons(),
            SectionsAndSpacing(),
            BackgroundsAndMotion(),
            IntroAndOutro(),
        ];

        return Page(
            IndexRef,
            "Design system",
            "Every colour, type style, button, section and effect this website's theme defines, shown on the "
            + "website itself. Change the theme on its own tabs and these pages change with it.",
            [Intro("The theme, rendered by the website that uses it."), SiteMap],
            pages);
    }

    // ---------------------------------------------------------------- colours

    private static BlueprintPage Colours()
    {
        JsonArray blocks = [Intro("Each band below is a real section with that surface token as its background, so the text and buttons inside it show the pairing the theme actually resolves.")];
        foreach ((string token, string name, string what) in Surfaces)
        {
            blocks.Add(Section(
                name,
                $"{name} — {what}. Token: {token}",
                token,
                "comfortable"));
        }

        blocks.Add(NestedContrast());

        return Page(
            Ref("colours"),
            "Colours and schemes",
            "The theme's surface, text and border tokens, each shown as the band it paints.",
            blocks,
            []);
    }

    // ---------------------------------------------------------------- type

    private static BlueprintPage Typography()
    {
        JsonArray blocks =
        [
            Intro("Headings are HTML tags, so a heading's level is its place in the document outline, not a size. The sizes come from the theme's type scale."),
            new JsonObject
            {
                ["type"] = "text",
                ["body"] = Specimen(),
                ["settings"] = new JsonObject { ["variant"] = "default" },
            },
        ];

        foreach (IGrouping<string, TypographyRoles.TypographyRole> group in TypographyRoles.All
                     .GroupBy(r => r.Group, StringComparer.OrdinalIgnoreCase))
        {
            blocks.Add(Text(
                group.Key,
                "Roles on this group: " + string.Join(", ", group.Select(r => $"{r.Name} ({r.Id})")) + "."));
        }

        return Page(
            Ref("typography"),
            "Typography",
            "Headings, body copy, lists, links and quotations as this theme sets them.",
            blocks,
            []);
    }

    private static string Specimen() =>
        // The page's own title is its H1. A second one here would give the page two, which is a defect on a
        // page meant to demonstrate good markup, so level one is shown by the title above and named in the copy.
        "<p><strong>Heading level one</strong> is the page title above.</p>"
        + "<p>Body copy sits at the size and line height the theme's type scale defines. A <a href=\"#\">link</a> "
        + "takes the link colour, <strong>bold</strong> and <em>italic</em> take the weights the font provides.</p>"
        + "<h2>Heading level two</h2>"
        + "<p>Paragraphs after a heading inherit the spacing scale, so rhythm stays even without anyone setting "
        + "margins by hand.</p>"
        + "<h3>Heading level three</h3>"
        + "<ul><li>An unordered list item</li><li>A second item, long enough to wrap on a narrow screen and show "
        + "how the indent holds</li></ul>"
        + "<ol><li>An ordered list item</li><li>A second step</li></ol>"
        + "<h4>Heading level four</h4>"
        + "<blockquote><p>A quotation takes the theme's quote treatment.</p></blockquote>"
        + "<h5>Heading level five</h5><h6>Heading level six</h6>"
        + "<p><small>Small print, captions and legal notes.</small></p>";

    // ---------------------------------------------------------------- buttons

    private static BlueprintPage Buttons()
    {
        JsonArray blocks = [Intro("Every built-in button style, as the theme resolves it. Hover, focus and active states are part of the style: move the pointer over one, then reach it with the keyboard to see the focus ring.")];
        foreach (DesignButtonStyle style in ButtonStyleCatalog.BuiltIn)
        {
            blocks.Add(new JsonObject
            {
                ["type"] = "text",
                ["heading"] = style.Name,
                ["body"] = $"<p>Style id <strong>{style.Id}</strong> — base {style.Base}"
                    + (style.Scheme is null ? string.Empty : $", scheme {style.Scheme}") + ".</p>",
                ["buttons"] = new JsonArray
                {
                    new JsonObject { ["label"] = style.Name, ["style"] = style.Id, ["page"] = ShowcaseBlueprintBuilder.IndexRef },
                    new JsonObject { ["label"] = "Beside it", ["style"] = style.Id, ["page"] = ShowcaseBlueprintBuilder.IndexRef },
                },
                ["settings"] = new JsonObject { ["variant"] = "default" },
            });
        }

        return Page(
            Ref("buttons"),
            "Buttons",
            "The Base Button and every named button style, with their states.",
            blocks,
            []);
    }

    // ---------------------------------------------------------------- sections

    private static BlueprintPage SectionsAndSpacing()
    {
        JsonArray blocks =
        [
            Intro($"A section's padding comes from one spacing scale. The permanent base style is \"{SectionStyleCatalog.DefaultName}\" (id {SectionStyleCatalog.DefaultId}); named styles added on the theme's Sections tab appear in every section's own picker."),
        ];

        foreach (SpacingPreset preset in Enum.GetValues<SpacingPreset>())
        {
            string id = preset.ToString().ToLowerInvariant();
            blocks.Add(Section(
                $"Spacing: {preset}",
                $"Preset <strong>{id}</strong> — scale step {SpacingPresetMap.ToScaleStep(preset)}.",
                preset == SpacingPreset.None ? DesignTokenIds.ColorSurfacePage : DesignTokenIds.ColorSurfaceSecondary,
                id));
        }

        return Page(
            Ref("sections"),
            "Sections and spacing",
            "Section styles, containers and the one spacing scale behind them.",
            blocks,
            []);
    }

    // ---------------------------------------------------------------- motion

    private static BlueprintPage BackgroundsAndMotion()
    {
        JsonArray blocks =
        [
            Intro("Backgrounds, effects and motion are one setting group on every component. Motion respects the reader: with \"reduce motion\" set in the operating system, none of the animation below runs."),
        ];

        foreach ((string animation, string hover, string what) in new[]
                 {
                     ("fade", "lift", "a quiet fade in, and a lift under the pointer"),
                     ("stagger", "zoom", "children arriving one after another"),
                     ("slide-up", "glow", "a rise from below"),
                 })
        {
            JsonObject section = Section($"Motion: {animation}", what + ".", DesignTokenIds.ColorSurfaceSecondary, "comfortable");
            section["settings"]!["componentDesign"] = new JsonObject { ["animation"] = animation, ["hover"] = hover };
            blocks.Add(section);
        }

        foreach (string strength in new[] { "subtle", "medium", "strong" })
        {
            JsonObject section = Section(
                $"Parallax: {strength}",
                $"A background image that moves more slowly than the page — strength <strong>{strength}</strong>.",
                ParallaxMediaRef,
                "spacious");
            section["settings"]!["componentDesign"] = new JsonObject { ["parallax"] = strength };
            blocks.Add(section);
        }

        return Page(
            Ref("motion"),
            "Backgrounds and motion",
            "Gradients, image backgrounds, hover effects, animation and parallax.",
            blocks,
            []);
    }

    // ---------------------------------------------------------------- intro

    private static BlueprintPage IntroAndOutro()
    {
        JsonObject block = new()
        {
            ["type"] = "iconList",
            ["heading"] = "A shared intro",
            ["description"] = "The intro is each block's own heading and description, shown above its content; the outro owns its own four fields and sits below.",
            [ComponentSchemaAliases.ShowIntroAlias] = true,
            [ComponentSchemaAliases.ShowOutroAlias] = true,
            [ComponentSchemaAliases.OutroHeadingAlias] = "And a shared outro",
            [ComponentSchemaAliases.OutroDescriptionAlias] = "The same three fields every component has, in the same order, under the content instead of over it.",
            [ComponentSchemaAliases.OutroButtonsAlias] = new JsonArray
            {
                new JsonObject { ["label"] = "Back to the showcase", ["style"] = "primary", ["page"] = ShowcaseBlueprintBuilder.IndexRef },
            },
            ["items"] = new JsonArray
            {
                new JsonObject { ["title"] = "One vocabulary", ["description"] = "Heading, description, buttons — on every component that can carry them." },
                new JsonObject { ["title"] = "Independent switches", ["description"] = "Show the intro, the outro, both or neither." },
                new JsonObject { ["title"] = "No second owner", ["description"] = "The intro reuses the block's own heading, so Content never shows the same field twice." },
            },
            ["settings"] = new JsonObject { ["variant"] = "checklist" },
        };

        return Page(
            Ref("intro-outro"),
            "Intro and outro",
            "The shared intro and outro every component can carry.",
            [Intro("One set of fields, in one place, on every component."), block],
            []);
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>The site map component, rendering this page's own children as a linked index.</summary>
    private static JsonObject SiteMap => new()
    {
        ["type"] = "siteMap",
        // Named: without a start page the block lists the website, which leaves out the showcase.
        ["startPage"] = BlueprintTokens.Page + IndexRef,
        ["settings"] = new JsonObject { ["variant"] = "tree" },
    };

    private static string Ref(string name) => IndexRef + "-" + name;

    private static BlueprintPage Page(string pageRef, string name, string summary, JsonArray blocks, IReadOnlyList<BlueprintPage> children) =>
        new(pageRef,
            name,
            BlueprintPage.PageType,
            new JsonObject
            {
                [SiteBuilder.SiteBuilderAliases.MetaTitle] = name,
                [SiteBuilder.SiteBuilderAliases.MetaDescription] = summary.Length > 160 ? summary[..157] + "..." : summary,
                [SiteBuilder.SiteBuilderAliases.NoIndex] = true,
            },
            blocks,
            children);

    /// <summary>Lead copy with no heading of its own: the page's own title is already its H1.</summary>
    private static JsonObject Intro(string description) =>
        new()
        {
            ["type"] = "text",
            ["body"] = "<p>" + description + "</p>",
            ["settings"] = new JsonObject { ["variant"] = "default" },
        };

    private static JsonObject Text(string heading, string description) =>
        new()
        {
            ["type"] = "text",
            ["heading"] = heading,
            // The text component's copy lives in its rich-text body, not in a "description" property.
            ["body"] = "<p>" + description + "</p>",
            ["settings"] = new JsonObject { ["variant"] = "default" },
        };

    /// <summary>
    /// A light band inside a dark one. The dark band flips the text tokens so everything in it reads on dark;
    /// a block that paints a light surface of its own has to take those tokens back, or its text comes out
    /// near-white on near-white. This is the pairing that regression shows up in, so the showcase renders it.
    /// </summary>
    private static JsonObject NestedContrast() =>
        new()
        {
            ["type"] = "section",
            ["settings"] = new JsonObject
            {
                ["spacing"] = new JsonObject { ["preset"] = "comfortable" },
                ["background"] = Background(DesignTokenIds.ColorSurfaceInverse),
            },
            ["areas"] = new JsonObject
            {
                ["content"] = new JsonArray
                {
                    Text(
                        "Light inside dark",
                        "This text sits straight on the dark band, so it takes the band's contrasting colours."),
                    NestedLightBlock(),
                },
            },
        };

    /// <summary>A block with its own light Background: a light surface nested inside the dark band.</summary>
    private static JsonObject NestedLightBlock() =>
        new()
        {
            ["type"] = "text",
            ["heading"] = "A nested light band keeps the theme's own colours",
            ["body"] = "<p>This block paints its own light surface, so its text stays the theme's reading colour "
                + "rather than the dark band's — and so does everything inside it. A named section style from "
                + "the Sections tab behaves the same way (ADR-0022).</p>",
            ["settings"] = new JsonObject
            {
                ["variant"] = "default",
                ["background"] = Background(DesignTokenIds.ColorSurfacePage),
            },
        };

    /// <summary>A real Section Container, so the band is the theme's own, not a copy of it.</summary>
    /// <summary>A semantic token, or the demonstration image when the band is there to show parallax.</summary>
    private static JsonObject Background(string surfaceToken) =>
        surfaceToken == ParallaxMediaRef
            ? new JsonObject
            {
                ["kind"] = "media",
                ["mediaKey"] = BlueprintTokens.Media + ParallaxMediaRef,
                ["fit"] = "cover",
                ["overlayTokenId"] = DesignTokenIds.ColorSurfaceInverse,
                ["overlayOpacity"] = 0.55,
            }
            : new JsonObject { ["kind"] = "semantic", ["colorTokenId"] = surfaceToken };

    private static JsonObject Section(string heading, string description, string surfaceToken, string spacing) =>
        new()
        {
            ["type"] = "section",
            ["settings"] = new JsonObject
            {
                ["spacing"] = new JsonObject { ["preset"] = spacing },
                ["background"] = Background(surfaceToken),
            },
            ["areas"] = new JsonObject
            {
                ["content"] = new JsonArray
                {
                    Text(heading, description),
                },
            },
        };
}
