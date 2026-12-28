# Data Protection Setup Assistant (M3.10.6)

Surface: **Settings → Security and Consent** (`umbfy-content-studio-data-protection-readiness`).

## States

| State | Meaning | Credential ops |
| --- | --- | --- |
| `NotAttested` | Durable key ring not yet attested by the operator | Blocked |
| `Healthy` | Attested and canary round-trip succeeded on this node | Allowed |
| `CanaryUnreadable` | This node cannot decrypt the canary written by the current key ring | Blocked |
| `Unavailable` | Health could not be established | Blocked |

The assistant distinguishes:

1. **Configured persistent storage** (Data Protection persist + protect keys).
2. **Deployment attestation** (`DurableKeyRingAttested=true` — operator-owned; never a UI checkbox).
3. **Successful canary verification** on this node.

## Platform guidance (copyable)

Local Windows, Windows IIS, shared hosting, Linux, Docker, Azure and multi-node sections are available in the UI. Full operational detail remains in `DATA-PROTECTION-RUNBOOK.md`.

## Guardrails

- Never expose cryptographic keys, credentials or secrets.
- Never automatically attest durability.
- Never recommend deleting keys or the canary as routine repair.
- Restart the site after configuration, then re-check the key-ring endpoint / Settings → Security state.
- UMBFY validation hosts may already configure Data Protection; standalone Umbraco sites usually need `Program.cs` configuration before attestation.
