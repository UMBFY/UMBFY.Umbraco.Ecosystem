# INQ-09C — Installation, deployment and operations

This runbook consolidates the approved V1 contracts, not a change to them. Inqivo is still a non-packable prerelease preview. No NuGet publication, licence split, retention policy, operator retry or live deployment is approved by this milestone. See [release gates](RELEASE-READINESS.md) and obtain the owner-approved release/distribution decision before a consumer install.

## Deployment preflight

- Use the approved compatible Umbraco channel (17 or 18), matching supported .NET runtime and SQLite or SQL Server. Use a dedicated database and service identity, restrict access, and verify backups and restore before any change. Do not assume a project-reference preview is a packaged installation.
- After package release approval, install the supported published Shared/Hub dependencies through NuGet and the approved Inqivo package; no Node build should be required on a consumer server. Verify static web assets, Razor rendering and native backoffice routes on the clean host. If Starter Kit is installed, the optional Inqivo Form Block is additive; the existing Contact Form remains independent. Otherwise use [the independent Razor renderer](PUBLIC-FORMS.md).
- Perform application and schema upgrades on an isolated staging copy first. Use synthetic test content and no real recipients, webhook destinations or production keys. Quiesce the worker across all nodes before upgrading; avoid mixed package versions processing the same queue. Check native Umbraco migration completion and repeat boot, form history, existing records and privacy operations on the chosen database provider. In a load-balanced installation coordinate Umbraco's supported migration/server roles; never run manual schema SQL to bypass a failed migration.
- Install on the supported Windows/IIS or Linux service/container hosting model, with a matching framework runtime (and ASP.NET Core hosting module for IIS), TLS, a narrowly scoped service/app-pool identity and durable database/data paths. Verify file and directory permissions on the actual runtime identity, including read access to published assets and only required write access to data and key storage. Keep configuration and key material out of the web root.
- For a multi-node installation use one supported shared database, a durable shared Data Protection key repository, the same application discriminator and cryptographic key access for each node. Restrict and encrypt keys at rest, and test restoration of the key ring with its protection material; never commit it or embed it in artifacts. Configure signing keys/SMTP settings only through trusted host secret/configuration mechanisms. The validation host's disposable unencrypted key ring is not a production configuration example.
- Configure TLS termination and forwarded headers in the **host**, accepting forwarded information only from the explicitly trusted proxy/network; ensure the app sees the real scheme/host and canonical page path. Do not trust public forwarded headers. Apply host-level body/form and request limits before model binding (Inqivo action limit: URL-encoded, positive Content-Length, at most 512 KiB), and distributed rate controls as required. Per-node abuse protection is not a DDoS service.
- Bypass CDN, reverse-proxy and output caching on every page/fragment containing an Inqivo form, including validation/success. Verify `Cache-Control` includes `no-store` on public form responses and authenticated management reads; never cache antiforgery cookies or protected contexts. Avoid collecting visitor values, full request bodies, context/lease tokens, credentials or webhook headers in access/diagnostic/telemetry logs.
- Verify the native `umbfyInqivo` section and effective content-root Browse scope. Native Administrators receive existing operation grants within native scope. Non-administrator submission read/export/erase, workflow view/manage/diagnostics and lead view/manage/delete grants are independently allowlisted; grant only what is needed. See the feature-specific contracts rather than giving all users administrator access.

## Controlled upgrade and rollback

1. Maintain a known-good build, change plan and tested backups before the window. Disable the workflow processor on every node, confirm no in-flight work remains or follow the unknown-outcome procedure below, then quiesce visitor writes during the backup/upgrade as appropriate. Record the backup point, application/channel and package version, not visitors' values.
2. Back up the application/content and database consistently, plus protected configuration and key-ring recovery material under the host's access controls. Verify the backup can be restored in isolated staging. Do not expose production data or credentials to CI. A file copy of a live SQLite database alone is not a verified consistent backup; use the database's supported consistent backup procedure.
3. Apply the approved build/upgrade with workers still disabled. Check native runtime readiness, package migration success, management authentication/access, form publication/version history, actual public form validation and one synthetic receipt in staging, records/export/erase permissions, diagnostics, and the installed assets. Repeat the restart and check retained data.
4. If verification fails, keep traffic/worker paused as appropriate. Do not downgrade a binary onto an incompatible upgraded database or edit migration/lease tables manually. Follow the tested application-and-database rollback plan, with compatible restored protected configuration and key material.
5. **Database restoration is not external rollback.** A restored queue may omit a reservation/acknowledgement that happened after the backup. Never enable the worker on a restored database until a reviewed reconciliation determines which work might already have been dispatched; no supported operator redrive or queue-edit procedure exists. Keep delivery disabled and escalate uncertain cases. Restore only into an isolated environment initially and consider erasures made after the backup before returning data to service.

## Workflow operation and diagnostics

The safe default is a disabled worker. Merely enabling a provider does not opt a site into scheduled work. Configuration is host-owned, not visitor/editor input.

```json
{
  "UMBFY": {
    "Inqivo": {
      "WorkflowProcessor": {
        "Enabled": false,
        "SiteRootKeys": []
      }
    }
  }
}
```

Before a separately approved live opt-in, verify the root is current and explicitly allowlisted (1–32 unique live top-level roots), configure the intended action's independent allowlist and review the existing backlog. A previously queued action may become executable after enablement. Use one configuration policy across all processing nodes. See [worker](WORKFLOW-PROCESSOR.md), [SMTP](WORKFLOW-EMAIL.md), [source-owned lead automation](WORKFLOW-LEADS.md) and [signed webhook](WORKFLOW-WEBHOOK.md). Inqivo does not probe a real transport during configuration and a valid configured action is not evidence that an external server is healthy.

| Symptom | Safe operational response |
| --- | --- |
| Published form missing or submit rejected | Check the live canonical page/root, form publication/archive state, request origin, same-page routing, protected context/antiforgery, configured host limits, cache bypass and key ring. Do not disable validation; reload to obtain a fresh context for an intentionally new submission. |
| Management request denied | Verify active native identity, section, live root Browse access and the independent operation grant. Never assign broad privileges or change data directly to bypass denial. |
| Queued workflow not progressing | Confirm live root allowlisting, worker opt-in, runtime Run, registered executable action and its valid site policy. Check authorized metadata-only execution diagnostics. Unavailable valid work intentionally retains its attempt count. Review backlog before any opt-in. |
| Running/expired metadata step | Existing fenced leases allow bounded recovery by a valid worker; do not manually modify the lease or checkpoint. |
| Email/Webhook dispatch started, outcome unknown, dead-lettered | Treat reservation as possibly delivered. A successful transport checkpoint is not proof of downstream handling. The processor does not automatically re-send an ambiguous reservation. Use authorized metadata-only diagnostics to investigate, and reconcile with separately authorized external system operators. No operator retry or direct ledger update is supported. |
| Submission erased during workflow | The form fence prevents unauthorized late checkpoints/recreation. An already reserved external notification cannot be recalled. Source-owned automated CRM records are erased transactionally with source; independent CRM records follow their separate manual privacy contract. |
| Database/host unavailable | Restore availability using the approved hosting and backup plan, not an ad hoc queue replay. Confirm runtime and diagnostics before resuming delivery. |

A workflow step uses a 60-second database lease; the worker polls every 30 seconds and one step per site per tick under the bounded scan. An in-flight native SMTP call may delay the local host; configure and monitor the host transport appropriately. Multiple nodes use fencing, not a guarantee of exactly-once external delivery. Monitor queue/terminal outcomes with scoped diagnostics, not raw database fields or secrets.

## Privacy and removal

Manual source submission erasure requires the independent grant and explicit confirmation. It removes dependent workflow records and source-owned automated CRM records; metadata-only erasure history is retained. Lead/contact privacy operations have their own grant and association rules. See [submission erasure](SUBMISSIONS-ERASURE.md), [lead management](LEAD-MANAGEMENT.md) and [source-owned lead automation](WORKFLOW-LEADS.md). Safeguard CSV exports as personal data and follow the organization's reviewed policy for exported copies, backups and external systems. Automated retention is not implemented; do not invent a default deletion window or assume deleting a form archive erases records.

Before uninstalling after release approval, disable the worker on all nodes, review queued/in-flight work and privacy obligations, back up with an authorized retention plan and replace/remove Inqivo renderer placements or picker dependencies without affecting unrelated forms. Remove the Inqivo package before removing a shared Hub dependency; preserve Hub if other packages depend on it. No automatic destructive table cleanup or supported manual SQL purge is authorized. Verify dependent content and restart in staging, and retain only what the separately reviewed policy permits.

## Deployment verification

The existing browser workflow now exercises published **project-reference** Kestrel hosts on GitHub-hosted Linux and Windows for U17/U18, each with a new fixture SQLite database and private Data Protection directory. Linux runs the existing full feature journey suite plus restart smoke; Windows runs the dedicated restart smoke. The smoke creates and publishes an actual contact form, accepts a synthetic receipt, retains a second pre-restart public form and its protected native request inputs *only in memory*, stops the owned published process and starts a distinct process using the same app, URL, DB and key ring. It then submits/replays the old requests and checks two retained receipts (no duplicate), immutable publication, no-store, anonymous denial and served manifest/bundle/CSS.

Review the four job results and `summary/inqivo-deployment-results.json` from the same commit. Fixture keys, DB and credential file must stay outside the uploaded evidence. The existing [migration matrix](RELEASE-READINESS.md#inq-09b--multi-node-host-validation) covers SQLite/SQL Server and two independent processes; it is a separate check.

The separate [INQ-09E.2 internal packaged-host matrix](INTERNAL-PACKAGE.md) rehearses
schema and synthetic row preservation across restart, uninstall, reinstall and database
backup/restore into a fresh destination, on SQLite and an owned SQL Server 2022 container.
Review current CI; this does not verify a production backup, restored protected form token,
IIS or a real multi-node deployment.

### Manual acceptance record (still required)

In an isolated production-like environment, record commit/build, channel, operating system, hosting model/runtime, database provider, date and operator. Use synthetic data. Each item is pass/fail/not run with evidence; no green inference from CI.

- [ ] Actual Windows/IIS site (correct application pool identity/runtime and hosting module), Linux service/container, and supported database provider; fresh boot, repeat boot and planned upgrade.
- [ ] Actual TLS/forwarding/proxy/cache/request-limit configuration: native form GET/POST across proxy, malformed/cross-origin/oversized request rejection, no-store/cache bypass and no sensitive log values.
- [ ] Actual multiple nodes with shared supported DB and protected shared key ring: alternate GET/POST across nodes, same-context replay, bounded workflow lease recovery, no duplicate reserved delivery, erasure before/after reservation using test-only transport or fixture. No live external recipients/endpoints. If a synthetic transport is unavailable, record that part as not run; do not enable actual delivery to force a pass.
- [ ] Backup/restore and rollback rehearsal, including key recovery, kept-disabled workers and external-outcome reconciliation; review manual privacy and uninstall procedure.
- [ ] Consumer NuGet clean-install evidence after approved packaging/distribution decision, including dependencies, no Node and static/Razor assets. Review separate accessibility and commercial gates.

The automatic smoke is real published HTTP and process-restart evidence, not IIS, actual load-balanced/proxy/TLS validation, SQL Server browser validation, packaged NuGet installation, live delivery or production authorization.
