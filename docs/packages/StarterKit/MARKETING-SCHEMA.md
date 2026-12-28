# Marketing Schema (SK-07)

**Installer version:** `starter-kit-component-schema-v3`  
**Schema family:** `umbfy.starterkit.component-schema/3`

## Behavior

- Idempotent Element Type creation with stable GUID keys
- Collision-aware (alias match preserves customer types)
- Non-destructive toward existing SK-05/SK-06 types
- Prefers native editors: MediaPicker3, MultiUrlPicker, RichText, Boolean, Integer, Decimal
- Falls back to TextBox/TextArea when native data types are absent (CleanHost)
- Demo document type: `umbfySk07DemoPage`
- Fresh Block Grid installs include Text Section, Hero, Feature Grid, CTA Banner

## Compatibility

`itemsJson` / `buttonsJson` / `plansJson` fields are transitional adapters for hosts without Block List wiring. Prefer Element Type + Block List items in production editing.
