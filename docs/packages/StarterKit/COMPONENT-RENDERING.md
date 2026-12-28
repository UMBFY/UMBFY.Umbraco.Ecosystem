# Component Rendering

## Typed context

`ComponentRenderContext` carries component, variant, view path, content/settings models, effective theme, resolved appearance, stylesheet reference, asset keys, and diagnostics.

`IComponentRenderer.BuildTextSectionAsync` implements the Text Section vertical slice.

## Views

Packaged Razor partials:

- `Views/Partials/Umbfy/Components/TextSection/Default.cshtml`
- `Views/Partials/Umbfy/Components/TextSection/Centered.cshtml`

`ITextSectionMarkupRenderer` provides deterministic HTML for unit/CMS smoke without a full Razor host.

## Safety

- Public error messages omit stack traces and filesystem paths
- Unknown component → recoverable failure (`component-not-found`)
- Heading/body sanitized via `HtmlSafety`
- Links that cannot resolve are omitted (no empty anchors)

## Host overrides

Hosts may override partials via normal ASP.NET Core view location conventions after NuGet install.

## Custom layouts

A site or a package of its own can register a layout of its own for a packaged component and deploy a Razor
partial for it: see [CUSTOM-LAYOUTS.md](CUSTOM-LAYOUTS.md).
