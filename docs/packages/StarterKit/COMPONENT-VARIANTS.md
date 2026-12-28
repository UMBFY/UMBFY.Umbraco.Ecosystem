# Component Variants

`IComponentVariantResolver` validates requested variant ids against `IComponentDescriptor.SupportedVariants`.

## Rules

- Stable ids (`default`, `centered`, …)
- Unknown → fallback to `DefaultVariantId`
- View paths derived only from sanitized variant ids (never raw editor filesystem input)
- Mapping: `{ViewFolder}/{PascalVariant}.cshtml`

## Text Section

| Id | Description |
| --- | --- |
| default | Left-aligned layout |
| centered | Centered layout + alignment preset |

Future Hero/Card variants follow the same contract without changing the resolver.
