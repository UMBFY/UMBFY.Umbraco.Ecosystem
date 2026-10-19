# Header appearance validation (0.74.0)

**Full one-by-one matrix:** [REPORT-ALL.md](./REPORT-ALL.md) — **41 unique cases × 3 offsets (0 / 100 / 500 px)** under `all/`.  
Assertions: **0 failures** (Floating outer stays clear; transparent+scroll-none stays clear; solid keeps paint; change→solid paints the inner panel).

Fixture: `tools/starterkit-qa/header-appearance-fixture.html`  
Script: `tools/starterkit-qa/header-appearance-screenshots.mjs`  
Artifacts: `/opt/cursor/artifacts/header-appearance-all/`

## Coverage

| Sweep | What |
| --- | --- |
| Floating × appearance | transparent, solid, gradient, glass, dark-glass, brand, dark — keep (scroll-none) |
| Standard × appearance | same seven appearances — keep |
| Floating transparent × scroll | none, solid, elevate, change→solid |
| Floating glass × scroll | none, solid, elevate, change→solid |
| Glass → scrolled appearance | transparent, solid, gradient, glass, dark-glass, brand, dark |
| Layouts | minimal, overlay × transparent/solid/glass/dark-glass |
| Extras | elevate, hide-on-scroll, sticky off, page (no hero), light hero, legacy `translucent` |

## Spot checks

### Floating · Transparent · Keep @ 100px (no full-width bar)

<img alt="Floating transparent keep at 100px" src="all/floating__transparent__scroll-none-y100.png" />

### Floating · Brand · Keep @ 0px

<img alt="Floating brand at top" src="all/floating__brand__scroll-none-y0.png" />

### Floating · Glass → Dark Glass @ 100px

<img alt="Floating glass to dark-glass at 100px" src="all/floating__glass__scroll-change__to-dark-glass-y100.png" />

### Standard · Dark · Keep @ 0px

<img alt="Standard dark at top" src="all/standard__dark__scroll-none-y0.png" />

### Overlay · Transparent → Solid @ 100px

<img alt="Overlay transparent to solid at 100px" src="all/overlay__transparent__scroll-solid-y100.png" />

See [REPORT-ALL.md](./REPORT-ALL.md) for every variation.
