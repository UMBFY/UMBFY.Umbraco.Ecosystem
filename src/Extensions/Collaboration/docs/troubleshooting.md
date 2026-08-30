# Troubleshooting

## Package not appearing in backoffice

- Confirm `UMBFY.Umbraco.Collaboration` is referenced and restore/build succeeded.
- Hard-refresh the backoffice.
- Check `/App_Plugins/UMBFY.Collaboration/umbraco-package.json` returns 200.
- Ensure you are logged into the backoffice (anonymous users cannot use the hub).

## Static assets 404

- Clean + rebuild the host after install (`dotnet clean` then `dotnet build`).
- Confirm static web assets are enabled for the host (SDK Web/Razor projects).
- Do not copy App_Plugins manually — the NuGet RCL serves them.

## Hub stuck disconnected

- Verify `/umbraco/collaborationHub` is reachable while authenticated.
- Check reverse proxy WebSocket support.
- On multi-node hosts, confirm Redis distributed mode is configured consistently.

## Redis warnings

- If distributed mode is enabled without a connection string, Collaboration degrades.
- Fix secrets/config; do not commit credentials.
- Bounded backoff means logs should not flood — if they do, open an issue.

## False conflict toast after own save

- Current builds settle own-save races; update to the latest package if you still see this.

## After uninstall

- Remove the PackageReference, then `dotnet clean` + restore/build.
- Optional: remove leftover `UMBFY:Collaboration` config and Redis connection string entries.
- No database cleanup is required.

## Still stuck

Collect Umbraco version, Collaboration package version, single vs multi-node, and whether Redis is enabled (no secrets). File an issue on GitHub.
