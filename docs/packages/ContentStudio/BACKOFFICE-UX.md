# ContentStudio backoffice UX and wireframes

**Status:** Interaction contract. M3.6 (0.3.8) ships AI Studio document workspace, proposal review with Apply to draft
and conflict-aware revert, and dashboard proposal/job history surfaces. Follow Umbraco's current backoffice extension
points and Hub conventions; do not replace native Content or Media sections. Ship Lit/TypeScript/Vite, accessible
keyboard-first UI, responsive layouts and no external calls on front-end render.

## Rules for a first-time user

These rules win where an older section below differs.

1. **Two needed steps.** A website and an AI connection. Everything else is optional, says so, and never blocks a page.
2. **Start where the work is.** Setup opens at the first unfinished needed step. Overview shows "Get started" until AI is
   connected, then the four tasks: create a page, improve text, translate, check content.
3. **No dead ends.** If something is missing, show one box that names it and one button that goes there. Never show a
   button that cannot be used without saying why.
4. **Do not ask what is known.** Hide a choice with one option, and fill in the usual answer (the website is the parent of a
   new page).
5. **Check for people, not by them.** The connection is checked when they continue. A failure stays on the same step with
   the reason. An address that is not allowed shows the exact setting to add.
6. **Plain words.** Name what a person does or sees, not how it works inside.
7. **One dropdown.** Use `ui/select.ts` for every dropdown: a native `select` with shared styles.
8. **One layout.** Every screen uses `ui/page.ts`: a title, one line on what the screen is for, then the content. What
   needs attention comes first. Technical details are folded away under "Technical details" or "How the score works".
9. **One row, one line.** In a list the page name opens the page, and the actions stand side by side at the end. Use
   `ui/content-studio-pager.element.ts` below a list; it hides when everything fits.

Consent, key storage checks, review before saving and "never publish" are not shortened by these rules.

| Menu | Screens |
| --- | --- |
| Write | Overview, Create page, Improve text, Review |
| Your website | Pages, Health & SEO, Blocks |
| Manage | Setup guide, Business & Brand, Knowledge, Activity, Settings |

Older documents call Pages "Content Explorer", Blocks "Component Explorer" and Review "Proposals". The addresses and
aliases did not change.

Business & Brand is one form, described once in `components/business/business-profile-steps.ts`: a field has a label, one
sentence on what it is for, an example and a place. A test fails when a stored answer has no place in the form or a text is
missing. What the form says about answers AI does not get rests on `ContextIntelligenceDocumentTextTests`; change both together.
AI suggestions show in the same order and words (`content-studio-profile-suggestions`), on the profile and in Review.

`business-profile-checks.ts` says what is wrong or missing. An error stops saving; a missing answer only shows, also when the
profile is switched on. The server checks name, status and size only.

Details of a row open in `<umbfy-content-studio-sidebar>` (`ui/content-studio-sidebar.element.ts`), never below the row. It is a
native dialog, so Escape, focus and Umbraco's own windows on top of it work. Render it while it is open and drop it on
`sidebar-close`. Every screen uses `.page` from `ui/page.ts`, which sets the width and centres it.

In the page editor there is one Content Studio tab: Requests, Write now, Check this page. See
[CONTENT-REQUESTS.md](CONTENT-REQUESTS.md).

## Navigation

```mermaid
flowchart TD
  Hub["UMBFY backoffice section"] --> Overview["ContentStudio overview"]
  Overview --> Pages["All pages inventory"]
  Overview --> Queue["Review queue and jobs"]
  Overview --> Settings["Rules, roles and integrations"]
  Pages --> Workspace["Individual page workspace"]
  Queue --> Workspace
  Overview --> Insights["Search insights, later release"]
```

The editor always sees the selected **site root, culture, scope (draft/published), last scan time and permission-filtered count**. A page can be opened from the inventory or via a context action on native Umbraco content. ContentStudio enhances, never forks, the core document editing experience.

## Screen A — All pages

| Region | Contents and interactions |
| --- | --- |
| Header | ContentStudio · site picker · culture · Draft/Published toggle · latest scan · Scan now (permission-gated) |
| Summary cards | Assessed pages, coverage %, content score, SEO readiness score, critical issues and open proposals; show denominator |
| Filter bar | Search by title/path; document type, score band, issue type, owner, update date, indexability, culture and status |
| Inventory | Page title/path, status, current version, quality score, SEO score, top issue, review state, last audit |
| Row actions | Open workspace, view issues, create proposal (if authorised), navigate to Umbraco editor |
| Bulk action | Estimate/scope first, then queue **draft proposals only**; bounded batch sizes and cancel |

Illustrative inventory rows (these numbers are fictitious layout placeholders):

| Page | Quality | SEO | Top issue | Review |
| --- | ---: | ---: | --- | --- |
| `/services` | 81 | 62 | Missing SEO title | No proposal |
| `/about` | 74 | 76 | Image alternative text | Draft ready |
| `/contact` | 92 | 89 | No major issue | Applied |

The actual screen must include sample size, exclusion reasons and the rule-version label so a score cannot imply certainty without evidence.

## Screen B — Individual page workspace

The page workspace has three persistent zones on desktop, stacked on small screens:

| Left: context | Centre: evaluation / review | Right: action |
| --- | --- | --- |
| Page tree breadcrumb, document type, culture, draft/published version, owner, template and block outline | Tabs: **Health**, **SEO**, **Content & Block Grid**, **Media**, **History**; each issue shows rule, field/block and evidence | Suggested fix, edit brief, dry-run/preview, cost estimate, proposal status, Accept / Reject, Navigate to native editor |

Detailed interactions:

- **Health:** explainable dimension scores and pass/warn/fail/unknown evidence. Each row links to the corresponding field or block; no abstract numerical grades alone.
- **SEO:** preview proposed SERP title/description as *illustration* only, canonical/indexability signals, missing metadata and internal linking checks. Do not claim how a search engine will render or rank the snippet.
- **Block Grid:** visual outline of actual allowed block aliases and areas. The recommendation explains *why* a hero/features/FAQ layout matches the brief, required fields and what could not be generated. Existing blocks remain untouched unless explicitly selected.
- **Media:** current assets, missing or weak alternative text, aspect ratio and source/usage-rights evidence. Generate suggested assets only after consent, budget and rights checks in a later phase.
- **History:** score-version changes, proposal versions, reviewer identity/time, apply/save and authorised revert attempt.

## Screen C — Review a proposal

```mermaid
stateDiagram-v2
  [*] --> ReadyForReview
  ReadyForReview --> PartiallyAccepted: "Select some items"
  ReadyForReview --> Rejected: "Reject all"
  ReadyForReview --> Stale: "Content version changed"
  PartiallyAccepted --> Applied: "Validate and save draft"
  ReadyForReview --> Applied: "Accept and save draft"
  PartiallyAccepted --> Stale: "Content version changed"
  Stale --> ReadyForReview: "Regenerate and review"
  Applied --> [*]
  Rejected --> [*]
```

Each review row includes: field/block path and alias, **before/after** diff, change rationale, constraints, source provenance, score change estimate and a checkbox; unsupported items cannot be accepted. For generated media, show thumbnail, licence/rights status and explicit upload confirmation. A final confirmation displays page/culture/version and states **Save draft only — not publish**. If version/permission/allowed Block Grid configuration changed, stop and display precise conflict reasons. Accessible controls must not encode acceptance only by colour. A user may discard a proposal without modifying the page.

## Screen D — Settings, roles and jobs

Proposed backoffice permissions are granular:

| Role/capability | Inventory and score | Draft proposals | Review / apply | Manage keys/rules |
| --- | --- | --- | --- | --- |
| Site viewer | In authorised subtree | No | No | No |
| Content author | Yes | Yes in allowed subtree | No unless explicitly granted | No |
| Content reviewer | Yes | Optional | Yes in allowed subtree, drafts only | No |
| Site administrator | Yes | Yes | Yes with normal Umbraco permission checks | Yes |

Default deny applies to unknown roles. Authorisation must check both ContentStudio capability and native content node/start-node/culture permissions, **including for read-only score/search APIs**. Server-side queries are paged and filtered before response serialization.

Settings sections: score rubric and site exclusions (versioned), package licences/capabilities, provider configuration (write-only masked secrets and key-ring health), budget and concurrency limits, retention, policy for transmitting content, logs/jobs, and optional analytics consent/connectors. The job centre shows pending/running/completed/failed/cancelled, estimate vs actual cost, affected pages and actionable errors, without leaking credentials or private prompts.

## Screen E — Insights (future phase)

Opt-in aggregated landing-page dashboard: search impressions, clicks, CTR, query/category where provider permits, average search position as a provider-specific metric, sessions and conversions where the customer connects a compatible analytics source. Filter by page, date, country/device where data exists and privacy policy permits; show connector last refresh and sampling/threshold gaps. Explain difference between **content readiness score** and **measured traffic**. Do not offer a “who searched” individual identity panel; analytics connectors generally do not provide that identity and privacy rules can prohibit collecting it.

## UX acceptance rules

- All list states: loading, empty, stale cache, permission denied, unsupported property and partial scan failure.
- Keyboard access, focus management, visible labels, screen-reader status for asynchronous operations, contrast and reduced motion.
- A draft proposal is useful without a configured provider (manual fixes and rule-based guidance still work).
- Optimistic concurrency never silently overwrites editors working in native Umbraco.
- Site-wide actions always display scope and count and require confirmation; there is no “publish all generated pages” action.
