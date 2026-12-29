# UMBFY Starter Kit 1.0.0-rc.3

V1 release candidate of the UMBFY Starter Kit for Umbraco CMS 17.x and 18.x: a complete website from the
backoffice — schema, theme, blocks, header, footer, SEO — with no templates, controllers or CSS to write.

## What's new since 1.0.0-rc.2

- **The UMBFY login screen and logos now show when the site runs with `dotnet run`.** With rc.2 they appeared only on
  a published site, because Hub 1.1.0 served its images from a path that `dotnet run` cannot resolve. rc.3 requires
  `UMBFY.Umbraco.Hub` 1.1.1, which fixes it, so a new install gets the fix without anything else to do.

Nothing else changes: no schema, content or Starter Kit code change. On its first start rc.3 runs the schema check
once, as every new version does, and finds nothing to add.

**Upgrading from rc.2?** Install rc.3, or update only `UMBFY.Umbraco.Hub` to 1.1.1; either fixes the login images.
The rc.2 workaround (`UMBFY__Hub__Branding__Enabled=false` for `dotnet run`) is no longer needed.

What rc.2 and rc.1 brought (backoffice branding, theme dropdown storage, the Keep/Replace dialog, colour reset) is in
[RELEASE-NOTES-v1.0.0-rc.2.md](RELEASE-NOTES-v1.0.0-rc.2.md) and [CHANGELOG.md](../CHANGELOG.md).

## Requirements

- Umbraco CMS `[17.0.0,19.0.0)`.
- `UMBFY.Umbraco.Shared` `[1.2.0,2.0.0)` and `UMBFY.Umbraco.Hub` `[1.1.1,2.0.0)`, installed with the package.

## Upgrade

Install `1.0.0-rc.3` over rc.2, rc.1 or any 0.x version and start the site. The schema upgrade is additive (fixed keys,
nothing deleted) and runs once at startup; the **Starter Kit Installation** dashboard in Settings shows its status and
can run it again.

## Publish

Owner's action. Publish order: `Hub/v1.1.1` → `StarterKit/v1.0.0-rc.3`, each tagged on `main`
([RELEASING.md](../../../../docs/publishing/RELEASING.md)). The release workflow refuses the Starter Kit until Hub
1.1.1 is on nuget.org.
