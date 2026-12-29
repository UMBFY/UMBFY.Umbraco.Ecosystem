# INQ-01C — Opt-in validation host and browser smoke checks

Inqivo stays non-packable. The existing validation host includes Inqivo only when built with `-p:IncludeInqivoPreview=true`. Normal host publishes, output directories and the ordinary channel lock files remain unchanged; the opted-in Web project has isolated bin/obj directories. The preview host uses `packages.inqivo.17.lock.json` / `packages.inqivo.18.lock.json`; the workflow uploads the exact NuGet-generated, non-RID locks for review and commit. No new persisted permission, production grant, licence or product data migration.

## Run locally

From a checkout with the pinned SDK, Node 24 and PowerShell 7.2+:

```powershell
npm ci
npm run build
./scripts/ci/Invoke-InqivoBrowserValidation.ps1 -Channel 17 -EvidenceDirectory ./artifacts/inqivo-browser/u17
./scripts/ci/Invoke-InqivoBrowserValidation.ps1 -Channel 18 -EvidenceDirectory ./artifacts/inqivo-browser/u18
```

For interactive local development, build/run the validation host with `-p:UmbracoChannel=17` or `18` and `-p:IncludeInqivoPreview=true`. On your own development database, manually grant the `umbfyInqivo` section to the intended group; normal package startup changes no user group.

## Evidence and security

The disposable script publishes a fresh loopback SQLite host, creates two synthetic non-admin users with identical groups' content/Hub access except for the native Inqivo section, checks the fixture, and generates random passwords in process memory. No password or token goes into the seed manifest. No login screenshots, traces, video or credential files enter the artifact. The owned host stops in a finally block; existing CI redaction is applied to text evidence.

The Playwright suite proves the published manifest/bundle is served, an anonymous management request returns 401, a permitted non-admin user returns 200 with only package metadata/no-cache, a Hub-only non-admin user returns 403, and Hub Overview navigation, refresh, old native address redirection, reload and forbidden deep links behave as expected. Screenshots are captured after successful checks, not synthesized, and artifacts are kept per channel with host logs and test results.

A green workflow does **not** prove SQL Server migrations, packaged NuGet installation, or product forms/workflows/leads; those gates remain open. The preview is still foundation-only and uses no connected portal.
