# Uninstall

## Steps

1. Remove the PackageReference / uninstall the NuGet package:

```bash
dotnet remove package UMBFY.Umbraco.Collaboration
```

2. Clean and rebuild the host:

```bash
dotnet clean
dotnet restore
dotnet build
```

3. Boot the site and confirm:
   - `UMBFY.Umbraco.Collaboration.dll` is not in the output
   - `/App_Plugins/UMBFY.Collaboration/` assets are gone after clean
   - No Collaboration header app remains

## Database / data

Presence and editing awareness remain ephemeral. V2 discussions, tasks, inbox, notification preferences, advisory reservations and optional activity have durable tables in the Umbraco database. Removing the NuGet package does not delete these records or run uninstall SQL. Back up the database and retain or remove Collaboration data only under an explicitly approved site maintenance/retention policy; do not remove native Umbraco tables. Reinstalling a compatible version may expose retained data again subject to native access checks.

## Optional configuration cleanup

You may remove leftover settings (safe to leave; ignored without the package):

- `UMBFY:Collaboration` section
- `ConnectionStrings:UMBFY.Collaboration` (Redis) if unused by other features

## Safety

Uninstall does **not** run destructive scripts against Umbraco content, media, or users.
