# Schema Upgrade

How this is proven against a website that is already built, published and being edited, on both Umbraco
channels: [UPGRADE-VALIDATION.md](UPGRADE-VALIDATION.md).

## Supported paths

- Fresh install
- SK-05 / SK-06 / SK-07 v3 → v4
- Repeated installer execution (idempotent)
- Partial installs

## Rules

- Package-owned types matched by stable GUID are upgraded by **adding** missing properties only
- Alias collisions on customer-owned types are skipped (`alias-collision-preserved`)
- Existing property editors are not rewritten (avoids implicit value conversion)
- Legacy fields remain under the Advanced tab
- Folder placement uses `MoveAsync` when safe
- Known Block List/Grid missing `EditorUiAlias` values are repaired

## Validation

`IStarterKitSchemaValidator` checks folders, Data Types (editor + UI alias), and critical properties (Hero media/buttons, Button link, Feature items, CTA buttons).
