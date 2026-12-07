# Responsive Settings Editor

Mobile-first overrides keyed by Design System breakpoint ids. Only modified values are stored. Reset-to-inherit
removes a breakpoint override.

## Grid Layout mode (0.34.0)

The same editor, configured with `fields: "columns,gap,align"`, is the **UMBFY - Grid Layout** data type
(`a1000001-5555-4000-8000-000000000027`), on the Layout tab of the Card Grid and Feature Grid.

| Setting | Desktop (`base`) | Tablet / phone (`responsive.tablet/mobile`) | Output |
| --- | --- | --- | --- |
| Columns | 1–6 | 1–6 | `--umbfy-grid-cols`, `--umbfy-grid-cols-md`, `--umbfy-grid-cols-sm` |
| Gap | none … extra large | same | `--umbfy-grid-gap(-md/-sm)` (theme spacing) |
| Alignment | start, center, end, stretch | same | `--umbfy-grid-align(-md/-sm)` |

With any column set the block gets `umbfy-grid--fixed` and the grid follows exactly these columns; without one,
the grid keeps its automatic layout. Out-of-range values are ignored. The content field **Columns** stays the
fallback for desktops. Card widths (Card Settings) never exceed the desktop columns.
