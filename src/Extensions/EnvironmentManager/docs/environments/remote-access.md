# Remote access

Peers communicate over the Environment Manager **remote protocol**:

```text
/umbraco/umbfy/environment-manager/v1/*
```

Authenticated with header:

```text
X-UMBFY-EM-ApiKey: <key>
```

## Protocol surface (high level)

| Area | Purpose |
| --- | --- |
| Identity / health / capabilities | Read-only discovery |
| Snapshot / compare support | Capture and analysis payloads |
| Mutation endpoints | Only via controlled execution path after approval |
| Live-validation proofs | Disposable validation hosts (disabled by default) |

Protocol version: **1**.

## TLS & SSRF

- HTTPS required except localhost when `AllowHttpForLocalhost` is true
- URL-embedded credentials blocked
- Link-local / metadata hosts blocked
- Private ranges blocked unless `AllowPrivateNetworkEndpoints=true`
- DNS-resolved private/metadata addresses validated
- Same-host redirect controls apply on outbound clients

## Multi-node peers

Approved plans target the **logical environment once**. Distributed locks with fencing tokens ensure only one coordinator mutates. See [load-balancing](load-balancing.md).
