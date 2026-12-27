# UMBFY Property Rules

Conditional property behaviour and validation for Umbraco 17 LTS and 18 STS, configured by
an administrator in the backoffice. No code, no expressions, no scripting.

A rule says: *when these conditions are met, do this to these properties; otherwise do
that.* The content editor sees the result immediately — no page refresh, no reopening the
editor — and the server checks every conditional requirement again when the content is
published.

- **Free and standalone.** No UMBFY Hub, no licence key, no activation, no registration, no
  subscription check, no trial, no feature gate, no telemetry, no analytics, no external
  service. It depends on no other UMBFY package; an architecture test asserts the compiled
  assembly references no `UMBFY.*` assembly at all.
- **Native extension points only.** No Umbraco core patching, no forked property editor, no
  modified installed JavaScript, no DOM scraping, no CSS hiding of native editors, no
  polling.

## Installing

```bash
dotnet add package UMBFY.Umbraco.PropertyRules
```

The package migration creates two tables, `umbfyPropertyRules` and
`umbfyPropertyRuleTargets`, on first boot. Nothing else is required.

## Writing a rule

In **Settings → Document Types** (or an Element Type), open the content type and choose the
**Property Rules** tab.

1. **Rule** — name it after what it does, and leave it enabled.
2. **When** — add conditions. Choose a property through the searchable picker, then a
   comparison. Only comparisons the chosen property's editor supports are offered: a
   True/false property offers *is ticked* and *is not ticked*, a Textstring offers
   *contains*, *starts with*, *matches the pattern* and so on. Combine conditions with
   **And**, **Or** or **Not**.
3. **Then** — add the properties the rule acts on. Each has two branches, *when the
   conditions are met* and *otherwise*, and each branch has three independent controls:

   | Control | Values | Notes |
   | --- | --- | --- |
   | Visibility | Leave as it is / Show / Hide | Hiding never clears the value |
   | Required | Leave as it is / Required / Optional | Re-checked on the server at publish |
   | Editing | Leave as it is / Editable / Disabled / Read-only | An editing convenience, not a permission |

   A new target defaults to *show* on match and *hide* otherwise, because a rule that acted
   only on match would leave a property hidden for good once the condition turned false.
4. **Problems** — the server validates while you type and lists anything wrong. It reports;
   it never repairs, disables or deletes a rule for you.
5. **Try it** — enter test values and see what the rule would do. This runs the same
   evaluator the editor runs, so the preview cannot drift from the real behaviour.

**Settings → Property Rules** (with the UMBFY Hub installed: **UMBFY → Property Rules**) lists every problem across every stored rule in one place,
because rules otherwise live on the content type they belong to.

## The acceptance scenario

An Element Type `Journey Card` with `title`, `description`, `displayLink` (True/false),
`link` (Multi URL Picker), `linkTitle` and `linkIcon` (Media Picker).

One rule: **when `displayLink` is ticked** → show `link` and make it required, show
`linkTitle` and make it required, show `linkIcon` and leave it optional. **Otherwise** →
hide all three and drop the conditional requirement, keeping any values already entered.

This works in standard Document Type editing, in a Block List, in a Block Grid, in nested
blocks, in block settings, and per culture, including split view. Each block instance keeps
its own state.

## What it does not do

- **It is not authorization.** Hiding and disabling are editing behaviours. The engine can
  only ever *deny*, never grant, so it cannot widen access — and because the server
  re-checks requirements at publish, no decision rests on a hidden UI control. Use
  Umbraco's user permissions for access.
- **It does not clear values.** Hiding or disabling a property leaves what is stored.
- **It does not block saving a draft.** Native draft behaviour is untouched; conditional
  requirements are enforced at publish, as Umbraco enforces its own.
- **It does not reach an inline-edited block inside a Rich Text Editor.** That editor
  establishes no block workspace context, so no workspace extension runs there — Umbraco's
  own property-value user permissions have the same gap. Opening that block in its own
  editor applies the rules, and the server checks requirements on publish either way.

## Safety of rule data

Rules are structured data. There is no expression language, no scripting, no `eval` and no
dynamic compilation on either side. An author-supplied regular expression is treated as
untrusted input: pattern length, input length and a match timeout are bounded on the server,
and the client additionally declines a quantifier applied to a group that contains one.

Configuration endpoints require Document Types access; the read-only runtime feed requires
only Content access, so an editor can have rules applied without being able to rewrite them.
Writes carry a version and are rejected rather than overwriting a concurrent edit.

No content value, personal data or confidential value is logged; diagnostics carry schema
names and codes only. Nothing is transmitted off the installation.

## Architecture

[ADR-0019](../../architecture/adr/0019-property-rules-standalone-conditional-engine.md)
records the decisions. In short:

- Visibility and editability go through `propertyViewGuard` / `propertyWriteGuard`;
  conditional requirements through the owner's `UmbValidationController`; values through the
  owner's own `values` observable. The code is hosted by a `workspaceContext` manifest,
  which Umbraco instantiates once per workspace — so each block instance gets its own
  runtime and per-instance isolation needs no bookkeeping.
- The engine only ever adds `permitted: false` and only ever removes its own rules. Granting
  would override the stricter fallback Umbraco's own user-permission context installs.
- Rules key on property type GUIDs; the alias is stored for readability and import fallback,
  never as the sole identifier.
- One fixture corpus in `src/Extensions/PropertyRules/fixtures` drives both the C# and the
  TypeScript evaluator, so they cannot diverge silently.

## Status

[STATUS.md](STATUS.md) tracks each milestone with evidence.
