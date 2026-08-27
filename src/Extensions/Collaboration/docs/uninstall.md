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

No required database cleanup. Collaboration awareness is ephemeral and does not ship uninstall SQL scripts.

## Optional configuration cleanup

You may remove leftover settings (safe to leave; ignored without the package):

- `UMBFY:Collaboration` section
- `ConnectionStrings:UMBFY.Collaboration` (Redis) if unused by other features

## Safety

Uninstall does **not** run destructive scripts against Umbraco content, media, or users.
