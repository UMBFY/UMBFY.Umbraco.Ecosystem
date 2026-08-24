# Umbraco Marketplace

Each extension owns `umbraco-marketplace.json` beside its README.

Required listing identity for Media Order:

- Title: Media Order for Umbraco
- NuGet: `UMBFY.Umbraco.MediaOrder`

Listings declare SemVer dependency mode so NuGet's `[17.0.0,19.0.0)` range is treated as supporting Umbraco 17 and 18.

The Marketplace listing is produced from the NuGet package plus this metadata. Do not publish from `develop` or feature branches. Marketplace releases follow the same `main` + package-scoped tag rule as NuGet (`MediaOrder/vX.Y.Z`). See [RELEASING.md](RELEASING.md).
