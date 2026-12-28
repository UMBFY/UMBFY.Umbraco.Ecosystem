# Asset diagnostics

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

`AssetPipelineDiagnostics` exposes process-local counters (and `System.Diagnostics.Metrics` instruments):

- Compilations / failures, last duration, last CSS bytes
- Publishes / failures, write duration
- Cache hits/misses
- Rollbacks, recoveries
- Cross-node invalidations

Avoid high-cardinality labels (no per-revision metric dimensions). Suitable for future Design Studio screens without a new observability platform.
