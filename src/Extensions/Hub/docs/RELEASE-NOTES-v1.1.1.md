# UMBFY.Umbraco.Hub 1.1.1

A patch release with one fix. Contracts, settings and stored data are the same as 1.1.0, and it still needs
`UMBFY.Umbraco.Shared` 1.2.0.

## Fixed

**The UMBFY login images and logo now show under `dotnet run`.** With backoffice branding on (the default with the
Starter Kit), every UMBFY backoffice image was broken when the site ran from its project. A published site was not
affected.

The cause: Umbraco looks each image up as `/umbraco/` + the configured path, and the Hub's paths began with `../`. During
`dotnet run`, files that packages ship can't be found through a `../` path. The three images now ship in
`wwwroot/umbraco/umbfy-hub/branding/` and are set as `umbfy-hub/branding/…`, which works in both cases.

They are no longer served from `/App_Plugins/UMBFY.Hub/assets/branding/`. The login script stays there. A logo the site
sets itself in `Umbraco:CMS:Content` still wins.

## Upgrade

```bash
dotnet add package UMBFY.Umbraco.Hub --version 1.1.1
```

Packages that depend on the Hub (such as the Starter Kit) accept 1.1.1 already. NuGet installs the lowest version a
package allows, so add the reference above until a package release requires 1.1.1.

Until then, a site on Hub 1.1.0 can switch the images off while it runs from its project:
`UMBFY__Hub__Branding__Enabled=false dotnet run`.
