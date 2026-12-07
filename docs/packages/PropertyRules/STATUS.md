# UMBFY Property Rules — delivery status

Status vocabulary, as agreed for this package:

| Status | Means |
| --- | --- |
| **Verified** | Supported by a test result or by runtime evidence recorded below |
| **Implemented** | Written and building, but not yet proven by a test or a live run |
| **In progress** | Partly written |
| **Not started** | Nothing written |
| **Blocked** | Cannot proceed, with the reason |
| **Failed** | Attempted and did not work, with the reason |

Implemented is not Verified. Nothing below is marked Verified without the evidence beside it.

Last updated: 2026-12-07 (nested blocks, block settings and Umbraco 17 at runtime added). Hosts used for runtime evidence: the repository's validation host
on **Umbraco 18.1.1** and, separately, on **Umbraco 17.6.2** (`-p:UmbracoChannel=17`), each
on SQLite with a clean unattended install and this package referenced.

## Milestones

| Milestone | Status | Evidence |
| --- | --- | --- |
| M0 Investigation and feasibility | Verified | Extension points read from the shipped `@umbraco-cms/backoffice` 17.6.2 typings; guard semantics confirmed from `UmbVariantPropertyGuardManager`; ADR-0019 |
| M1 Package foundation | Verified | Builds on both channels with 0 warnings under `TreatWarningsAsErrors`; architecture tests assert the standalone boundary; both channels also booted and exercised at runtime |
| M2 Domain model and persistence | Verified | Package migration ran on a clean SQLite install in 7 ms and created `umbfyPropertyRules` and `umbfyPropertyRuleTargets` with index and foreign key |
| M3 Evaluation engine, both sides | Verified | One fixture corpus, 99 shared cases passing in both xUnit and Vitest |
| M4 Management API | Verified | Every endpoint exercised against the live host: schema, list, create, update, validate, diagnostics, runtime feed; unauthenticated call returns 401 |
| M5 Property picker | Verified | Rendered in the live backoffice listing all six Journey Card properties by name and alias, grouped, searchable; selection drives the editor |
| M6 Rule management UI | Verified | Property Rules tab on the Journey Card element type lists the rule with its condition in words; a second rule was created end to end through the editor and read back from the API; Settings dashboard reports "No problems found in any rule" |
| M7 Content editor runtime | Verified | Standard editing, Block List, Block Grid and split view, all measured below |
| M8 Server-side publish enforcement | Verified | Publish with the conditionally required property empty returns 400 `CancelledByEvent`; filling it publishes; the condition off publishes |
| M9 Block and culture verification | Verified for Block List, Block Grid, nested blocks, block settings, standard editing, culture variance and split view. Per-instance isolation: Verified by unit test and by Umbraco's own instantiation model; the browser check remains inconclusive, see below |
| M10 Caching and invalidation | Implemented | 30 s client cache and payload cache refresher written; not yet measured under load |
| M10 Benchmarks | Verified | Measured on both channels and in the browser evaluator; figures below |
| M11 Integration and end-to-end | Verified | A committed Playwright suite of 17 specs, green against a live host on **both** channels; see below |
| M11 Accessibility review | Verified for what was audited | axe-core at WCAG 2.1 AA over this package's three surfaces, plus keyboard reachability and a colour-alone check, all committed as specs; one real defect found and fixed |
| M12 Documentation and release candidate | In progress | [README](README.md), [delivery report](DELIVERY-REPORT.md), NuGet metadata verified by packing (icon, readme, licence, App_Plugins payload, Umbraco-only dependencies), both projects registered in the solution, `umbraco-marketplace.json` written; screenshots and the docs.umbfy.com page not written |

## Runtime evidence

Measured on the live Umbraco 18.1.1 host, not inferred. Schema: Element Type `Journey Card`
(`title`, `description`, `displayLink`, `link`, `linkTitle`, `linkIcon`); Document Type
`Rules Test Page` (culture varying, with `showDetails` and `details`, a Block List and a
Block Grid of Journey Cards).

| Check | Measured |
| --- | --- |
| Standard editing, condition false | Editor renders `title, showDetails, cardList, cardGrid` — `details` hidden |
| Toggle on | Renders `title, showDetails, details, cardList, cardGrid`, `details` marked required, no reload |
| Toggle off again | `details` hidden again |
| Value preservation | Text typed into `details` is still there after hiding and showing it |
| Publish, required property empty | `400 CancelledByEvent` |
| Publish, required property filled | `200` |
| Publish, condition off | `200` — no false block |
| Block List block | Opens with `title, description, displayLink`; after ticking Display Link: `link, linkTitle, linkIcon` appear, both required ones showing the administrator's own messages |
| Block Grid block | Same behaviour as the list |
| New block instance | Each newly opened block resolves on its own, with the link fields hidden, while the page behind it has its own state |
| Split view, English and Danish | Both columns render four properties; turning Show Details on in English adds `details` to the English column only |
| Property Rules tab | Lists the rule, its condition in words, Enabled, Priority 100, targets `link, linkTitle, linkIcon` |
| Rule editor | Six sections; property picker lists all six properties; a rule created through it is stored and returned by the API |
| Settings dashboard | "No problems found in any rule." |
| Nested block (block in a block) | A Journey Card opened from the Journey Section block's own Block List reports workspace depth 2. It renders `title, displayLink`; after ticking Display Link it renders `title, description, displayLink, link, linkTitle, linkIcon`. The Journey Section workspace mounted around it keeps its own `heading, cards` throughout |
| Block settings | Journey Card is the Journey Section block's settings element type. Its Settings tab renders `title, displayLink`; after ticking Display Link it renders all six, the section's Content tab unaffected |
| Backoffice console | No errors from this package in any of the runs above |

## Umbraco 17.6.2 at runtime

The host was rebuilt with `-p:UmbracoChannel=17` and booted on its own SQLite database. The
package's migration plan ran (`Starting package migration for Property Rules`) and created
`umbfyPropertyRules` with its index, and the whole management API round trip worked:
element type and property schema read back with the per-type operator lists, rule validated,
created, listed and served over the runtime feed, diagnostics empty.

| Check on 17.6.2 | Measured |
| --- | --- |
| Standard editing, condition false | `title, showDetails, cardList, cardGrid` — `details` hidden |
| Toggle on | `details` appears, no reload |
| Toggle off | `details` hidden again |
| Value preservation | Text typed into `details` is still there after hiding and showing it |
| Publish, required property empty | `400 CancelledByEvent` |
| Publish, required property filled | `200` |
| Publish, condition off | `200` |
| Nested block (depth 2) | `title, description, displayLink` before, all six after ticking Display Link |
| Block settings | Same, on the Journey Section block's settings instance |
| Backoffice console | No errors from this package |

One Umbraco core warning appears on 17 when the toggle is clicked by script — *"Property
Editor received a Change Event who's target is not the Property Editor Element"* — emitted by
Umbraco's own property editor base class, not by this package.

The 17 host carries only the link rule, so a Journey Card there shows `description` before the
toggle. On the 18 host a second fixture rule also governs `description`, which is why the 18
measurements show it hidden. Same engine, different rule data.

## Benchmarks

From `EvaluationBenchmarks` (xUnit) and `evaluation/benchmark.test.ts` (Vitest), both
committed and run as part of the suite. Microseconds per resolve, mean over 500 iterations
after 50 warm-up rounds, on this container. Absolute numbers depend on the machine; the
shape is what matters.

| Scenario | C# on 18.1.1 | C# on 17.6.2 | TypeScript |
| --- | --- | --- | --- |
| Acceptance scenario (1 rule, 3 targets) | 1.63 us | 1.56 us | 0.88 us |
| 100 rules over 100 properties | 71.00 us | 93.63 us | 48.42 us |
| 50 block instances x 20 rules (one page) | 714 us total, 14.29 us per instance | 792 us total, 15.85 us per instance | 244 us total, 4.88 us per instance |
| 5 cultures x 100 rules (one document) | 421 us total, 84.15 us per culture | 444 us total, 88.86 us per culture | not applicable |
| 20 nested condition groups | 2.98 us | 3.81 us | covered by the shared fixtures |
| 10 rules -> 100 rules | 10.81 us -> 82.33 us (7.6x) | 10.23 us -> 88.02 us (8.6x) | 3.74 us -> 26.84 us (7.2x) |

What this says: the worst case the specification asks about — a hundred rules over a hundred
properties — costs well under a tenth of a millisecond per dataset, so a keystroke in the
editor re-resolves in a fraction of one frame, and a page of fifty blocks re-resolves in
under a millisecond. Ten times the rules costs roughly eight times the work, not a hundred,
so the engine is linear in the number of rules and there is no hidden quadratic.

The assertions in those tests sit roughly two orders of magnitude above the measurements, so
they fail on an algorithmic regression rather than on a busy runner.

## Repository-wide verification

`scripts/verify.sh` on this branch (its full run: every affected area, both channels,
architecture, hygiene):

- Hygiene: clean — no secrets, forbidden files or model ids.
- Every client workspace: build, lint, check, test — all green, including this package's.
- `UMBFY.Umbraco.PropertyRules.Tests`: **124/124** on both channels.
- `UMBFY.Umbraco.Architecture.Tests`: **61/61**, including the standalone-boundary assertions.
- Root `npm run lint`, `npm run check`, `npm test`: clean; **632** client tests across every
  package.

Three suites fail in this container and none is this package's:

| Suite | Why |
| --- | --- |
| `UMBFY.Ecosystem.Infrastructure.Tests` (16) | `SqlServerPersistenceTests` — no SQL Server in this container |
| `UMBFY.Umbraco.Collaboration.Tests` / `.IntegrationTests` (14) | `RedisPresenceStore` and multi-node hardening — no Redis in this container |
| `UMBFY.Umbraco.Web.Tests` (1) | **Fixed on this branch.** The host channel assertion expected 18 unconditionally, so it failed on every `-p:UmbracoChannel=17` run; it now expects the channel the run asked for |

Neither Collaboration nor the Ecosystem projects are touched by this branch: the whole diff
against `develop` outside the package is one project reference in the validation host, the
lock entries that follow from it, the architecture-test registration, the solution entries
and documentation.

## Browser end-to-end suite

`src/Extensions/PropertyRules/tests/e2e` is a committed Playwright suite, not a throwaway
script: fixed identifiers, idempotent provisioning through the Management API, credentials
from the environment only. It drives a host you start, on either channel.

**22 specs. 22 passed on Umbraco 18.1.1** (6.6 minutes); the 17 specs that existed before
the accessibility ones were added also **passed on Umbraco 17.6.2** (4.8 minutes). No
console error from this package in any run. The accessibility specs were run on 18 only; the
client bundle they audit is the same file on both channels.

| Spec | What it proves |
| --- | --- |
| `01-management-api` | Operators offered per property type (a True/False property is not offered `contains`, a text one is not offered `isTrue`); validation refuses a hidden-and-required rule; runtime feed; no diagnostics; an unauthenticated call returns 401 |
| `02-standard-editing` | Appears and disappears as the condition changes, with no reload; a typed value survives being hidden and shown |
| `03-publish-enforcement` | `400 CancelledByEvent` when a conditionally required property is empty; `200` once filled; `200` when the condition does not match; draft saving still works after a refused publish |
| `04-blocks` | Block List, Block Grid, a block nested inside another block (depth 2, the outer workspace untouched), and a block's settings element type |
| `05-management-ui` | The Property Rules tab lists the rule by name with its condition in words; the Settings dashboard renders; no raw localization key anywhere on screen; each culture resolves on its own in split view |

Two things the suite had to solve, both documented in `helpers/backoffice.ts`: Umbraco keeps
the backoffice access token in memory, so the suite captures the header the backoffice
already sends rather than minting a credential; and every property renders inside an open
shadow root, so the helpers walk shadow roots.

Writing it surfaced one thing worth recording: the create endpoint assigns a rule's id
itself and does not honour one supplied by the caller. That is correct for a server, but it
means a fixed id in a fixture is not enough to make provisioning idempotent, so the suite
keys rules on their name within the content type and removes duplicates an interrupted run
left behind.

## Accessibility

`06-accessibility.spec.ts` runs axe-core at WCAG 2.1 AA and keeps only the findings whose
target path names one of this package's own elements, so a violation in Umbraco's own chrome
is neither claimed nor blamed. Each scan also asserts the surface was on the page, so an
empty result cannot come from having scanned nothing.

| Surface | Result |
| --- | --- |
| Rule list (content type workspace tab) | No WCAG 2.1 AA violations |
| Settings dashboard | No WCAG 2.1 AA violations |
| Rule editor modal | No WCAG 2.1 AA violations, after the fix below |
| Keyboard reachability, rule list | No control carries a negative tabindex |
| Colour alone | Every status tag carries its own text |

### One real defect, found by the audit

The property chooser buttons failed **WCAG 2.5.3, Label in Name**: their accessible name was
the generic "Change property" while their visible text was the chosen property's name and
alias. A screen-reader user heard one thing and saw another, and a voice-control user saying
what they could see could not activate the button. Fixed by giving them a localized name
that contains the visible text verbatim — `%0% %1% — change property`, in English and Arabic
— rather than by suppressing the rule.

### Not covered by this audit

axe is a static check. It does not cover screen-reader announcement order, focus management
when the modal opens and closes, or the RTL layout with an Arabic backoffice. None of those
has been tested, so none is claimed.

## Not yet verified

- **Two instances of the *same* element type, open at the same time, in the browser.**
  Two modal block editors cannot be open at once, and the attempt to get several Journey
  Cards rendering together through the Block List's per-block `inlineEditing` setting did
  not succeed: in this scaffolded host a block created by scripted interaction never left a
  committed entry on the page, so no inline workspace was ever mounted. That is Umbraco UI
  mechanics in this host, not a result about the package, and it is why this line still says
  inconclusive. What *is* measured is adjacent and real: at nested depth 2 two block
  workspaces are mounted simultaneously and each resolves only its own rules, and the
  section block's settings instance resolves independently of its content. Same-type
  isolation itself is covered by `owner-runtime.test.ts` ("keeps two instances of the same
  element type independent") against the real guard managers, and follows from Umbraco
  instantiating one `workspaceContext` per block workspace. Recorded rather than claimed.
- **Performance under a real editing load in a browser.** The evaluator itself is
  measured below, but no profile has been taken of the whole backoffice with a hundred
  rules live, so no end-to-end "keystroke to repaint" figure is quoted.

## Defects found by running it

Both were invisible to the compiler and to every unit test.

1. **Publish enforcement did nothing on Umbraco 18.** Umbraco 18 moved `PublishedCultures`
   off `IContent` onto a new `IPublishableContentBase` that Umbraco 17 does not have. The
   package compiles against 17, so the call threw `MissingMethodException` at runtime and
   the handler, which fails open by design, let every publish through. Fixed by reading the
   property by name through `PublishedCultureReader`, with five tests; re-measured on the
   live host afterwards.
2. **The management client addressed the wrong routes**, omitting the controller's own
   `rules` segment, so the whole management UI would have returned 404. Fixed, with a test
   pinning the URL and method of all eleven endpoints.

Two smaller ones: the extension bundle exported its manifests twice (named and default), so
every alias registered twice; and the editor's Save button used an Umbraco localization key
that does not resolve on this host and showed the raw key.
