# EM-UI-03 — Modal inventory

Uses `@umbraco-cms/backoffice/modal` (`UmbModalToken`, `UmbModalBaseElement`, `umbOpenModal`) — same pattern as Content Guard.

| Alias | Type | Purpose | Status |
| --- | --- | --- | --- |
| `UMBFY.EnvironmentManager.Modal.EnvironmentForm` | sidebar medium | Add / edit environment, optional connection test after save | **Implemented** |
| `UMBFY.EnvironmentManager.Modal.Settings` | sidebar large | Quick settings + first-time help links | **Implemented** |
| Environment details | — | Still page panels (snapshots/drift/diagnostics) | Partial — page workspace |
| Deployment / verification / recovery detail | — | Activity inline transfer progress + Sync & Deploy | Partial |
| Confirmation dialogs | — | Browser `confirm` retained for delete/revoke where present | Deferred native confirm |

### Behaviour

- Closing operation details does not cancel server-side deployments  
- Credentials are password inputs; not written to `localStorage`  
- Modal cancel rejects without saving; successful save refreshes the parent list  

### Follow-ups

Extract snapshot/diagnostics/credentials into dedicated sidebar modals using the same token pattern.
