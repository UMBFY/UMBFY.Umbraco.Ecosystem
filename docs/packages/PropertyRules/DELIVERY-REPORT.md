# UMBFY Property Rules — delivery report

What was built, what was proved, and what was not. Every figure here comes from a run
recorded in [STATUS.md](STATUS.md); nothing is estimated. Where something was not tested,
it says so rather than being left to read as done.

## 1. What it is

A free, standalone, no-code conditional property behaviour and validation engine for
Umbraco 17 LTS and 18 STS. An administrator picks a property, an operator and a value; when
that condition matches, the targeted properties are shown or hidden, made required or
optional, and left editable, disabled or read-only. It reacts as the editor types, with no
reload, and the conditional mandatory is enforced again on the server at publish.

## 2. Scope delivered

| Area | State |
| --- | --- |
| Domain model, persistence, migration | Verified |
| Evaluation engine, C# and TypeScript, one shared fixture corpus | Verified |
| Management API | Verified |
| Property picker | Verified |
| Rule management UI, editor modal, Settings dashboard | Verified |
| Content editor runtime: standard, Block List, Block Grid, nested blocks, block settings, cultures, split view | Verified |
| Server-side publish enforcement | Verified |
| Caching and invalidation | Implemented, not load-tested |
| Benchmarks | Verified, measurements recorded |
| End-to-end suite | Verified, 22 specs, both channels |
| Accessibility | Verified for what was audited; see §9 |
| Packaging | Verified by packing; marketplace submission materials not written |

## 3. Standalone, as required

No reference to Hub, Shared or any other UMBFY package. No licensing, licence keys,
activation, registration, subscription or feature gating. No telemetry, analytics or
diagnostics transmission. No runtime internet dependency and no outbound HTTP at all. No
Umbraco AI dependency.

This is enforced rather than intended: an architecture test asserts the package's transitive
closure contains no `UMBFY.*` assembly but its own, and the packed `.nupkg` declares only the
four Umbraco packages at `[17.0.0, 19.0.0)` plus
`Microsoft.Extensions.DependencyInjection.Abstractions`. The repository's legal licence is
unchanged.

## 4. Architecture

ADR-0019 carries the decisions. In short:

- Visibility and editability go through `UmbVariantPropertyGuardManager`, whose availability
  and signatures were read from the shipped `@umbraco-cms/backoffice` typings rather than
  assumed. A matching `permitted: false` wins outright and the fallback is owner-set, so the
  package only ever adds denies and only ever removes its own. No core patching, no forked
  property editors, no CSS hiding, no DOM scraping, no polling.
- One `workspaceContext` per workspace gives per-instance isolation from Umbraco's own
  instantiation model.
- Rule data is structured and closed: a fixed operator set over typed values. No expression
  language, no `eval`, no dynamic compilation. Regex runs under a bounded timeout and a
  bounded input length.
- Rules, targets and property references carry GUIDs; aliases are never the sole persistent
  identifier.
- One engine, two implementations, one corpus: the C# and TypeScript evaluators are driven by
  the same JSON fixtures, so they cannot diverge silently.

## 5. Acceptance scenario

The specification's Journey Card scenario works, measured in the browser on both channels:
with Display Link off, Link, Link Title and Link Icon are hidden; with it on they appear,
the two required ones carrying the administrator's own messages. It reacts immediately, it
works inverted, and **a value typed into a property survives being hidden and shown** — the
package never clears a value.

## 6. Verification

| Suite | Result |
| --- | --- |
| xUnit, Umbraco 18 | 124 passed |
| xUnit, Umbraco 17 | 124 passed |
| Vitest, client | 137 passed |
| Shared contract fixtures | 99 cases, agreeing in both languages |
| Playwright, live host | 22 passed on 18.1.1; the 17 pre-accessibility specs also passed on 17.6.2 |
| Architecture tests | Passed, including the standalone boundary |
| Build, both channels | 0 warnings under `TreatWarningsAsErrors` |

No test was disabled, skipped or weakened, and no warning suppressed, to get these green.

## 7. Compatibility

| | Build | Unit tests | Runtime |
| --- | --- | --- | --- |
| Umbraco 18.1.1 STS | ✅ | ✅ | ✅ measured |
| Umbraco 17.6.2 LTS | ✅ | ✅ | ✅ measured |

Both channels were booted and driven, not only compiled.

## 8. Performance

Worst case asked for — 100 rules over 100 properties — costs 71 us on 18, 94 us on 17 and
48 us in the browser evaluator. A page of 50 block instances re-resolves in under a
millisecond. Ten times the rules costs about eight times the work, so the engine is linear
in rule count. Full table in [STATUS.md](STATUS.md#benchmarks).

## 9. Accessibility

axe-core at WCAG 2.1 AA over the rule list, the Settings dashboard and the rule editor, all
clean; every control keyboard-reachable; every status tag carries words, not colour alone.
The audit found and we fixed a real WCAG 2.5.3 (Label in Name) defect in the property chooser
buttons. Screen-reader announcement order, modal focus management and RTL layout with an
Arabic backoffice were **not** tested and are not claimed.

## 10. Security

- No outbound network calls, no telemetry, no external infrastructure.
- No expression evaluation or dynamic code execution anywhere.
- Management endpoints sit behind `VersionedApiBackOfficeRoute`; an unauthenticated call
  returns 401, asserted by a spec against the live host.
- Logging records rule and property identifiers, never property values, so no content,
  personal data or confidential value reaches the log, and nothing is transmitted anywhere.
- Hidden and disabled are editing behaviours, not authorization. No permission decision
  depends on them, and the README says so rather than leaving it implicit.
- A rule that would leave a property both hidden and mandatory is reported as a diagnostic
  rather than silently published into a state the editor cannot publish from. Invalid rules
  are never deleted without the administrator asking.
- No secrets, keys or connection strings added. QA credentials came from the environment and
  are not in the diff.

## 11. Defects found by running it

Four, none of which the compiler or any unit test could see:

1. Publish enforcement silently did nothing on Umbraco 18 — `PublishedCultures` moved to a
   new interface in 18, so the call threw at runtime and the handler, which fails open by
   design, let every publish through. Fixed, with tests, and re-measured live.
2. The management client omitted the controller's own `rules` route segment, so the whole
   management UI would have 404ed. Fixed, with a test pinning all eleven endpoints.
3. The extension bundle exported its manifests both named and default, so every alias
   registered twice.
4. The property chooser's accessible name did not contain its visible text (§9).

Plus one smaller one: the Save button used an Umbraco localization key that does not resolve
on this host and rendered the raw key.

## 12. Known limitations

- RTE inline blocks are not reached; this is documented, not silently absent.
- Two instances of the **same** element type open simultaneously could not be arranged in the
  browser, so that specific check is inconclusive and is recorded as such; it is covered by a
  unit test against the real guard managers and follows from Umbraco's instantiation model.
- Caching is implemented but not load-tested.
- Marketplace submission materials are not written.

## 13. Release readiness

**Not ready to publish, and not published.** The package is not merged, not tagged, not
pushed to NuGet and not deployed; nothing was committed to `main` or `develop`; no branch was
force-pushed and no pushed commit amended. What remains before a release is §12 plus the
marketplace materials.
