# INQ-08G — Site analytics

Owner-approved 1 January 2027 (issue #310), targeting `feature/inqivo`. Read-only analytics over existing database facts. No migration, permissions configuration, paid feature gates, tracking/event capture, campaign attribution, retention changes, external service or operator mutation.

## Authorization and API

Use the existing native backoffice and independent grants (including native Administrators per the previous owner decision). Require authorized live whole-site root Browse scope, Inqivo section access and authenticated active identity. A root is eligible only when at least one panel is authorized. The existing submission read grant authorizes the submissions panel, existing lead view authorizes lead analytics, and existing workflow diagnostics resolver (including workflow view) authorizes execution analytics. One panel never grants another. Resolve on the server, verify returned actor/site, and revalidate before returning the summary; if access changes, fail closed. Do not query unavailable panels. The UI hides null/absent panels and clears all previous data on a new request, permission denial or disconnect.

- `GET /umbraco/management/api/v1/umbfy/inqivo/analytics/sites?page=1&pageSize=25` — authorized site names/keys only, bounded pages up to 100; no foreign names or counts.
- `GET /umbraco/management/api/v1/umbfy/inqivo/analytics/{root}?from=YYYY-MM-DD&before=YYYY-MM-DD` — inclusive UTC start, exclusive UTC end, one to 90 calendar days, no dates before 2000 or after today UTC (end may be tomorrow). Both endpoints are authenticated, versioned, no-store. Invalid ranges fail with 400, unauthorized roots or missing panel grants fail with 403; anonymous requests fail with 401. Authorized empty cohorts use zero counts, not an error. No export or mutation API.

## Metric definitions

| Panel | Definition |
| --- | --- |
| Submissions | Count retained accepted receipts in date range, with daily UTC buckets including zero days. Include historical/archived forms where the exact source publication still exists. Erased records disappear; the count is not a permanent event counter. |
| Leads | Current status (New, Contacted, Qualified, Won, Lost, or Unknown) of retained leads **created in the selected dates**. Overdue is the number in an open status with a follow-up date strictly before today's UTC date; closed leads are excluded. This is not a historical pipeline snapshot. |
| Workflows | Current execution state (Pending, Running, Succeeded, Dead-lettered, or Unknown) for retained executions **created in the selected dates** with a valid site/receipt/form/publication association. Succeeded is the execution ledger's success, not proof of any remote system's business processing. |

Aggregate only on the database using parameterized site/date predicates, bounded daily buckets (portable SQLite/SQL Server UTC boundary cases), fixed enum groups, 64-bit counts. No individual receipt, lead or execution identity, contact name, value, consent, note, target endpoint, request, response, token, or raw diagnostic information is selected or returned. Date and state aggregates are site-scoped; no cross-site totals or current-state trend reconstruction. The dashboard has a native navigation item, date presets and inclusive date controls (converted to the exclusive API end), accessible daily counts, clear loading/empty/error states, and responsive native UI. No visitor view denominator or false conversion rate.

## Verification

Unit coverage for independent grants, invalid range, revocation, actor mismatch and client date/response validation. Database host tests check retained counts, UTC boundaries, foreign root exclusion, current lead status/overdue and workflow outcome, and erased receipts. Browser tests cover administrator, permitted and partial-grant users, anonymous/foreign/child denial, real accepted receipt, navigation and filters, and clearing visible data after a permission error. Validate both supported Umbraco channels and both database providers through existing CI.
