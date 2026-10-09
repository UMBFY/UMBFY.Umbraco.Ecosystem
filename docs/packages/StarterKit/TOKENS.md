# Design tokens

## Identifier conventions

- Dot-separated stable ids: `color.primary`, `space.4`, `radius.medium`
- CSS custom properties: `--umbfy-{id-with-dashes}` plus legacy `--{id-with-dashes}`

## Color groups

| Group | Examples |
| --- | --- |
| SK-00 legacy | `color.background`, `color.surface`, `color.foreground`, `color.muted`, `color.border`, `color.accent`, `color.accent-foreground` |
| Brand | `color.primary`, `color.primary-hover`, `color.primary-active`, `color.secondary`, `color.secondary-hover`, `color.accent-hover` |
| Surfaces | `color.surface.page\|primary\|secondary\|elevated\|muted\|inverse` |
| Text | `color.text.primary\|secondary\|muted\|inverse`, `color.text.link`, `color.text.link-hover` |
| Borders | `color.border.default\|strong\|subtle\|focus` |
| Status | `color.status.success\|warning\|error\|info` |
| Buttons | `color.button.primary.bg\|fg\|hover`, secondary, outline, disabled |

Allowed values: `#RGB` / `#RRGGBB` / `#RRGGBBAA`, `rgba(...)`, `transparent`, `currentColor`.

## Spacing

Canonical rem map (central contract):

| Step | Value |
| --- | --- |
| 0 | `0` |
| 1 | `0.25rem` |
| 2 | `0.5rem` |
| 3 | `0.75rem` |
| 4 | `1rem` |
| 6 | `1.5rem` |
| 8 | `2rem` |
| 10 | `2.5rem` |
| 12 | `3rem` |
| 16 | `4rem` |
| 20 | `5rem` |
| 24 | `6rem` |
| 32 | `8rem` |

Presets: `None`→0, `Compact`→4, `Comfortable`→6, `Spacious`→8, `ExtraSpacious`→12.

## Containers

`container.narrow` 40rem · `container.standard`/`default` 64rem · `container.wide` 80rem · `container.extra-wide` 90rem · `container.full` 100% · `container.gutter`

## Radius / shadow / motion / focus

See `DesignTokenIds` for the full inventory (`radius.*`, `shadow.*`, `motion.*`, `focus.ring.*`).

Shadows must match the validated allowlist shape — arbitrary `box-shadow` strings from editors are rejected.

## Extensions

`DesignTokens.Extensions` may add custom ids that **do not** collide with built-ins. Values may reference other tokens as `{token.id}` (cycles are detected).
