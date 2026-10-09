# Theme inheritance

## Precedence (leaf wins)

1. Core design tokens (parent chain root)
2. Parent theme tokens
3. Child theme tokens (structural group merge)
4. Sparse token overrides on the child
5. Component / button presets (child overlays parent by preset id)

## Rules

- `null` / omitted nested groups mean **inherit**; intentional `false`, `0`, and `none` are values.
- Maximum depth: `ThemeConstants.MaxInheritanceDepth` (8).
- Cycles and missing parents fail with actionable exceptions.
- Provenance map records which theme supplied each effective flat token.

## API

```csharp
EffectiveTheme effective = inheritance.ResolveEffective("umbfy.theme.customer");
ThemeDefinition merged = inheritance.ResolveInherited("umbfy.theme.customer");
```

Corporate theme installation is not part of SK-02; use any customer theme with `ParentThemeId = umbfy.theme.neutral` for multi-level tests.
