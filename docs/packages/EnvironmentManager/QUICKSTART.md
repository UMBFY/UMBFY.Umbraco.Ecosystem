# UMBFY Environment Manager — quick start

Compare Umbraco **schema** between environments, plan a promotion, have it approved, execute it, and verify the
result afterwards. Document types, element types, data types, templates, dictionary items and languages.

> **Release candidate (`1.0.0-rc.1`).** Not published to nuget.org and not claiming Marketplace approval or cloud
> certification. It mutates schema on real environments: try it between Local and Dev before you point it at
> anything that matters.

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.EnvironmentManager` |
| Umbraco | 17.x and 18.x (`[17.0.0,19.0.0)`) |
| Backoffice | its own **Environment Manager** section |

### What it deliberately does not do

Content and media sync, application or NuGet deployment, and database backup/restore are all **out of scope**. It
moves schema only.

## 1. Install on every environment

```bash
dotnet add package UMBFY.Umbraco.EnvironmentManager --version 1.0.0-rc.1
```

Install it on **both** ends of any promotion — the source and the destination. Restart so migrations run.

## 2. Configure each environment

Each site needs its own identity, and the environments that will *receive* a promotion need an inbound API key:

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "Enabled": true,
      "LocalIdentity": "ENV-LOCAL-001",
      "LocalEnvironmentType": "Local",
      "RemoteApiKey": "<user secrets or environment variable>",
      "AllowHttpForLocalhost": true,
      "ConnectionTimeoutSeconds": 15
    }
  }
}
```

- `LocalIdentity` must be **unique per logical environment** — it is also what licences are counted by.
- `LocalEnvironmentType` is `Local`, `Development`, `Staging` or `Production`.
- `RemoteApiKey` is the key *this* site accepts from peers. **Never commit it** — user secrets, environment variables
  or your host's secret store.
- `AllowHttpForLocalhost` is for local development only. Peers otherwise require HTTPS.

## 3. Register your environments

**Environment Manager → Environments → Add**, then **Test connection** for each peer. A setup wizard walks you
through it the first time. Nothing can be promoted until connectivity is proven.

## 4. The promotion flow

Mutation is **deny-by-default**: the only way schema changes is through this sequence, and every step is recorded.

1. **Compare** — snapshot both environments and see the differences.
2. **Plan** — build an immutable promotion plan from the differences you select.
3. **Approve** — the plan is approved; its fingerprint is bound, so an altered plan cannot be executed.
4. **Execute** — apply it to the destination.
5. **Verify** — independently re-read the destination and confirm it matches what was planned.
6. **Recover** — if something went wrong, assess and execute recovery for supported managed schema.

**Deployments** shows history with full paging, filters and live progress for anything still running.

## 5. Two different credentials — do not mix them up

| Credential | What it is for |
| --- | --- |
| **Signed licence** (or a Hub-reported licence) | Which *product features* you may use |
| **Environment API key** | Authenticating Environment Manager calls *between your Umbraco sites* |

Activating a licence does not grant remote access. Rotating an API key does not change your entitlements.

## 6. Editions

| Edition | Includes |
| --- | --- |
| **Free** | Dashboard, connection diagnostics, snapshots, compare, basic drift — **no Hub or licence required** |
| **Professional** | + promotion plan/execute, bootstrap, verification, recovery, multi-environment, advanced approvals |
| **Agency** | + advanced governance |
| **Enterprise** | + enterprise integration hooks |

On a development host (`localhost`, `*.localhost`, `*.local`, `*.test`) every feature works without a licence, as long as
the target is on a development host too. Deploying, setting up or recovering any other target (staging included) needs a
licence on the site you start it from.

To activate: **Environment Manager → Settings**, as a backoffice **administrator**, paste the signed licence envelope
JSON. Once activated it keeps working **offline until it expires**. A Hub outage never grants paid access, and
clearing the licence returns the site to Free.

Licences count **logical environments** (`LocalIdentity`), not nodes — a load-balanced site with four servers is one
environment, not four.

## Common problems

| Symptom | Cause |
| --- | --- |
| "Unknown license signing key id" on Production | The repository *test* key is never trusted in Production. Use a real signed licence. |
| Test connection fails | Wrong `RemoteApiKey` on the destination, HTTP without `AllowHttpForLocalhost`, or the peer is unreachable. |
| A paid action is refused | Free edition, no usable licence, or a target that is not on localhost or `*.test`. Check **Settings** / `GET …/licensing/status`. |
| Plan will not execute | It needs approval, and the fingerprint must still match. Re-plan if the schema moved underneath it. |

## Next

- Package reference: [`src/Extensions/EnvironmentManager/README.md`](../../../src/Extensions/EnvironmentManager/README.md)
- API reference: [`docs/environment-manager/api-reference.md`](../../environment-manager/api-reference.md)
- Licensing and site counting: [`docs/licensing`](../../../src/Extensions/EnvironmentManager/docs/licensing)
