# EM-UI Icon Redesign

## Problem

`icon.png` for Environment Manager was byte-identical to the Hub package icon (`md5 914b2de4…`), weakening brand differentiation in NuGet/Marketplace/backoffice.

## Concept

**Connected environments + controlled synchronization + secure verification**

- Navy/blue rounded tile (UMBFY palette, not purple-first Hub clone)
- Hexagonal silhouette
- Three environment nodes with sync arc + direction cue
- Central verification check badge

## Assets

| Path | Notes |
|------|-------|
| `assets/icons/environment-manager-icon.svg` | Editable full source |
| `assets/icons/environment-manager-icon-sm.svg` | Simplified ≤32px geometry |
| `assets/icons/environment-manager-icon-{16,24,32,48,128,256,512}.png` | Deterministic SVG rasterization via `sharp` |
| `icon.png` | NuGet `PackageIcon` (512) |
| `Client/public/assets/environment-manager-icon.png` | Backoffice `/App_Plugins/.../assets/` |
| `Client/public/assets/icons/*` | Size set + SVGs for packaging |

## Integration

- Section header: `UMBFY_EM_ICON_SRC` → `/App_Plugins/UMBFY.EnvironmentManager/assets/environment-manager-icon.png`
- csproj: `<PackageIcon>icon.png</PackageIcon>`
- Hub icon left unchanged

## Validation

- New package icon md5 differs from Hub
- Vite build copies public assets into `wwwroot/App_Plugins/UMBFY.EnvironmentManager/assets/`
