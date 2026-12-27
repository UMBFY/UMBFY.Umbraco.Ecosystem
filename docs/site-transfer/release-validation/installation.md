# Installation evidence

## Package

- ID: `UMBFY.Umbraco.EnvironmentManager`
- Version: `1.0.0-rc.1`
- Command: `pwsh ./scripts/Validate-EnvironmentManager-CleanInstall.ps1 -UmbracoMajor Both`

## Results

| Gate | Result |
| --- | --- |
| Local feed restore (U17) | PASS |
| Local feed restore (U18) | PASS |
| Compile against package refs (no ProjectReference) | PASS |
| Validate-Package.ps1 (no private keys) | PASS |

Hub connectivity is **not** required for Free edition startup or package restore.
