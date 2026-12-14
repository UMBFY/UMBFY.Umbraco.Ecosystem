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

`AssetDependencies` are logical stylesheet keys, merged into the component's own and deduplicated at render time,
in the component's order first and yours after. They go through the same asset pipeline as packaged styles: no
cross-site leakage, same caching and invalidation.

## What an editor sees

The style picker shows the `Name` and `Description` from the registration, listed beside the packaged layouts and
chosen the same way. The installer writes them onto the component's variant data type when it provisions the
schema, so the picker reads them with the rest of its configuration and needs no extra request. A layout that
somehow reaches the picker without a registration (an id left in content after the registration was removed, say)
falls back to the layout half of the id as its name with "Added by {vendor}" underneath.

## What is not supported

- No Razor is uploaded, compiled or executed from the backoffice. A layout is a file a developer deploys, nothing
  an editor can add, and nothing a content value can point at: the id is matched against registrations, and both
  halves are sanitised before they reach a path.
- No layout can replace or remove a packaged one; it can only be added.
