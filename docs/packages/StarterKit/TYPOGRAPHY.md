# Typography

## Font families

| Token | Default |
| --- | --- |
| `font.family.sans` / `font.family.body` | system-ui stack |
| `font.family.display` / `font.family.heading` | system-ui stack |
| `font.family.mono` | ui-monospace stack |

Licensed/self-hosted fonts are **not** embedded in the core package. Future font packages can override family tokens.

## Roles

| Role id | Notes |
| --- | --- |
| `type.display-xl`, `type.display-l` | Fluid `clamp()` sizes |
| `type.h1` … `type.h6` | Heading scale (H1/H2 fluid) |
| `type.body-large`, `type.body`, `type.body-small` | Body scale |
| `type.caption`, `type.label`, `type.button` | UI chrome |

Each role emits `.size`, `.weight`, `.line-height`, `.letter-spacing`, and optional `.text-transform` / `.text-decoration` tokens.

## Validation

- Font stacks must match the safe character allowlist (no `{` injection)
- Sizes: CSS length or `clamp(min, preferred, max)`
- Weights: 100–900

## Future component consumption

```csharp
TypographyRole body = tokens.Typography.ResolvedRoles[DesignTokenIds.TypeBody];
// Use body.FontSize / FontWeight with --umbfy-type-body-size CSS variables
```
