# Schema Architecture (v4)

Production Umbraco Content Type / Data Type architecture for UMBFY Starter Kit (SK-05 → SK-07).

## Goals

- Native Umbraco editors for media, links, booleans, numbers, rich text, Block List, and Block Grid
- UMBFY SK-03 property editors for appearance (color, background, typography, spacing, layout, responsive, button style, tracking)
- Organized Document Type and Data Type folders
- Stable aliases and GUID keys
- Non-destructive upgrades with legacy Textstring/Textarea fields retained

## Services

| Service | Responsibility |
|---|---|
| `IStarterKitSchemaFolderInstaller` | Document Type + Data Type folders |
| `IStarterKitDataTypeInstaller` | Reusable Data Types + Block List/Grid |
| `IStarterKitComponentSchemaInstaller` | Element Types, properties, demo pages |
| `IStarterKitSchemaValidator` | Post-install correctness checks |

## Version

- Installer label: `starter-kit-component-schema-v4`
- Schema family: `umbfy.starterkit.component-schema/4`

## Related docs

- [DOCUMENT-TYPE-STRUCTURE.md](DOCUMENT-TYPE-STRUCTURE.md)
- [DATA-TYPE-STRUCTURE.md](DATA-TYPE-STRUCTURE.md)
- [PROPERTY-EDITOR-MAPPING.md](PROPERTY-EDITOR-MAPPING.md)
- [BUTTON-GROUP-DATATYPE.md](BUTTON-GROUP-DATATYPE.md)
- [BLOCK-LIST-CONFIGURATION.md](BLOCK-LIST-CONFIGURATION.md)
- [BLOCK-GRID-CONFIGURATION.md](BLOCK-GRID-CONFIGURATION.md)
- [SCHEMA-INSTALLATION.md](SCHEMA-INSTALLATION.md)
- [SCHEMA-UPGRADE.md](SCHEMA-UPGRADE.md)
- [LEGACY-PROPERTY-MIGRATION.md](LEGACY-PROPERTY-MIGRATION.md)
- [BACKOFFICE-EDITOR-UX.md](BACKOFFICE-EDITOR-UX.md)
