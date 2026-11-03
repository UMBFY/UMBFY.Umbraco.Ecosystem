# UMBFY Content Guard 1.0.2

Critical boot fix for sites that install Content Guard **without** Hub.

## Root cause

`ContentGuardLicenseGate` required `UMBFY.Umbraco.Shared.Licensing.IUmbfyLicenseContext` in its constructor. That service is registered by Hub. Standalone Content Guard installs (Hub intentionally not present) failed DI validation at startup.

## Fix

- Resolve Hub’s license context optionally.
- When Hub is absent, evaluate as standalone **usable** so core Content Guard features (including index rebuild) keep working.
- When Hub is present, Hub’s `IUmbfyLicenseContext` is still used.

## Upgrade

```bash
dotnet add package UMBFY.Umbraco.ContentGuard --version 1.0.2
```

Restart the site. No Hub package is required.

## Not changed

- Hub remains optional.
- Publish Guard / Safe Delete / Where Used behavior otherwise unchanged from 1.0.1.
