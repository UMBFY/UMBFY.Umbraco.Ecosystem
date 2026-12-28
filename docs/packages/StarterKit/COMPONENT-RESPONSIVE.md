# Component Responsive Behavior

Foundation components use SK-01 breakpoints and SK-03 responsive property editors.

## Breakpoints

Theme / design-system breakpoints drive Header collapse, column stacking, button-group wrap, and Hero media repositioning.

## Per component

| Component | Behavior |
| --- | --- |
| Header | Horizontal → mobile drawer |
| Navigation | Nested lists in drawer |
| Hero | Split stacks; background remains full-bleed |
| Button Group | Wrap / `StackOnMobile` |
| Columns | Stack with configurable order |
| Footer | Multi-column → stacked groups |
| Section | Spacing / container width overrides |

## Light / dark / system

Color scheme follows Theme Engine policy. Components consume CSS variables — no hardcoded surface colors.

## RTL

Logical CSS properties preferred. Header markup may add `rtl` class; do not blindly reverse the entire DOM.

## Testing

Viewport matrix: mobile, tablet, desktop, wide. Unit tests cover grid templates and RTL class; browser automation covers overflow and menu interaction.
