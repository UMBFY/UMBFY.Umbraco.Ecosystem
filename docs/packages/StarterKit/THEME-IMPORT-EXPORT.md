# Theme import / export

## Package schema

`umbfy.starterkit.theme/1` JSON document: metadata + configuration.

## Rules

- Max size: 512 KiB
- Reject `<script`, `javascript:`, comments, trailing commas
- Validate schema, parent references, tokens, presets
- Dry-run diagnostics available
- Import creates/updates a **draft only** — never activates or publishes
- Cannot overwrite built-in neutral theme id

## Future

Package media/asset transfer is documented as a future contract; not implemented in SK-02.
