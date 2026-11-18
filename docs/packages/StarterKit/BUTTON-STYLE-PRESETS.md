# Button style presets

Contracts for the future UMBFY Button Group property editor.

## Variants

`primary`, `secondary`, `outline`, `ghost`, `text`

## Properties

Background / foreground / border / hover / active / disabled / focus tokens, radius, typography role, padding, icon gap, size (`small`/`medium`/`large`).

All color and spacing values must reference Design System token ids.

Neutral defaults: `ButtonStylePreset.NeutralDefaults` (`umbfy.button.*`).

Customer themes override presets without changing Button Group content nodes.

## Interaction tracking boundary

Tracking descriptors (`InteractionTrackingDescriptor`) are **behavioral**, not visual. Theme Engine exposes `IInteractionTrackingExtensionPoint` only — no GA/GTM/pixel runtime in SK-02.
