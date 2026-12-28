# Content Studio for Umbraco

Content Studio is a schema-aware content intelligence workspace for Umbraco 17 and Umbraco 18.

Content Studio provides schema and property editor discovery, Block Grid / Block List configuration, a
permission-scoped content inventory, a provisional health score with findings and remediation for each page, persistent
semantic mappings, (from 0.3.4) secure configuration of AI provider connections, (from 0.3.5) durable AI generation
jobs with a lease-based background worker, (from 0.3.6) schema-driven structured generation that persists
**ReadyForReview** proposals, (from 0.3.7) an **AI Studio** document workspace with proposal review, and (from 0.3.8 /
0.3.9) authorised **draft-only apply** of accepted proposal items with conflict-aware per-field revert and hardened
`BookkeepingIncomplete` recovery. Content Studio never publishes, schedules or unpublishes; publishing remains a native
Umbraco action. Authored content is sent to a customer-configured provider only when transmission consent and egress
policy allow it, and only for generation jobs. M3.7 / M3.7B validation evidence:
[VALIDATION-EVIDENCE-M3.7.md](../../../docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.7.md),
[VALIDATION-EVIDENCE-M3.7B.md](../../../docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.7B.md)
(formal M3 release still **NOT READY** while OD-02/OD-11 remain Proposed).

> Health scores are **provisional** (policy `content-health-v1-provisional`). They assess configured content and
> editorial metadata, not rendered pages, and make no search-ranking or accessibility-compliance claims. See
> [docs/SCORING-POLICY.md](docs/SCORING-POLICY.md) and [docs/CONTENT-HEALTH.md](docs/CONTENT-HEALTH.md).

- NuGet: `UMBFY.Umbraco.ContentStudio`
- Supports: Umbraco 17 and Umbraco 18 (`[17.0.0, 19.0.0)`)
- Installs: `UMBFY.Umbraco.Hub` and `UMBFY.Umbraco.Shared` as NuGet dependencies
- Alias prefix: `Umbfy.ContentStudio`
- Static assets: `/App_Plugins/UMBFY.ContentStudio/`
- Documentation: https://docs.umbfy.com/

## Install

```bash
dotnet add package UMBFY.Umbraco.ContentStudio
```

Build and run the site. Content Studio's package migration creates its own tables (semantic mappings since 0.3.2;
AI connections, credentials, consent, connection audit and key-ring canary since 0.3.4; generation jobs, job audit and
usage since 0.3.5; proposals and proposal items since 0.3.6). Nothing else needs to be configured unless you want to
store AI provider credentials or enable the generation worker (see below).

## What you get in 0.3.0

- **Content Studio in the UMBFY section** with everything in one place. Administrators see it after installing; give other user groups the
  section "Content Studio" in Umbraco.
- **Document workspace view "Health & SEO"** showing scores, coverage, findings and remediation for the open page.
- **Hub registration** with public diagnostics (version, features, no content writes).
- **Management API** (Content section policy, GET only):
  - `GET /umbraco/management/api/v1/umbfy/content-studio/status`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/overview`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/schema`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/inventory`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/inventory/{key}`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health/summary`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health`
  - `GET /umbraco/management/api/v1/umbfy/content-studio/health/{key}`

### Supported property editors (capability kinds)

Short text, long text, rich text, numeric, boolean, date/time, dropdown, checkbox list, content picker, media picker,
multi URL picker, Block Grid, Block List. Other built-in editors are **unsupported**; custom editors are **unknown**.
Content Studio never guesses serialization for unsupported editors.

### Health & SEO behaviour

Twelve rules cover content quality, SEO readiness, accessibility & media and structure & trust. A page gets an
overall score only when enough rules could be assessed; otherwise it shows **Insufficient evidence** (never a false 0
or 100). Rules that cannot be assessed (unmapped SEO properties, unsupported editors, malformed block JSON) are listed
as "Not assessed" and are not counted as failures. Utility pages such as contact or thank-you pages are exempt from
main-content checks. Assessment is limited to the same start-node and Browse scope as the inventory.

### Inventory behaviour

Results are limited to the caller's content start nodes and Browse permission. Lists are paged (max 100 per page) with
a hard scan limit. Property values are never returned.

## AI provider connections (0.3.4)

AI provider packages are installed separately; with none installed, everything above keeps working. Content Studio core
owns connection records, credentials, consent and outbound traffic; provider packages never store secrets.

- **Credentials** (API key or bearer token) are write-only: protected with ASP.NET Core Data Protection, never returned,
  logged or exported. Storing or using them requires a durable key ring shared by every server **and** the operator
  attestation below. Read [DATA-PROTECTION-RUNBOOK.md](../../../docs/packages/ContentStudio/DATA-PROTECTION-RUNBOOK.md)
  before enabling it.
- **Transmission consent** is recorded per connection and site with policy version
  `content-studio-transmission-consent-v3` ([wording](../../../docs/packages/ContentStudio/CONSENT-POLICY-v3.md)). It is
  withdrawn automatically when the endpoint, authentication method, credential or policy changes.
- **Outbound traffic** only reaches hosts in the deployment allowlist, over HTTPS (HTTP only for loopback when local
  endpoints are enabled). Cloud metadata and link-local addresses are always blocked; private networks are blocked
  unless enabled; DNS answers are checked at connect time; redirects must stay on the same host and drop credential
  headers; responses are size-limited.
- **Missing provider:** if a provider package is removed, its connections show as unavailable. Content Studio never
  switches to another provider.

Configuration (`appsettings.json`):

```json
{
  "UMBFY": {
    "ContentStudio": {
      "Ai": {
        "DurableKeyRingAttested": false,
        "AllowedOutboundHosts": [ "api.provider.example" ],
        "AllowProviderPackageHosts": true,
        "AllowPrivateNetworkEndpoints": false,
        "AllowLocalOllamaEndpoints": false,
        "MaxResponseBytes": 4000000,
        "RequestTimeoutSeconds": 120,
        "ConnectionAuditRetentionDays": 365,
        "Jobs": {
          "Enabled": true,
          "WorkerEnabled": true,
          "PollIntervalSeconds": 5,
          "MaxConcurrentJobs": 2,
          "LeaseDurationSeconds": 120,
          "MaxAttempts": 3,
          "MaxQueuedJobs": 100,
          "MaxRunningJobs": 10,
          "RetentionDaysTerminalJobs": 30,
          "RequestTimeoutSeconds": 110,
          "JobTimeoutSeconds": 600,
          "MaxOutputTokens": 8192,
          "RequireFourEyes": false
        }
      }
    }
  }
}
```

Allowlist entries are a host (`api.provider.example`), a subdomain wildcard (`*.provider.example`) or a host with port
(`gateway.example:8443`, `[::1]:11434`). An entry without a port matches only the scheme's default port. An empty
allowlist blocks all outbound calls.

Set `Jobs:WorkerEnabled` to `false` on front-end-only nodes. SQLite deployments are single-node only for job claiming.
Terminal jobs are retained for `RetentionDaysTerminalJobs` (default 30); active jobs are never swept. Raw prompts and
provider responses are not stored.

Management API (Settings section access; site-scoped rows also need Browse permission on the site root):

- `GET|POST /umbraco/management/api/v1/umbfy/content-studio/ai/connections`, `GET|PUT|DELETE …/ai/connections/{id}`,
  `POST …/{id}/enable`, `POST …/{id}/disable`, `GET …/ai/connections/key-ring`
- `PUT|DELETE …/ai/connections/{id}/credential` (also requires the manage-credentials policy)
- `POST …/ai/connections/{id}/test`, `POST …/ai/connections/{id}/models` (test policy; no content is sent)
- `GET …/ai/consent/policy`, `GET|POST …/ai/consent`, `POST …/ai/consent/{id}/revoke`
- `GET …/ai/connections/audit`

Generation jobs Management API (Content section access; native Browse/Update on the site/document also required):

- `GET /umbraco/management/api/v1/umbfy/content-studio/ai/jobs`
- `GET …/ai/jobs/{id}`
- `POST …/ai/jobs/estimate`
- `POST …/ai/jobs` (idempotent submit; no provider call in the request)
- `POST …/ai/jobs/{id}/cancel`

Proposal API (Content section; native Browse on the site/document; decisions also need Update + `ReviewProposals`):

- `GET /umbraco/management/api/v1/umbfy/content-studio/ai/proposals`
- `GET …/ai/proposals/{id}`
- `POST …/ai/proposals/{id}/items/{itemId}/accept|reject|clear`
- `POST …/ai/proposals/{id}/accept-all`
- `POST …/ai/proposals/{id}/reject`
- `POST …/ai/proposals/{id}/refresh-stale`

AI Studio workspace API (Content section):

- `GET …/ai/workspace/readiness`
- `GET|POST …/ai/workspace/plan`

Apply / revert API (Content section; draft only — never publish):

- `POST …/ai/apply/proposals/{id}/preflight`
- `POST …/ai/apply/proposals/{id}`
- `GET …/ai/apply/{applyId}`
- `GET …/ai/apply/history`
- `GET …/ai/apply/{applyId}/revert/availability`
- `POST …/ai/apply/{applyId}/revert/preflight`
- `POST …/ai/apply/{applyId}/revert`

Backoffice surfaces (0.3.9): document workspace **AI Studio**, proposal review with **Save to draft** + conflict-aware
**Revert**, confirmation modal, unsaved-workspace guard, dashboard **Proposals** and **AI history** tabs.

Apply/revert changes only the accepted properties and saves the draft through `IContentService.Save`. Jobs still never publish. Production
registers the schema-driven generation executor (0.3.6). Core never references the OpenAI package.

**For provider package authors:** make outbound calls through the core egress client so every policy above applies:

```csharp
HttpClient client = httpClientFactory.CreateClient("UMBFY.ContentStudio.AiEgress");
```

Use the `AiResolvedConnection.CredentialMaterial` handed to your provider for the request only; do not cache or log it.

## Permissions

Everything is checked on the server, not only hidden in the UI:

- Anonymous requests return `401`.
- Backoffice users without the **Content** section get `403` on read endpoints.
- Inventory items outside the user's start nodes are omitted (and detail lookups return `404`).
- Inventory, health, schema and provider discovery endpoints are read-only (`GET`).
- Semantic mapping and AI connection, credential, consent, test and audit endpoints require **Settings** section
  access. Requests that name a site root also require native Browse permission on it; site-scoped connections the user
  cannot browse are hidden.

## What this release does not do

No publish/schedule/unpublish, changes to blocks on existing pages, campaign automation, social connectors or
persistence of health results. Draft apply/revert is supported for accepted text/SEO proposal items only; Page Composer creates new draft pages. Concrete AI
providers ship as separate NuGets. Health findings are advisory: nothing is fixed or published automatically. OD-11
score deltas are not shown (rule-level notes only).

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues

## Plans and licence

Content Studio has a free plan and paid plans. Checking content, and reviewing or undoing results, needs no plan. Starting work
with AI on a live website needs one; for the free plan, connect the site to an UMBFY account in the Hub. Local test sites need
none. What a plan includes is shown in the portal and in Content Studio.
[How plans work, and what is sent to UMBFY](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/docs/packages/ContentStudio/LICENSING.md).

[UMBFY Commercial Software Licence](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/LICENSE-COMMERCIAL.txt). You may
always read, debug and extend the source, and anything you make with it is yours. The one thing the licence does not permit is
removing the licence check and redistributing that build. The AI connector packages (`UMBFY.Umbraco.ContentStudio.AI.*`) are MIT.
