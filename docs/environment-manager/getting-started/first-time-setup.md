# First-time setup

Use the backoffice **Setup** wizard (ENV-12) or complete the steps manually.

## Wizard steps

```text
CurrentEnvironmentIdentified
RemoteAccessConfigured
RemoteRegistered
ConnectionTested
RoutesDefined
```

Resume from `completedSteps` — the wizard is stateful.

## Manual checklist

1. **Identify this environment** — set `LocalIdentity` and `LocalEnvironmentType`.
2. **Generate inbound credentials** — Settings → local inbound API key (one-time plaintext display).
3. **Configure outbound access** — on the managing site, register each peer with base URL + API key.
4. **Test connection** — verify identity, health, and capabilities.
5. **Define promotion routes** — allowed source → target paths (e.g. Staging → Production).
6. **Capture a baseline snapshot** (optional but recommended before drift checks).
7. **Activate a license** if you need paid capabilities ([license activation](license-activation.md)).

## Topology tip

For load-balanced Production, set distinct `NodeInstanceIdentity` per instance when available (Azure `WEBSITE_INSTANCE_ID` is auto-detected). Ensure all instances share SQL and Data Protection keys.
