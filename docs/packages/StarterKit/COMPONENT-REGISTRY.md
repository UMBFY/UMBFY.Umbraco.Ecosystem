# Component Registry

## Contract

`IComponentRegistry` / `ComponentRegistry` — in-memory, case-sensitive ids, concurrent registration.

## Rules

- Empty ids rejected
- Duplicate ids throw `InvalidOperationException`
- `GetRequired` throws `KeyNotFoundException` for unknown ids
- Built-in registration via `StarterKitBootstrapHostedService` when `RegisterBuiltInDefaults` is true

## Built-in component

| Field | Value |
| --- | --- |
| Id | `umbfy.component.text-section` |
| Category | `content` |
| Variants | `default`, `centered` |
| Content element | `umbfyTextSection` |
| Settings element | `umbfyTextSectionSettings` |

Do not create a second registry.
