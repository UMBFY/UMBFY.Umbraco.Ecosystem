# Block Grid Integration

Native Umbraco Block Grid is the page composition surface. UMBFY does not invent a parallel serialization format.

## Mapping boundary

`IBlockGridIntegrationBoundary` / `BlockGridComponentMapper`:

- Component id → content Element Type alias
- Component id → settings Element Type alias
- Element alias → component id

UMBFY component ids remain distinct from Umbraco aliases/keys.

## SK-05 demo schema

| Alias | Kind |
| --- | --- |
| `umbfyTextSection` | Content element |
| `umbfyTextSectionSettings` | Settings element |
| `umbfyButton` | Shared button element (foundation) |
| `umbfySk05DemoPage` | Disposable demo document type |
| `UMBFY Starter Kit Block Grid` | Demo Block Grid data type |

Provisioning is optional (`AutoInstallComponentSchema`) and idempotent via deterministic GUIDs.

## Supported

- Block order, allow-at-root, content/settings separation
- Future category grouping via catalogue ids
- Allowed-component restrictions via Block Grid configuration

## Deferred

Full corporate Block Grid compositions and nested area libraries (SK-08).
