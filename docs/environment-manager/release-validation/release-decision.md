# Release decision (draft — update after live run)

## Decision: CONDITIONAL

### Justification

ENV-00–ENV-14 capabilities are present and disposable live proofs for ENV-02–13 plus licensing/mutation coverage are automated. Remaining gaps (fresh dual-host bootstrap execute against a truly empty third host, dual-process SQL Server cluster, cloud hosting, live scale) prevent unconditional GO.

### Approved support scope (if shipping under CONDITIONAL)

- Umbraco 17.x / 18.x
- Schema artifacts listed in mutation-coverage.md
- Single-node and fencing-aware multi-node readiness semantics
- Free + signed commercial licenses (offline signed envelope)
- Disposable / self-hosted Docker-like topologies validated locally

### Explicitly excluded from certified claims

- Azure / AWS / GCP / IIS ARR / NGINX / Kubernetes live certification
- Content/media sync
- uSync parity
- 5000-artifact live performance SLAs

### Release blockers for unconditional GO

1. Fresh empty-target bootstrap execute PASS on an Umbraco host **without Clean starter kit** (or equivalent near-zero managed schema)
2. Dual-process shared SQL Server cluster promotion PASS (or documented SQL Server staging substitute)
3. Live Channel 17 disposable proof PASS (if claiming equal U17 live certification)
4. Live 1000+ artifact performance measurements (optional for GO if explicitly excluded from SLA)

### Recommended next action

Complete the three blockers above on disposable infrastructure, then re-evaluate for GO. Do not publish NuGet/Marketplace without authorization.
