# First-time setup

Three steps, all from the backoffice. Open **Environment Manager → Setup** and the wizard walks
them in order; each step performs the work inline and derives its own completion from server
state, so there is nothing to tick off by hand.

## 1. Name this environment

Set the **identity** and **environment type**. Peers recognise this installation by identity — it
is never guessed from the URL — and licensing counts logical environments by it, so keep it stable
and use one identity per environment. Saving also registers this installation in the registry so
it can be a promotion source or target.

Keys pinned in `appsettings.json` show as read-only with their source named.

## 2. Connect another environment — one paste

Pairing replaces copying a base URL, an identity, and an API key between two sites.

**On the environment you want to compare with or deploy to** (for example Production or Staging):

1. Settings → **Share this environment**.
2. Check the base URL peers will call, choose whether the other site may only compare or also deploy here, then
   **Generate code**.
3. Copy the code. It is valid for 60 minutes by default and carries this site's inbound key, so
   treat it like a password — send it over a channel you trust.

**On the environment that manages promotions:**

1. Environments → **Connect environment** (or Settings → **Paste a pairing code**).
2. Paste the code, optionally rename it, and tick the promotion routes you want created.
3. **Connect**. The peer is registered and the connection is probed immediately, so you see
   identity, protocol compatibility, and health straight away.

Notes:

- An existing registration for the same identity is **updated**, not duplicated.
- Sharing again reuses this site's existing inbound key, so environments already paired keep
  working. Use **Replace compare key** or **Replace deploy key** when a key may have leaked — that does invalidate the old one.
- The endpoint policy still applies: plain HTTP off-localhost is refused, and private-range peers
  need **Allow private-network endpoints** (Settings → Transport and safety).
- **Enter details manually** is still available for an environment that cannot issue a code.

## 3. Check readiness

The wizard's last step lists everything that would block compare → plan → promote, with the fix
next to each finding and a link to the screen that applies it. It is also available any time from
Settings → Readiness, on the Overview banner, and via `GET …/umbfy/environment-manager/setup/readiness`.

Checks cover: package enabled, identity and type, inbound access key, local registration,
peer connectivity, peer transport (HTTPS), promotion routes, baseline snapshot, cluster topology
confidence, licence state, and development-only switches left enabled.

## Optional next steps

- Capture a **baseline snapshot** so drift detection has something to compare against.
- Activate a licence if you need paid capabilities ([license activation](license-activation.md)).

## Load-balanced environments

Keep one identity across all nodes of the same environment, give each node a distinct
`NodeInstanceIdentity` where the platform does not supply one (Azure `WEBSITE_INSTANCE_ID` is
auto-detected), and make sure every node shares SQL and Data Protection keys. Readiness reports
topology confidence, and promotion stays blocked on partial confidence unless you explicitly
turn that guard off.
