# Production deployment — shared IIS (MyASP.NET) + Cloudflare

Deploys the three Ecosystem hosts to a shared Windows/IIS plan behind Cloudflare DNS:

| Host | Site hostname | IIS site root | Public |
| --- | --- | --- | --- |
| `UMBFY.Ecosystem.Api` | `api.umbfy.com` | its own sub site | Yes — Portal, Admin, customer installations and Stripe webhooks all call it |
| `UMBFY.Ecosystem.Portal` | `portal.umbfy.com` | its own sub site | Yes |
| `UMBFY.Ecosystem.Admin` | `ops.umbfy.com` | its own sub site | Yes, restrict by IP where the plan allows |

**Three IIS sites, one SQL Server database.** Only the API opens the database; Portal and Admin are
thin UI hosts that call the API over HTTPS. See `PRODUCTION-OPERATIONS.md` for the topology and
health-probe contract.

## Read this first: what shared hosting costs you

This plan works, and it is a reasonable place to validate on the real domains. Two limits are
structural, not configuration, and they matter for a billing system:

1. **App pool idle shutdown stops background work.** The API runs the commercial outbox processor and
   notification delivery as hosted services. When IIS idles or recycles the pool they stop until the
   next request. Trial-ending notices, dead-letter alerts and payment reconciliation silently stall.
   Mitigate with the plan's always-on setting if it has one, otherwise ping
   `https://api.umbfy.com/health/live` every five minutes from an external scheduler. Treat that as a
   workaround, not a fix.
2. **No point-in-time restore.** A shared SQL database typically has no PITR and no restore you
   control. Until the control plane moves to a VM or Azure SQL, take scheduled off-box exports —
   `BACKUP-RESTORE.md` — and verify a restore before onboarding paying customers.

Plan to move the control plane to a small VM or App Service + Azure SQL before real revenue runs
through it. The dev/staging environments you add later are the natural moment.

## 1. Sub sites, not domain pointers

This is the step that most often produces "it shows an error" on all three names at once.

- A **domain pointer** aliases a hostname to the *main* site root. Three pointers mean three
  hostnames serving one application — or the account's parking page.
- A **sub site** is a separate IIS application with its own folder, app pool and host binding. The
  three Ecosystem hosts are three different applications, so each needs its own sub site.

In the MyASP.NET control panel create three sub sites and bind one hostname to each. Confirm the
binding by hitting each hostname and checking you get three *different* responses.

## 2. Cloudflare

DNS: `*.umbfy.com` A record → the server IP, as you have it. Universal SSL covers the apex and one
level of wildcard, so `api`/`portal`/`ops` are covered.

- **SSL/TLS mode: Full (strict).** Install a **Cloudflare Origin Certificate** for `*.umbfy.com` and
  `umbfy.com` on the origin and bind it to all three sites. It is valid for 15 years and covers every
  subdomain at once, so you do not fight Let's Encrypt HTTP-01 through the proxy for each new host.
- Do **not** use Flexible. It terminates TLS at Cloudflare and talks plain HTTP to the origin, which
  makes the auth cookies' `Secure` flag a lie for the hop that matters.
- Cloudflare error codes map cleanly to origin problems: **525** = no TLS handshake for that
  hostname at the origin (usually a missing binding or no cert for that SNI name — see step 1),
  **526** = origin certificate not valid under Full (strict), **522/523** = origin not answering on
  that IP/port at all. A Cloudflare error page carries a Ray ID; an IIS or ASP.NET error page does
  not. That is the fastest way to tell which side is failing.
- Leave "Always Use HTTPS" on. Each host also enables HSTS and HTTPS redirection itself, and honours
  `X-Forwarded-Proto`, so the proxied scheme is handled correctly.

## 3. Database

One database for the whole platform. Take the connection string from the panel and append the
encryption settings the production validator requires:

```
Server=<panel host>,1433;Database=<panel db>;User Id=<panel user>;Password=<panel password>;Encrypt=True;TrustServerCertificate=True
```

`TrustServerCertificate=True` is needed because a shared SQL instance presents a certificate your
container does not trust; `Encrypt=False` or `Encrypt=Optional` is a fatal startup error in
Production. The database user must own its database (DDL rights) because migrations run at startup:
shared hosting gives you no way to run `dotnet ef database update` on the server, so set
`Ecosystem:Database:ApplyMigrationsOnStartup` to `true` on this host. The repository default is
`false`, which is correct for pipeline-driven deploys where exactly one job migrates — leave it that
way when you move to a platform with a deploy pipeline and more than one instance.

## 4. Publish and upload

```bash
./scripts/Publish-EcosystemHosts.ps1
```

Produces `artifacts/publish/{api,portal,admin}`, each a framework-dependent publish with the
`web.config` IIS needs, `ASPNETCORE_ENVIRONMENT=Production` baked in, and development-only
configuration stripped. Upload each folder's contents to the matching sub site root over FTP or Web
Deploy.

### Or let CI do it

`.github/workflows/deploy-ecosystem.yml` (**Deploy Ecosystem (IIS)**, manual `workflow_dispatch`)
publishes and syncs all three over Web Deploy from the self-hosted Windows runner. It deploys the
API first and waits for `/health/ready` before Portal and Admin, because the API owns the database
and runs migrations at startup.

The job runs in the `ECO_Test` environment, so its secrets may live there or on the repository —
environment secrets win where both exist. The name must match exactly: point the workflow at an
environment that does not exist and GitHub creates an empty one and the job sees only repository
secrets.

| Secret | Value |
| --- | --- |
| `MSDEPLOY_URL` | `https://<server>:8172/msdeploy.axd` — any `site=` is replaced per host |
| `MSDEPLOY_USERNAME` / `MSDEPLOY_PASSWORD` | the panel's Web Deploy credentials |
| `MSDEPLOY_SITE_API` / `_PORTAL` / `_ADMIN` | the three IIS site names |

Repository variables `ECOSYSTEM_API_URL`, `ECOSYSTEM_PORTAL_URL`, `ECOSYSTEM_ADMIN_URL` (origins, no
trailing slash) enable the health gate; without them the sync still runs and the check is skipped
with a warning. Clear the `wait_for_health` input to skip the gate while the hosts are not yet
reachable over HTTPS — until the origin certificate of step 2 exists, Cloudflare answers 525 and the
gate would fail a sync that actually succeeded.

### ERROR_USER_NOT_AUTHORIZED_FOR_CONTENTPATH

The Web Management Service authorizes a request by the `site=` query value on the endpoint, not by
the destination content path. One endpoint with a fixed `site=` therefore refuses the other two
hosts, and the message names authorization, so it reads like a bad password and is not one.
`Invoke-IisDeploy.ps1` rewrites `site=` to the site it is deploying, which covers the usual case of
one Web Deploy account delegated to all three sites.

If the panel instead issues **one account per site** — common on shared plans, where each site has
its own publish profile — the shared account is genuinely not authorized for the other two, and no
rewrite fixes that. Add whichever of these exist; each falls back to the shared secret:

| Secret | Overrides |
| --- | --- |
| `MSDEPLOY_URL_API` / `_PORTAL` / `_ADMIN` | `MSDEPLOY_URL` |
| `MSDEPLOY_USERNAME_API` / `_PORTAL` / `_ADMIN` | `MSDEPLOY_USERNAME` |
| `MSDEPLOY_PASSWORD_API` / `_PORTAL` / `_ADMIN` | `MSDEPLOY_PASSWORD` |

A failed sync leaves `app_offline.htm` in that site's root and the site serves 503 until it is
deleted. That is deliberate — a half-synced host should not come back on its own — but it is manual.

The `aspnetcore_environment` input stamps `ASPNETCORE_ENVIRONMENT` into each published `web.config`,
so the Staging workaround below needs no separate publish path. It does **not** create
`appsettings.Staging.json` on the server — that file holds secrets, is excluded from every sync, and
is yours to put there once.

**Never upload `App_Data`.** It holds the data-protection key ring and support attachments. Deleting
it logs every signed-in user out; leaking it lets someone forge auth cookies. Back it up separately
and exclude it from every redeploy. The app pool identity needs write access to it.

## 5. Configuration and secrets

Shared IIS has no secret store, so production values live in each site's `appsettings.Production.json`
on the server. Edit them in place after upload; the copies in the repository hold empty placeholders
and must stay that way.

**API** — every one of these is a fatal startup error in Production if missing or wrong:

| Key | Value |
| --- | --- |
| `ConnectionStrings:Default` | from step 3 |
| `Ecosystem:Portal:JwtSigningKey` | ≥32 random chars, distinct per host role |
| `Ecosystem:Admin:JwtSigningKey` | ≥32 random chars, different from the portal key |
| `Ecosystem:Commerce:Provider` | `Stripe` — `Test` is rejected outright in Production |
| `Ecosystem:Commerce:StripeSecretKey` | **live** key; `sk_test_*` is rejected in Production |
| `Ecosystem:Commerce:StripeWebhookSecret` | from the Stripe webhook pointed at `https://api.umbfy.com` |
| `Ecosystem:Email:Provider` | `Smtp` plus the `Smtp*` settings, or another configured provider |
| `Ecosystem:Hosting:PublicApiOrigin` / `PublicPortalOrigin` | the HTTPS origins |

Demo seeds (`Ecosystem:Portal:EnableDemoSeed`, `Ecosystem:Admin:EnableDemoOperatorSeed`,
`Ecosystem:Commerce:EnableDemoCatalogSeed`) must all be `false`.

Generate the signing keys and the release publish token off-box, for example:

```bash
openssl rand -base64 48
```

**Portal and Admin** need only `UMBFY:Portal:ApiBaseUrl` / `UMBFY:Admin:ApiBaseUrl` set to
`https://api.umbfy.com/`. A localhost value throws at startup in Production.

### If you do not have live Stripe keys yet

`Ecosystem:Commerce:Provider=Test` is a hard refusal in Production, and the only other implemented
provider is Stripe — so the API will not start. Until Stripe is activated, run the box as
`ASPNETCORE_ENVIRONMENT=Staging`: change it in each site's `web.config`, **and on each of the three
sites copy `appsettings.Production.json` to `appsettings.Staging.json`**. The environment name picks
the file, so without that copy the hosts fall back to `appsettings.json` — which means the API runs
on SQLite and Portal and Admin point at `localhost`. Staging still requires both JWT signing keys,
and still gives you secure cookies, HSTS, HTTPS redirection and production rate limits; it turns the
commerce and email gates into warnings rather than refusals.

Once the live Stripe keys exist, set them in `appsettings.Production.json`, flip all three
`web.config` files back to `Production`, and delete the `appsettings.Staging.json` copies.

## 6. First operator

A fresh production database has no operator, and the demo operator seeder never runs outside
Development. To get into the Admin portal, set on the API once:

```json
"Ecosystem": {
  "Admin": {
    "BootstrapOperatorEmail": "you@umbfy.com",
    "BootstrapOperatorPassword": "<16+ chars, generated>",
    "BootstrapOperatorDisplayName": "UMBFY Operations"
  }
}
```

On the next start the API provisions that account as an active `SuperAdmin`, but **only while the
operator table is empty** — it will never overwrite or add once any operator exists. Sign in at
`https://ops.umbfy.com`, change the password, then clear all three values and redeploy so the
password is not left sitting in a file on a shared host.

## 7. Verify

```bash
curl -fsS https://api.umbfy.com/health/live
curl -fsS https://api.umbfy.com/health/ready
curl -fsS https://portal.umbfy.com/health/ready
curl -fsS https://ops.umbfy.com/health/ready
```

`/health/ready` on the API covers database connectivity, pending migrations and outbox access.
Portal and Admin report ready only when they can reach the API, so a 503 there with a healthy API
means `ApiBaseUrl` is wrong. `scripts/ecosystem-smoke-health.sh` runs the same checks.

Then sign in to the portal and the ops portal, and confirm a customer installation can activate
against `https://api.umbfy.com`.

## Diagnosing a failing host

Work from the outside in.

1. **Is it Cloudflare or the origin?** A Ray ID means Cloudflare — use the code mapping in step 2.
   No Ray ID means the request reached IIS.
2. **HTTP 500.30 is an in-process start failure** — on this stack it is nearly always a production
   startup validator refusing to boot. Set `stdoutLogEnabled="true"` in that site's `web.config`,
   recycle, reproduce, and read `logs/stdout*`: the validator names the exact key it rejected. Turn
   it back off afterwards — the log is world-readable on a shared host.
3. **All three hostnames behaving identically** points at step 1 (pointers instead of sub sites)
   rather than at the applications.
4. **Signed-in users dropped after a recycle** means the key ring is not persisting: check
   `DataProtectionKeysPath` and the app pool identity's write access to `App_Data/keys`.
5. **HTTP 400 with no detail** on a correct URL is usually `AllowedHosts` not matching the hostname
   the request arrived with.
