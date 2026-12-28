# UMBFY Property Rules 0.1.0

Conditional property behaviour for Umbraco 17 LTS and 18 STS, without code. An
administrator picks a property, an operator and a value; when that condition matches, the
targeted properties are shown or hidden, made required or optional, and left editable,
disabled or read-only. The editor sees it react as they type, and the conditional mandatory
is enforced again on the server at publish.

Free and standalone: MIT, no UMBFY Hub or Shared dependency, no licence key, no account, no
telemetry, and no outbound HTTP at runtime. Its only dependencies are Umbraco itself and
`Microsoft.Extensions.DependencyInjection.Abstractions`.

## What it does

- **Everywhere content is edited**: documents, Block List, Block Grid, blocks nested inside
  blocks, a block's settings Element Type, and split view. Two instances of the same Element
  Type on one page resolve independently.
- **Built on Umbraco's own property guards**, not on DOM manipulation or CSS selectors, so
  it does not fight the backoffice and does not break when markup changes.
- **Structured rules, never expressions**: nestable `and`/`or`/`not` groups over a closed
  operator registry. No scripting, no `eval`, bounded regular expressions.
- **Enforced on publish**, with a per-property, per-culture, per-block message. Draft saving
  is untouched. If evaluation itself cannot complete, the publish is refused rather than
  waved through; `UMBFY:PropertyRules:OnValidationFailure` makes that choice explicit.
- **Values are never cleared** by hiding a property, and a rule that would leave a property
  both hidden and mandatory is reported as a diagnostic instead of trapping the editor.
- **Import and export** as JSON, transactional: the batch is validated before anything is
  written and rolled back if it cannot complete. Cross-environment imports match properties
  by key, and by alias only when you allow it, refusing an ambiguous match.

## Verified

228 unit tests on Umbraco 18.1.1 and on 17.6.2, 195 client tests, 151 shared fixture cases
agreeing in C# and TypeScript, and 39 Playwright specs driving a live backoffice on both
channels, including axe-core at WCAG 2.1 AA over this package's surfaces. Evidence and the
honest list of what is *not* verified are in
[`docs/packages/PropertyRules/STATUS.md`](../../../../docs/packages/PropertyRules/STATUS.md).

## Install

```bash
dotnet add package UMBFY.Umbraco.PropertyRules
```

Then start the site: the package migration creates its own tables, and Property Rules
appears as a tab on each Document Type and Element Type.
