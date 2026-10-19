# Header appearance validation (0.74.0)

Fixture: `tools/starterkit-qa/header-appearance-fixture.html`  
Script: `tools/starterkit-qa/header-appearance-screenshots.mjs`  
Artifacts: `/opt/cursor/artifacts/header-appearance/` (copies below)

## Measured backgrounds (Chrome headless, 1280×800)

| Case | y=0 outer / inner | y=100 | y=500 |
| --- | --- | --- | --- |
| Floating · Transparent · Keep | clear / clear | clear / clear | clear / clear |
| Floating · Glass → Solid | clear / glass 78% | clear / solid | clear / solid |
| Floating · Solid · Keep | clear / solid | clear / solid | clear / solid |
| Floating · Dark Glass · Keep | clear / dark glass 72% | clear / dark glass | clear / dark glass |
| Standard · Transparent → Solid | clear / clear | solid / — | solid / — |

**Pass criteria:** Floating outer stays `rgba(0,0,0,0)` at every offset (no full-width bar). Transparent + scroll-none stays clear. Solid / Glass keep paint when scroll-none. Change-on-scroll swaps glass → solid only on the inner panel.

## Screenshots

### Floating · Transparent · Keep (scroll-none)

<img alt="Floating transparent at top" src="floating-transparent-none-y0.png" />
<img alt="Floating transparent at 100px" src="floating-transparent-none-y100.png" />
<img alt="Floating transparent at 500px" src="floating-transparent-none-y500.png" />

### Floating · Glass → Solid on scroll

<img alt="Floating glass at top" src="floating-glass-change-solid-y0.png" />
<img alt="Floating glass→solid at 100px" src="floating-glass-change-solid-y100.png" />
<img alt="Floating glass→solid at 500px" src="floating-glass-change-solid-y500.png" />

### Floating · Solid · Keep

<img alt="Floating solid at top" src="floating-solid-y0.png" />
<img alt="Floating solid at 500px" src="floating-solid-y500.png" />

### Floating · Dark Glass · Keep

<img alt="Floating dark glass at top" src="floating-dark-glass-y0.png" />
<img alt="Floating dark glass at 500px" src="floating-dark-glass-y500.png" />

### Standard · Transparent → Solid

<img alt="Standard transparent at top" src="standard-transparent-solid-y0.png" />
<img alt="Standard transparent→solid at 100px" src="standard-transparent-solid-y100.png" />

## Automated tests

- Client vitest: `header-design.test.ts` (glass clamp, transparent not converted, choice sync)
- `HeaderDesignTests` (classes, inline glass style, scroll-solid ⇒ scrolled-bg-solid, stylesheet regression against forced `!important` scrolled solid and floating outer clear)
