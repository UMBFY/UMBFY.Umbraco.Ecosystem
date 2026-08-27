# Rollback

Safe rollback for `UMBFY.Umbraco.Collaboration` without destructive scripts.

## When to roll back

- Package boot or DI failures after install
- Incompatible host / Umbraco version
- Unexpected Collaboration behavior in production

## Steps

1. **Stop the site** (IIS / Kestrel / container) if the host will not unload assemblies cleanly.
2. **Remove the package reference**:

```bash
dotnet remove package UMBFY.Umbraco.Collaboration
```

3. **Restore and rebuild**:

```bash
dotnet clean
dotnet restore
dotnet build
```

4. **Clear stale output** if needed: delete host `bin/` and `obj/`, then restore/build again.
5. **Restart** the site.
6. **Confirm**:
   - `UMBFY.Umbraco.Collaboration.dll` is absent from output
   - `/App_Plugins/UMBFY.Collaboration/` assets are gone
   - Collaboration header app is gone

## Optional configuration cleanup

Safe to leave; ignored without the package. To tidy:

- Remove `UMBFY:Collaboration` from appsettings
- Remove `ConnectionStrings:UMBFY.Collaboration` if unused elsewhere

## Database

No database rollback is required. Collaboration does not ship persistent awareness tables or uninstall SQL.

## Redis

Optional: flush namespaced keys under your configured `KeyPrefix` (default `umbfy:collaboration:`). Not required for Umbraco content integrity.
