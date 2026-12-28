# Shared evaluation fixtures

These files are the **client/server contract** for Property Rules (ADR-0019 D6).

Conditional-mandatory validation that only exists in the browser is not validation, so the
same rule specification is evaluated twice: by `RuleEvaluator` (C#) when content is
published, and by `evaluateRule` (TypeScript) while an editor types. If the two disagree,
an editor sees one thing and publish does another.

Every file here is read by **both** suites:

- `src/Extensions/PropertyRules/tests/UMBFY.Umbraco.PropertyRules.Tests` (xUnit)
- `src/Extensions/PropertyRules/UMBFY.Umbraco.PropertyRules/Client/src/evaluation` (Vitest)

A fixture either passes in both or CI fails. Add cases here rather than in either suite.

## Files

| File | Covers |
| --- | --- |
| `normalization.json` | Raw value → normalized shape. The rules in `ValueNormalizer`'s doc comment. |
| `operators.json` | Each operator against normalized values, including the empty and unparseable cases. |
| `resolution.json` | Whole rules resolved to per-property state: priority, conflicts, hidden-and-required. |

## Shape

```jsonc
// normalization.json
{ "cases": [ { "name": "...", "raw": <any JSON>, "expect": { "kind": "boolean", "boolean": true } } ] }

// operators.json
{ "cases": [ { "name": "...", "raw": <any JSON>, "operator": "equals", "values": ["x"], "expect": true } ] }

// resolution.json
{ "cases": [ { "name": "...", "properties": { "<alias>": <any JSON> }, "rules": [ ... ], "expect": { "<alias>": { "hidden": false, "required": true } } } ] }
```

`resolution.json` addresses properties by **alias** for readability. Both suites map those
aliases to deterministic GUIDs the same way (a v5-style hash of the alias), so the fixtures
stay legible while the engine still keys on GUIDs as it does in production.
