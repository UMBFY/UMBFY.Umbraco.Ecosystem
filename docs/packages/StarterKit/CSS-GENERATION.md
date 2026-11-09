# CSS generation

`CssVariableGenerator` compiles validated design tokens into UTF-8 CSS.

## Naming

| Token id | Namespaced | Legacy alias |
| --- | --- | --- |
| `color.primary` | `--umbfy-color-primary` | `--color-primary` |
| `space.4` | `--umbfy-space-4` | `--space-4` |

Legacy aliases preserve SK-00 consumers. Prefer namespaced variables in new code.

## Document structure

1. `:root` — light/default token map (sorted by token id)
2. `[data-umbfy-color-scheme="dark"]` — dark color overrides
3. `@media (prefers-color-scheme: dark)` — system dark when not forced light
4. `@media (prefers-reduced-motion: reduce)` — collapse motion durations
5. Mobile-first `@media (min-width: …)` blocks for responsive overrides

## Safety

- Values must already pass `DesignTokenValidator` / `CssValueValidation`
- Generator rejects `{`, `}`, `<`, `>`, newlines (injection guard)
- Token references `{id}` are resolved before emission; cycles throw

## Example

```csharp
ICssGenerator css = new CssVariableGenerator();
string sheet = css.GenerateFromDesignTokens(DesignPresets.NeutralLight());
```

Illustrative output:

```css
:root {
  --umbfy-color-primary: #2563EB;
  --color-primary: #2563EB;
  --umbfy-space-4: 1rem;
  --space-4: 1rem;
  --umbfy-radius-medium: 0.5rem;
  --radius-medium: 0.5rem;
}
```

Publishing, hashing, storage, and CDN invalidation are implemented in **SK-04** — see [CSS-ASSET-PIPELINE.md](./CSS-ASSET-PIPELINE.md). `ICssGenerator` remains the token emission boundary; `ThemeCssCompiler` adds scoping, presets, minify, and hashing.
