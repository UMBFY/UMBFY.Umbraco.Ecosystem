# Environment registration

Register each peer Umbraco installation you will compare or promote against.

## Concepts

| Concept | Meaning |
| --- | --- |
| Registration id | Stable GUID in the local registry |
| Endpoint URL | Mutable connection reference — never identity |
| Remote logical identity | Peer's `LocalIdentity` — used for mismatch detection |
| Environment type | Explicit (`Production` triggers stronger safeguards) |

## Create a registration

1. Environments → Add.
2. Enter display name, base URL, environment type.
3. Provide the peer's inbound API key (stored via DataProtection — never plaintext columns).
4. Save, then **Test connection**.

## Connection outcomes

| Status | Meaning |
| --- | --- |
| Connected / Healthy | Identity and health OK |
| Unauthorized | API key rejected |
| IdentityMismatch | Remote identity ≠ expected |
| Incompatible | Protocol / capability mismatch |
| Unreachable / Timeout | Network or TLS failure |

## Update & delete

URLs and credentials can rotate without changing the registration GUID. Deleting a registration does not mutate the remote site.
