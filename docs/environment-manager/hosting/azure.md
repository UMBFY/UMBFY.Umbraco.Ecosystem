# Azure

| Concern | Status |
| --- | --- |
| Connection / snapshot / promotion / recovery (protocol) | Architectural PASS |
| Multi-node | PARTIAL (architecture) |
| Live cloud proof | **NOT TESTED** (ENV-13) |

## Guidance

- Prefer Azure App Service (or equivalent) with **shared SQL** and shared Data Protection key ring
- Set distinct `NodeInstanceIdentity` per instance; `WEBSITE_INSTANCE_ID` is auto-detected when present
- Sticky sessions optional for backoffice UX; mutation coordination does not rely on sticky sessions
- `HostingProvider: Azure` is descriptive metadata only

Architecture compatibility ≠ certified production support on Azure.
