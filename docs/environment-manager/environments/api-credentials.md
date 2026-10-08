# API credentials

Environment API credentials authenticate protocol calls between Umbraco peers. They are **not** commercial licenses.

## Types

| Kind | Direction | Storage |
| --- | --- | --- |
| Inbound (`RemoteApiKey` / generated local) | Others → this site | Configuration or credentials table (DataProtection) |
| Outbound (per registration) | This site → peer | DataProtection-protected credential rows |

## Rotate

1. Environments → select peer → Credentials → **Rotate**.
2. Copy the one-time plaintext secret immediately — it is not shown again.
3. Update the peer's inbound configuration or regenerate inbound on the peer and update this outbound secret.

## Revoke

Revoke invalidates the stored outbound secret metadata. Connection tests fail until a new secret is issued.

## Generate local inbound

Settings → generate local inbound credential. Distribute to managing peers that register this environment.

## Audit

Credential rotate/revoke events are audited. Secrets never appear in dashboard or audit payloads.
