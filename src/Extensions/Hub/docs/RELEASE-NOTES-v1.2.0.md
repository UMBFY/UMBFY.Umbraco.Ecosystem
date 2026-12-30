# UMBFY.Umbraco.Hub 1.2.0

Connect a site to its UMBFY account without touching appsettings. It still needs `UMBFY.Umbraco.Shared` 1.2.0.

## Added

**Connect account works right after installing.** The Hub ships with `https://api.umbfy.com/` and
`https://portal.umbfy.com/`. An administrator presses **Connect account** in the UMBFY section and confirms in the
portal. The button also shows on localhost, where no licence is needed.

## Changed

- A site registers with UMBFY when an administrator presses Connect account, never at startup.
- Only administrators can connect the account.

## Upgrade

```bash
dotnet add package UMBFY.Umbraco.Hub --version 1.2.0
```

Connected sites stay connected. Existing `UMBFY:Ecosystem` settings keep working; `Enabled: false` keeps the link off.
