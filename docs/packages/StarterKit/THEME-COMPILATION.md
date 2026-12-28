# Theme compilation

`ThemeCssCompiler` wraps `ICssGenerator` (unchanged SK-01 contract) and adds:

1. Theme isolation via `[data-umbfy-theme="{validated-id}"]` (replaces bare `:root`)
2. Button style preset rules (`.umbfy-btn`, `.umbfy-btn--{variant}`)
3. Component appearance contract rules (`.umbfy-component--{layout}`)
4. Deterministic minify (`CssOptimizer`)
5. Content hash of **final emitted UTF-8 bytes**

Compiler version: `1` (`ThemeCssCompiler.CompilerVersion`).

## Sample (readable)

```css
[data-umbfy-theme="umbfy.theme.neutral"] {
  --umbfy-color-primary: #2563EB;
  --color-primary: #2563EB;
}
.umbfy-btn { display: inline-flex; align-items: center; }
.umbfy-btn--primary {
  background: var(--umbfy-button-primary-background);
  color: var(--umbfy-button-primary-foreground);
}
```

Unsafe theme ids and CSS injection characters are rejected. Semantically identical inputs under the same compiler version produce identical hashes.
