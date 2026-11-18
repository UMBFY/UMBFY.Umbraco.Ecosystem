# Component Appearance

Reuses SK-01 `AppearanceResolver` and SK-02 theme presets. No second token engine.

Panel styling, spacing, entrance animations and hover effects per component (0.22.0) are on the
**Design & Motion** tab: see [COMPONENT-MOTION.md](./COMPONENT-MOTION.md).

## Precedence

1. Design System defaults  
2. Effective active theme  
3. Component default preset  
4. Selected variant  
5. Section appearance override  
6. Responsive override  

Unspecified values inherit. Distinctions between inherit / none / false / zero are preserved by `ComponentAppearanceSettings` and property editor value modes.

## Text Section defaults

`ComponentAppearanceSettings.TextSectionDefaults` with schema `umbfy.appearance.component/1`.

Diagnostics expose resolved CSS values and source metadata via `ResolvedAppearance`.
