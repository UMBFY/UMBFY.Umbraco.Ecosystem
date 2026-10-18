# Theme import / export

> **Retired in 0.69.0.** The theme store (`IThemeManagementService`, revisions, site activations), the asset
> publisher, manifests, rollback/recovery and the theme activation API were removed: nothing in the package used
> them to render a page. Websites are designed with **Theme** nodes (Theme Designer), compiled to hashed
> `themes/*.css` files by `UmbfyThemeAssets`; a page without one uses the built-in theme its website picks under
> **Fallback Style** (`IBuiltInThemes`, compiled inline). The `umbfyStarterKitTheme*` tables are left in place
> (not read, not dropped). This page is kept as history.

## Package schema

`umbfy.starterkit.theme/1` JSON document: metadata + configuration.

## Rules

- Max size: 512 KiB
- Reject `<script`, `javascript:`, comments, trailing commas
- Validate schema, parent references, tokens, presets
- Dry-run diagnostics available
- Import creates/updates a **draft only** — never activates or publishes
- Cannot overwrite built-in neutral theme id

## Future

Package media/asset transfer is documented as a future contract; not implemented in SK-02.
