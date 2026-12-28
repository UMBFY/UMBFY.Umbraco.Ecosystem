# Styling inheritance & appearance resolution

## Precedence (SK-01)

1. **Core defaults** — neutral design tokens
2. **Theme tokens** — active theme `DesignTokens` (SK-02 will add inheritance/persistence)
3. **Component variant** — `ComponentAppearanceSettings` on the descriptor
4. **Section settings** — same contract, section-level overlay
5. **Responsive override** — breakpoint-specific partial overlay

Merge rules:

- Unspecified/`null` child fields inherit the parent
- Empty strings for token ids are treated as unspecified
- Unknown token ids throw / fail validation
- Resolution is deterministic and does not mutate inputs
- Circular `{token}` references are reported as errors

## API

```csharp
var resolver = new AppearanceResolver(new DesignTokenValidator());
ResolvedAppearance resolved = resolver.Resolve(
    tokens,
    component: ComponentAppearanceSettings.TextSectionDefaults,
    section: sectionAppearance,
    breakpointId: DesignTokenIds.BreakpointDesktop);
```

`ResolvedAppearance.Sources` records provenance for debugging.

## Content vs style

Content fields remain on component content models. Appearance contracts carry only styling presets (layout, background, text, container, spacing, alignment, radius, shadow, responsive overlays).

## Future

- SK-02: theme inheritance trees and persisted activation
- SK-03: visual section property editors binding to these contracts
