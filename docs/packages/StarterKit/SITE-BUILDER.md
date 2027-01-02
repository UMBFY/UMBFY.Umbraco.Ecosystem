# Site Builder (0.10.0+)

The Site Builder turns the Starter Kit from a set of contracts into a **working website**:
editors build pages from blocks in the backoffice and the package renders them — header, menu,
blocks, footer, SEO and theme — with no templates, controllers or CSS to write.

It is theme-agnostic (every colour, font and space is a design token) and multi-site aware
(each "Home (Website)" node is its own site with its own Website Settings: theme, menu, footer, domains).

- Editors: see [EDITOR-GUIDE.md](./EDITOR-GUIDE.md).
- One-click complete websites, contact forms, sitemap/robots/404 (0.11.0): see [STARTER-SITES.md](./STARTER-SITES.md).
- Cookie consent, analytics and output caching (0.12.0): see [STARTER-SITES.md § 6–7](./STARTER-SITES.md#6-cookie-consent-and-analytics-0120).
- Website Settings, primary domains and staging hosts (0.13.0): see [WEBSITE-SETTINGS.md](./WEBSITE-SETTINGS.md).
- This page: architecture, extension points and operations for developers.

---

## 1. What gets installed

Provisioned automatically on first start (see [§7](#7-schema-provisioning)); everything is keyed,
idempotent and non-destructive.

| Kind | Items |
| --- | --- |
| Document types | **Home (Website)** `umbfyHome` (allowed at root) · **Page** `umbfyPage` · **Article** `umbfyArticle` (0.11.0) |
| Settings (0.13.0) | **Website Settings** `umbfyWebsiteSettings` (root) · **Site Settings** `umbfySiteConfig` (Global Defaults `umbfyGlobalSettings` removed in 0.33.0) |
| Compositions | **SEO** `umbfySeoComposition` · **Navigation** `umbfyNavigationComposition` · **Site Configuration** `umbfySiteConfiguration` |
| Layout blocks | **Section** (1 area) · **Two Columns** (ratio 50-50 / 33-67 / 67-33 / 25-75 / 75-25) · **Three Columns** · **Spacer** |
| Content blocks | Hero, Text, Text + Image, Image, FAQ, Tabs, Features, Icon List, Cards, Page Listing, Testimonials, Statistics, Logos, Call to Action, Pricing, Contact Form (0.11.0), Gallery, Video |
| Pickers | Per-component **Style** pickers (visual cards), **Icon Picker** (43 icons), **Visibility** editor, Background editor with the media library |

Page structure: `Home (Website)` → `Page` → `Page` … Home points at its **Site Settings** (name,
logo, contact details, domains, theme, header style, main menu, header buttons, footer columns, social
links, copyright, analytics); each website's Site Settings are complete on their own. Every Page has SEO and menu fields.

The package Block Grid ("UMBFY Starter Kit Block Grid") is configured for editors:

- blocks grouped in the "Add" dialog (Layout, Heroes, Content, Features & Lists, Social Proof, Conversion, Media);
- readable labels in the page tree (`Hero: {heading}`, `Pricing: {heading}` …);
- every block is fixed full width, so the backoffice always matches the website — layout comes from
  Section / Columns blocks, never from manual resizing;
- column areas only accept content blocks (no columns inside columns, no heroes in columns).

## 2. Request pipeline

```
Umbraco routing ─► UmbfyHomeController / UmbfyPageController (route hijack, no template records)
                     │  (a template assigned by the site wins)
                     ▼
              ~/Views/Umbfy/Page.cshtml  ──Layout──► ~/Views/Umbfy/Layout.cshtml
                     │                                   │ Html.UmbfyHeadAsync()    SEO + theme CSS + component CSS
                     │                                   │ Html.UmbfyHeaderAsync()  brand, menu, mobile drawer
                     │                                   │ Html.UmbfyBreadcrumbsAsync()
                     │                                   │ Html.UmbfyFooterAsync()
                     ▼
         Html.UmbfyBlocksAsync(Model)  ─►  IUmbfyBlockRenderer
                                              │ for each block (recursively through areas)
                                              ▼
                                   IUmbfyBlockMapperRegistry.Find(alias)
                                              │
                                   IUmbfyBlockMapper.Map(context) ─► UmbfyBlockView(model)
                                              │
                    ~/Views/Partials/Umbfy/Components/{Folder}/{Variant}.cshtml  (site override)
                    ~/Views/Partials/Umbfy/Components/{Folder}/Default.cshtml    (packaged)
                    built-in C# markup                                           (fallback)
```

Key types (namespace `UMBFY.Umbraco.StarterKit.SiteBuilder`):

| Type | Responsibility |
| --- | --- |
| `UmbfySiteContextFactory` | Resolves the site root, theme, header/footer models, breadcrumbs and SEO once per request. |
| `PublishedValues` | Defensive property readers (text, rich text, links, Block Lists, JSON style values). Never throws. |
| `UmbfyMediaResolver` | Media picker values → URLs, alt text and dimensions. |
| `BlockAppearanceMapper` | Settings element → utility classes + token-only inline styles (background, text colour, spacing, width, alignment, visibility, anchor, hide). |
| `TextSectionBlockMapper`, `HeroBlockMapper`, `MarketingBlockMapper`, `LayoutBlockMapper`, `UtilityBlockMapper` | Built-in mappers. |
| `UmbfyBlockRenderer` | Orchestrates rendering, view resolution, area recursion and error isolation. |

### Resilience rules

- A block that throws is logged and skipped; the page still renders. In **preview** the editor sees a
  yellow note explaining what happened (never on the live site).
- Hidden or empty blocks render nothing live and show an explanatory note in preview.
- A broken site override view falls back to the packaged markup.
- Rich text is sanitised (no script/style/iframe/object/embed/form, inline handlers or
  `javascript:`/`data:` URLs). Background images, aspect ratios, colours and anchors are validated;
  CSS values are only ever token references or validated literals.

## 3. Using the components in any site

The helpers work in any template — you do not have to use the packaged document types:

```razor
@inherits Umbraco.Cms.Web.Common.Views.UmbracoViewPage
@using UMBFY.Umbraco.StarterKit.SiteBuilder
<head>@await Html.UmbfyHeadAsync()</head>
<body data-umbfy-theme="@((await Html.UmbfySiteAsync()).Render.ThemeScope)">
  @await Html.UmbfyHeaderAsync()
  @await Html.UmbfyBlocksAsync(Model, "myBlockGrid")   @* Block Grid or Block List *@
  @await Html.UmbfyFooterAsync()
  @Html.UmbfyScripts()
</body>
```

Sites rendering with Umbraco's own `GetBlockGridHtmlAsync()` also work: the package ships
`Views/Partials/blockgrid/Components/{alias}.cshtml` for every UMBFY block.

## 4. Re-skinning without forking

1. **Theme first.** Colours, fonts, spacing, radius and shadows come from the active theme
   (Theme Engine). A new brand is usually just a theme.
2. **CSS.** `umbfy-site.css` only uses `var(--umbfy-*)` tokens; load your own stylesheet after it.
3. **Markup.** Copy a packaged view to the same path in your site and edit it, e.g.
   `Views/Partials/Umbfy/Components/Hero/SplitLeft.cshtml` (one variant) or
   `Views/Partials/Umbfy/Components/FeatureGrid/Default.cshtml` (all variants). The model type is
   declared at the top of each packaged view.
4. **Shared heading / buttons.** These have no Razor partial to override: the block heading and buttons
   (the `umbfyBlockHeading` / `umbfyBlockActions` compositions) are rendered in code by `HeadingMarkup` and
   `IFoundationMarkupRenderer`, so eyebrow, weight and line stay consistent on Hero, Text Section and the
   marketing sections. To change them everywhere, use the theme's **Headings** and **Buttons** tabs, or CSS
   on `.umbfy-heading`, `.umbfy-eyebrow` and `.umbfy-btn`. The old `Views/Partials/Umbfy/Shared/_Heading.cshtml`
   and `_Buttons.cshtml` were never looked up and were removed; a site file at those paths is ignored. The same
   holds for `Views/Partials/Umbfy/Components/Header/*` and `Footer/*`: the header and footer render in code,
   so use the Header and Footer Builders or the theme.
5. **Layout.** Copy `Views/Umbfy/Layout.cshtml` / `Page.cshtml`, or assign your own template to the
   document type (the controller then uses it).
6. **A layout of your own.** To add a choice beside the packaged layouts instead of replacing one, register a
   custom layout: see [CUSTOM-LAYOUTS.md](CUSTOM-LAYOUTS.md). Unlike an override, it keeps receiving the
   packaged layouts' fixes.

View existence is cached per process: restart the site after adding an override. The step-by-step version of this
section for site developers is on docs.umbfy.com (Starter Kit, Customise CSS and Views).

> **Settings are drawn, not listed.** Every component setting whose values differ visually uses the Visual
> Choice editor (`Umbfy.StarterKit.PropertyEditorUi.VisualChoice`): the editor draws each option and names the
> one the renderer falls back to on a *Default* tile. The drawings live in
> `Client/src/shared/visual-choices.ts`, one set per data type, matched by the data type's `visual` setting; a
> set keeps the data type's own values, so an existing site's stored value still resolves. As of schema
> `v58` no component setting is a bare drop-down: the last four — Spacer Size, Newsletter Name Fields, Mega
> Menu Columns and Mega Menu Width — were converted, and existing sites pick the editor up on upgrade because
> the installer reconciles the editor UI alias and its configuration.

## 5. Adding a custom component

```csharp
public sealed class QuoteBlockMapper(BlockMappingServices services) : IUmbfyBlockMapper
{
    public IReadOnlyCollection<string> ContentTypeAliases { get; } = ["myQuote"];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        BlockAppearance look = services.Appearance.Map(null, context.Settings);
        if (look.Hidden) return null;

        var model = new MyQuoteModel(
            PublishedValues.Text(context.Content, "quote") ?? "",
            BlockMappingServices.CssClasses("quote", look),
            look.InlineStyle,
            look.AnchorId);

        // Renders ~/Views/Partials/Umbfy/Components/Quote/{Variant|Default}.cshtml, else the fallback.
        return new UmbfyBlockView(null, "Quote", look.VariantId, model, () => $"<blockquote>{model.Text}</blockquote>");
    }
}

// Composer
builder.Services.AddScoped<IUmbfyBlockMapper, QuoteBlockMapper>();
```

Mappers registered later win for the same alias, so built-in components can be replaced too.
Add the element type to the package Block Grid (blocks a site adds are preserved when the package reconciles it).

## 6. Themes and multi-site

- Each site picks a theme in its Website Settings (Website → Theme). "Inherit" uses the active site theme.
- Theme CSS is served from the published, immutable asset when available; otherwise it is compiled
  from validated tokens and inlined (cached 60 s) — a new install looks right with zero setup.
- Tokens are scoped by `data-umbfy-theme`, so several sites/themes can share one installation.
- Dark or brand backgrounds automatically switch block text to the theme's inverse colour unless the
  editor picked a text colour.

## 7. Schema provisioning

`StarterKitSchemaStartupHandler` (on `UmbracoApplicationStartedNotification`):

- runs only on the **scheduling publisher / single** server (never on load-balanced subscribers);
- runs only when the stored stamp (`UMBFY.StarterKit.SchemaStamp` in `umbracoKeyValue`) differs from
  the package's schema version, so restarts do no schema work;
- resumes itself when the database reports that it is busy: a first install makes several hundred saves, and
  SQLite in particular can answer `database is locked` part way through. Provisioning is additive and
  idempotent, so the run is picked up again where it stopped (three further attempts, 2 s / 5 s / 10 s apart)
  instead of leaving a half-provisioned site. A busy database is marked `transient-database-lock` in the
  run's diagnostics; anything else fails the run as before;
- never blocks startup (failures are logged and retried on the next start).

This replaces the previous background polling service, which could race the first-boot cache rebuild
on SQLite and ran on every server.

Reconciliation of package-owned items: dropdown items, the Block Grid configuration, block names /
descriptions / icons and settings labels are updated in place when the schema version changes.
Properties are only ever **added**; nothing is deleted. Legacy free-text fields (`buttonsJson`,
`mediaUrl` …) are no longer created on new installs; upgraded sites keep them and the renderers still
read them as a fallback.

Configuration (`appsettings.json`):

```json
{
  "UMBFY": {
    "StarterKit": {
      "AutoInstallComponentSchema": true,
      "InstallDemoDocumentTypes": false
    }
  }
}
```

## 8. Umbraco 17 / 18 compatibility

The package compiles against Umbraco **17.0** and runs on **17.x and 18.x**. Umbraco 18 moved
`Id`, `Name`, `CreateDate` … from `IPublishedContent` to `IPublishedElement`; code compiled against 17
that touches them fails at runtime on 18. Rules:

- use `PublishedContentCompat.DisplayName(content)` / `SameAs(a, b)` instead of `.Name` / `.Id`;
- only use friendly extensions with identical 17/18 signatures (`Url()`, `Children()`, `AncestorsOrSelf()`, `IsVisible()`).

`SiteBuilderTests.Package_OnlyReferencesUmbracoMembersThatExistAtRuntime` enforces this: it reads
every Umbraco member reference in the compiled package and verifies it exists in the Umbraco version
the tests run on. Run the suite on both channels:

```powershell
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests -c Release                         # Umbraco 18
dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests -c Release -p:UmbracoChannel=17   # Umbraco 17
```

## 9. Generated client files

| File | Source | Regenerate |
| --- | --- | --- |
| `Client/public/umbfy-icons.css`, `Client/src/shared/icons.generated.ts` | `Client/icons/icons.json` | `npm run icons --workspace @umbfy/umbraco-starter-kit` |
| `Client/src/shared/variants.generated.ts` | C# component registry | `UMBFY_UPDATE_GENERATED=1 dotnet test … --filter VariantCatalog` |

A unit test fails when `variants.generated.ts` is out of date.
