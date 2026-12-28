# Dynamic section colours — live backoffice QA

These screenshots were captured from a running Umbraco 18.4.0 Starter Kit test site using SQLite, not from mockups. Section backgrounds and gradient stops now share Heading colour’s compact native colour swatch, editable HEX value, Clear button and small theme swatches. Eleven numbered shades are generated for the chosen base.

## Named custom section

A custom purple base colour with shade 700 selected. The section was saved, published and reloaded through the real backoffice and management API.

![Named custom section with selected purple shade](starter-kit-named-custom-section.png)

## Base section colours

A custom teal base colour with its generated tint/shade options.

![Custom teal colour shades](starter-kit-custom-colour-shades.png)

## Linked theme colours

The existing theme palette is still available, including generated shades of a linked brand colour.

![Theme-linked colour shades](starter-kit-theme-colour-shades.png)

## Gradient

Both gradient stops use the same Heading-style control and support independently selected shades; the live preview reflects the selected stops.

![Gradient colour shades](starter-kit-gradient-shades.png)

## Verification scope

- A custom section value survived a save, validation, publish and reload on the test site.
- Invalid HEX input did not overwrite the last valid selection.
- The section picker and Heading colour use the same row and swatch implementation, covered by a frontend regression test.
- Existing theme-linked choices remained available.
- The public test page returned HTTP 200; the test page's existing blocks did not reference the new section styles, so these captures establish backoffice and persistence behavior, not a rendered front-end section comparison.
