# API credentials

Environment API credentials authenticate protocol calls between Umbraco peers. They are **not** commercial licenses.

## Types

| Kind | Direction | Storage |
| --- | --- | --- |
| Inbound compare key | Others read this site | Credentials table (DataProtection) |
| Inbound deploy key (generated, or `RemoteApiKey`) | Others read this site, and change it while **Accept deployments** is on | Credentials table (DataProtection) or configuration |
| Outbound (per registration) | This site → peer | DataProtection-protected credential rows |

## Rotate

1. Environments → select peer → Credentials → **Rotate**.
2. Copy the one-time plaintext secret immediately — it is not shown again.
3. Update the peer's inbound configuration or regenerate inbound on the peer and update this outbound secret.

## Revoke

Revoke invalidates the stored outbound secret metadata. Connection tests fail until a new secret is issued.

## Generate local inbound

Settings → **Create compare key** or **Create deploy key**. A connection code creates the key it needs, so this is only
for sites that are connected by hand. Replacing a key disconnects every site that uses the old one.

## Audit

Credential rotate/revoke events are audited. Secrets never appear in dashboard or audit payloads.
