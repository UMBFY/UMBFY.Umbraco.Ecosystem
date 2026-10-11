# Button Group Data Type

**Name:** `UMBFY - Button Group`  
**Key:** `a1000001-0006-4000-8000-000000000020`  
**Editor:** `Umbraco.BlockList` / `Umb.PropertyEditorUi.BlockList`  
**Allowed element:** `umbfyButton` (`a1000001-0005-4000-8000-000000000003`)

## Button Element (`umbfyButton`)

| Group | Property | Data Type |
|---|---|---|
| Content | `link` | UMBFY - Single Link |
| Content | `accessibleLabel` | Textstring |
| Appearance | `styleVariant` | UMBFY - Button Style Picker |
| Appearance | `size` / `shape` / `iconPosition` | Dropdowns |
| Tracking | `tracking` | UMBFY - Tracking Settings |
| Advanced | `label`, `url` (legacy) | Textstring |

New authoring uses Block List storage. Legacy `buttonsJson` remains on parent sections for rollback.

> 0.25.0 (SK-10): the button's **Color Token** field was removed. It was never rendered, and the button's
> **Style** (primary, secondary, outline, …) already sets its colours. See [SCHEMA-AUDIT.md](./SCHEMA-AUDIT.md).
