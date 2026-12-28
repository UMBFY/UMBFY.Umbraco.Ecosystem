# Component Schema Installation

`IStarterKitComponentSchemaInstaller` / `StarterKitComponentSchemaInstaller` provisions SK-05 Element Types using Umbraco content type and data type services.

## Safety properties

- **Idempotent** — deterministic GUID keys; existing key/alias skips without overwrite
- **Non-destructive** — alias collisions preserve user-customized types
- **Versioned** — installer version `starter-kit-component-schema-v4` / schema family `umbfy.starterkit.component-schema/4` (see [SCHEMA-ARCHITECTURE.md](SCHEMA-ARCHITECTURE.md))
- **Optional** — `UMBFY:StarterKit:AutoInstallComponentSchema` (default `false`; CleanHost validation enables it)
- **Hosted** — `StarterKitComponentSchemaHostedService` waits for `RuntimeLevel.Run`

## Provisioned aliases

| Alias | Purpose |
| --- | --- |
| `umbfyTextSection` | Content element |
| `umbfyTextSectionSettings` | Settings element |
| `umbfyButton` | Shared button element |
| `umbfySk05DemoPage` | Disposable demo page type with Block Grid |
| `UMBFY Starter Kit Block Grid` | Demo Block Grid data type |

## SK-08 extension

Corporate document type library should call the same installer patterns with additional owned aliases, collision detection, and schema version bumps — never blind overwrite of customized types.
