# Custom layouts (registered component variants)

A site, or a package of its own, can add a layout to a packaged component without touching the Starter Kit's
source: register it in code, deploy a Razor partial, and editors pick it from the same style picker the built-in
layouts use. Introduced in 0.104 for [#438](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/438).

This is the supported way to add a layout. It does not replace the existing override mechanism — dropping your own
`Default.cshtml` or `Centered.cshtml` over a packaged file still works — it adds a layout of your own alongside the
packaged ones, which an override cannot do.

## Register it

```csharp
builder.Services.AddUmbfyComponentVariant(new CustomComponentVariant(
    ComponentId: "umbfy.component.hero",
    Id: "acme.split-hero",
    Name: "Split hero",
    Description: "Headline beside a full-bleed photograph.",
    AssetDependencies: ["acme-hero-css"]));
```

Call it from a composer or from `Program.cs`. For more than one, `AddUmbfyComponentVariants([...])`. To build the
list at run time, register an `ICustomComponentVariantProvider` instead; the Starter Kit reads every provider once
at start-up, before it writes the style pickers.

## The id

`vendor.name`, lower case, digits and hyphens inside each half: `acme.split-hero`, `acme-studio.hero2`.

- The vendor half keeps two developers from colliding on the same obvious name, and names the folder your partial
  lives in.
- `umbfy` is reserved for the package.
- The id is stored on the block, so treat it as permanent: renaming it loses the choice editors made.

A registration that breaks these rules, names a component that is not installed, or reuses a layout id the
component already has, is left out and the reason is written to the log. The site still starts, and every other
layout is unaffected.

## The partial

```text
~/Views/Partials/Umbfy/Components/{ComponentFolder}/{vendor}/{LayoutName}.cshtml
```

For `acme.split-hero` on the Hero: `~/Views/Partials/Umbfy/Components/Hero/acme/SplitHero.cshtml`. The layout half
of the id becomes the file name in Pascal case; the vendor half is the folder, verbatim and lower case.

The folder is yours. The package deploys nothing into it and overwrites nothing in it on upgrade.

The partial receives the same model the packaged layouts receive for that component, so start from the packaged
`Default.cshtml` for the component you are extending. The shared intro and outro are part of that model
(`ShowIntro`, `Outro`); render them as the packaged partial does and your layout inherits the section header and
closing block for free.

## What happens when it is missing

If the file is not there — not deployed yet, or the package that added the layout has been removed — the block
falls back to the component's `Default.cshtml`, and then to the packaged markup. **The stored layout id is kept**,
so deploying the file later brings the layout back with no content change. A partial that throws is logged and
falls back the same way: a broken layout never takes the page down.

If the registration itself disappears, the id stays on the block and the component renders its default layout.

## Stylesheets

A layout that needs CSS of its own names one file on the registration:

```csharp
builder.Services.AddUmbfyComponentVariant(new CustomComponentVariant(
    ComponentId: "umbfy.component.card-grid",
    Id: "acme.wide-cards",
    Name: "Wide cards",
    Description: "Three wide cards on a tinted panel.",
    Stylesheet: "/App_Plugins/Acme/acme-layouts.css"));
```

What the package does with it:

- **Scoped to the page that uses it.** The renderer notes each registered layout as it renders, and the head links
  the stylesheets of the layouts that page actually rendered — a view's body runs before its layout, so the set is
  complete by the time the head is written. A page with no `acme.` block links nothing of Acme's.
- **Once per file.** Several layouts may name the same file; it is linked once, however many blocks use them.
- **In a fixed order**, by layout id, so two requests for the same page produce the same head.
- **Last of the stylesheets** — after the theme's and after the packaged component chrome (`umbfy-site.css`) — so
  a layout can override either without fighting specificity. Build on the theme's custom properties
  (`--umbfy-color-accent`, `--umbfy-space-6`, …) and the layout inherits the site's real palette and spacing.
- **Checked once, at start-up.** The path must be a plain app-rooted path under `/App_Plugins/` ending in `.css`;
  an off-site URL, a network-path reference (`//host/…`), a traversal, a backslash or any other file type is
  refused, the layout is left out with the reason in the log, and the page links nothing. A query string is kept
  as written, so versioning the file (`?v=3`) is yours to do — the package adds no cache-busting of its own.

`AssetDependencies` is a different thing: logical keys describing which packaged stylesheets a layout depends on,
merged into the component's own and deduplicated (component's order first, yours after). They are metadata — the
backoffice reads them in the component playground — and are **not** turned into `<link>` elements. Use
`Stylesheet` for a file to load.

A worked example of both ships in the validation host: `SampleCustomLayoutComposer` registers `sample.split-hero`
and `sample.wide-cards`, both naming `/App_Plugins/Sample/sample-layouts.css`, with their partials under
`Views/Partials/Umbfy/Components/{Hero,CardGrid}/sample/`.

## What an editor sees

The style picker shows the layout half of the id as its name, with "Added by {vendor}" underneath — a registered
layout is listed beside the packaged ones and chosen the same way.

## What is not supported

- No Razor is uploaded, compiled or executed from the backoffice. A layout is a file a developer deploys, nothing
  an editor can add, and nothing a content value can point at: the id is matched against registrations, and both
  halves are sanitised before they reach a path.
- No layout can replace or remove a packaged one; it can only be added.
