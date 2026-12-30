# Media Order for Umbraco 2.0.1 — release notes

A fix release for users who are limited to certain media folders (media start nodes). Works with **Umbraco 17.x and
18.x**. No configuration or database changes.

## Fixed

- **Media section:** these users saw their folders in the sidebar, but the centre was blank. The section now opens the
  first folder they may use and shows its items. Any other folders stay in the sidebar. Users with access to all media
  see no change.
- **Media picker:** folders that only lead to a folder the user may use are now greyed out, as in the content tree. They
  can be opened, but not selected.

## Upgrade

Update the NuGet package to `2.0.1` and restart the site.
