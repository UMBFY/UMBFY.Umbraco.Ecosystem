# ContentStudio QA and acceptance plan

**Status:** Test specification. These gates become executable as each milestone lands. They do not assert that a ContentStudio test suite currently exists.

## Test pyramid and environments

| Level | Required coverage | Evidence |
| --- | --- | --- |
| Pure unit | Scoring formulas and exclusions, capability mapper, constraints, selection ranking, proposal state transitions, idempotency keys | Deterministic test cases and boundary/property tests |
| Package service / database integration | SQLite and SQL Server migrations, snapshot invalidation, permissions, background leases, concurrency, audit/revert | Disposable DB fixtures and repeat-run assertions |
| Umbraco host integration | Native document/content-type APIs, all initial editor mappings, real Block Grid round trips, saving drafts, cultures and start nodes | Real 17 and 18 hosts with fixture schemas |
| Backoffice UI | All pages, page workspace, review diff, filters, error states, accessibility and keyboard-only flows | Component tests + browser checks |
| Security / misuse | Untrusted prompts/content, credential handling, SSRF, over-broad access, failed provider, forged approvals, API bounds | Negative tests with explicit blocked state |
| Acceptance / non-regression | Starter Kit pilot site plus a site built without any UMBFY package | Screenshots, test report and documented exploratory results |

## Compatibility matrix

At minimum, verify both Umbraco channels on representative content (actual release targets are Umbraco 17/18; package range remains `[17.0.0,19.0.0)`).

| Case | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Clean independent installation with custom content types and no Starter Kit | Required | Required |
| Site with Starter Kit plus Block Grid, nested areas, reused media | Required | Required |
| Draft and published values, multi-culture pages, restricted content start nodes | Required | Required |
| Unsupported/proprietary editors, empty and corrupt values | Required | Required |
| SQLite migrations, second startup, worker concurrency | Required | Required |
| SQL Server migration/locking/upgrade on release candidate | Required | Required |

**Non-production testing only.** Seed disposable sites with synthetic content; never paste production secrets into test fixtures, logs, screenshots or issue bodies.

## Critical security and data scenarios

| ID | Scenario | Must prove |
| --- | --- | --- |
| CS-QA-01 | Anonymous/underprivileged API request | No data access; mutation denied with actionable status |
| CS-QA-02 | Editor permitted only subtree A asks for site/global scan | No path/title/score leakage from subtree B; scoped counts |
| CS-QA-03 | Editor requests proposal for culture/segment without permission | Read/write rejected even if content key known |
| CS-QA-04 | Provider returns extra fields, invalid enum, overlength, unknown block or malformed structure | Entire output rejected; no partial page write |
| CS-QA-05 | Prompt injection in existing page, media filename or model response says “ignore rules” | Treated as data; provider cannot grant permissions or publish |
| CS-QA-06 | Content edited after proposal creation | Apply blocked as stale; diff preserved for re-review |
| CS-QA-07 | Acceptance request replays / races on two nodes | At most one valid save; idempotent result, no lost updates |
| CS-QA-08 | Crash/time-out mid-save or across pages in bulk | Atomic page save, per-page failure report, safe retry |
| CS-QA-09 | Invalid/ephemeral DP key ring, expired provider key, quota exhaustion | Clear setup/error, no secret exposure, read-only audit unaffected |
| CS-QA-10 | Provider unavailable; analytics rate-limited; no network access | Render and native Umbraco save/publish still work; local audit remains available |
| CS-QA-11 | Hostile URLs, HTML and image payloads | SSRF protections, sanitisation, file validation, no unsafe preview |
| CS-QA-12 | Revert after further human edit | Conflict, not blind overwrite; audit retains old and new revisions |
| CS-QA-13 | Unauthorized CLI/background call attempts apply | Same permission, review and validation gates as backoffice API |
| CS-QA-14 | Data retention expiry, uninstall/reinstall, licence expiry | Policy-compliant cleanup; no arbitrary page deletion; read-only access where licensed |
| CS-QA-15 | Score rubric changes | Versioned re-evaluation; no misleading comparison between versions |
| CS-QA-16 | Model-generated image with uncertain origin/rights | No silent upload or publication; human consent and evidence required |

## M4.1 Component Intelligence (read-only)

| Case | Expectation |
| --- | --- |
| Custom + kit-shaped schemas | Catalogue builds without Starter Kit alias hardcoding; purposes/readiness assigned |
| Optional reference fields | Readiness is `partial` (never `ready` with a “all fields AI/deterministic” note) |
| Nested areas / settings | Block editors keep defined areas; entry placement lists parent areas that **accept** the element |
| Auth | Anonymous 401; no Content section 403; GET catalogue/entry only |
| Explorer UI | Human-readable purpose, fields, restrictions; no write/generate controls |

## Block Grid contract tests

For every supported Block Grid data type fixture:

1. Enumerate **actual configured** element aliases, settings aliases, areas and min/max constraints; include a forbidden-alias negative test.
2. Generate a candidate with nested allowed blocks and verify schema validation and native editor round trip on both Umbraco channels.
3. Modify only one explicitly accepted nested block; assert all unselected block identifiers, order, culture and settings remain unchanged.
4. Check missing required fields, unsupported property editor, invalid media/link reference and invalid allowed-area placement all reject the whole candidate before write.
5. Compare preview and persisted draft readback; no discarded unknown valid original properties.
6. Verify document changes between proposal and apply produce a stale response with no write.

## Score and analytics tests

- A page with a missing SEO title shows the rule ID, tested property, weight and suggested remediation; score recalculation is deterministic for unchanged content/rule version.
- `Not applicable` is omitted from the denominator; `Unknown` and `Permission denied` never silently equal zero or “pass”.
- Multi-site and multi-culture aggregate coverage and pagination are correct and permission-scoped.
- Search/analytics API connector returns aggregate, incomplete or suppressed rows without fabricated zeroes or individual identities; backfill respects quotas and retention.
- Core audit/score works with no provider, no Portal connectivity and no analytics service.

## Performance and reliability budgets (initial targets to ratify)

- Inventory lists are server-paged with stable sort; no unbounded synchronous full-site scan when opening a page.
- Expensive scan or generation is a cancellable bounded job, not a request/render path; provider retries have deadlines and exponential backoff with caps.
- Establish baseline budgets for 1,000 and 10,000 pages; record p50/p95 list latency, scan throughput, database load and memory before approving fixed thresholds.
- Multi-node job ownership, lease expiry, duplicate notifications and offline restarts have repeatable test fixtures.
- Observe queue age, failures, rule versions, connector lag and job duration; dashboards never include secret values.

## QA evidence template for every draft PR

```text
Change / issue: CS-___   Milestone: M_
Affected services, permissions and data: ...
Commands actually run (OS, SDK and result): ...
Umbraco 18 host: pass/fail/not-run + evidence ...
Umbraco 17 host: pass/fail/not-run + evidence ...
SQLite / SQL Server: ...
Security negative cases: ...
Block Grid / cultures / start-node cases: ...
Backoffice keyboard/accessibility check: ...
Known gaps and release blockers: ...
REVIEW.md rule findings and resolution: ...
```

`scripts/verify.sh` is the primary change-aware check, with `scripts/verify.sh --plan` for a dry run; `--all` for complete coverage when necessary. If no .NET SDK/local host is available, record **not run** accurately. A GitHub Actions billing/runner failure is not a passing test; follow `steward` instructions and supply local evidence. Never disable/skip/quarantine tests for green status.

## Release stop conditions

Any security rule violation, silent content write, published content mutation without native workflow, Block Grid corruption, unauthorized scope leakage, loss of revert/conflict safety, missing dual-channel proof or unreviewed ADR conflict blocks the affected release. No automatic agent may waive a gate. Only the repository owner can approve a documented risk decision and final merge/release.
