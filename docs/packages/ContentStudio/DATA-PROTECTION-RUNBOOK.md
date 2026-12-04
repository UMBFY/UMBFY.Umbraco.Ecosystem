# Content Studio — Data Protection key ring runbook

Applies to Content Studio **0.3.4+** (M3.2.2B, OD-04 Accepted 2026-12-04). Audience: whoever hosts the Umbraco site.

Content Studio stores AI provider credentials (API keys, bearer tokens) as ASP.NET Core Data Protection ciphertext in
the `umbfyContentStudioAiCredential` table. The ciphertext can only be read with the **key ring** that produced it.
If the key ring is lost, not shared between servers, or differs after a redeploy, stored credentials become unreadable.
Content Studio then **fails closed**: the connection shows `UnavailableCredentialUnreadable` and nothing is sent. It never
falls back to another provider or to plaintext.

## What Content Studio checks

| Check | Where | Result when it fails |
| --- | --- | --- |
| Operator attestation `UMBFY:ContentStudio:Ai:DurableKeyRingAttested = true` | Every credential write or read | `NotAttested`: credentials cannot be stored or used |
| Key-ring canary: a random value protected on first use and stored in `umbfyContentStudioAiKeyRingCanary`, then decrypted and compared | Every credential write or read (healthy result cached 60 s per node) | `CanaryUnreadable`: this node cannot read data written by the key ring in use when the canary was created |
| Per-credential decrypt (purpose `UMBFY.Umbraco.ContentStudio.ProviderCredential.v1`, sub-purpose = credential id) | When a provider call needs the credential | Connection marked `UnavailableCredentialUnreadable`, audited |

The current state is returned by `GET /umbraco/management/api/v1/umbfy/content-studio/ai/connections/key-ring`
(Settings section access). Connections that need no secret (`None`, `TrustedLocalEndpoint`) do not need the key ring.

**Only set the attestation after the key ring meets every requirement below on every node.** Content Studio cannot fully
detect a non-durable key ring: the canary only proves that this node can read what was written earlier.

## Requirements

1. **Durable storage.** Keys survive restarts, app-pool recycles, slot swaps, container replacement and redeploys.
2. **Shared by every node.** All servers that run the site (including staging slots that share the database) read the
   same key ring.
3. **Same application name** on every node, set explicitly. Content Studio uses
   `UMBFY:ContentStudio:Ai:ApplicationName` (optional) only to label key-ring fingerprints in audit rows; it does not
   change Data Protection isolation, so set the name in Data Protection itself.
4. **Protected at rest**, ideally with a key-encryption key held outside the database (certificate, Azure Key Vault,
   DPAPI-NG). Keep the key ring **separate from database backups**: a leaked backup should not include the keys that
   decrypt it.
5. **Backed up separately** with the same retention as the database. Restoring a database without its key ring makes
   every stored credential unreadable (administrators must re-enter them).

## Configuring Data Protection

Configure Data Protection in the site's `Program.cs` before `CreateUmbracoBuilder()`. The calls below are standard
ASP.NET Core APIs; choose one storage option. Use your own application name and paths.

```csharp
builder.Services.AddDataProtection()
    .SetApplicationName("contoso-website")
    .PersistKeysToFileSystem(new DirectoryInfo(@"\\fileserver\keys\contoso-website"))
    .ProtectKeysWithCertificate(certificate);
```

```json
{
  "UMBFY": {
    "ContentStudio": {
      "Ai": {
        "DurableKeyRingAttested": true,
        "ApplicationName": "contoso-website",
        "AllowedOutboundHosts": [ "api.provider.example" ]
      }
    }
  }
}
```

### IIS (single server)

- Without explicit configuration, keys may be kept in the app-pool user profile or registry. That survives restarts only
  when **Load User Profile** is enabled on the application pool and the identity does not change.
- Recommended: `PersistKeysToFileSystem` to a folder outside the site root that the app-pool identity can write, plus
  `ProtectKeysWithDpapi()` (machine-bound) or `ProtectKeysWithCertificate(...)` (portable to a rebuilt server).
- Back the folder up. Rebuilding the server without the folder (and certificate) loses every stored credential.

### IIS web farm / multiple VMs

- Use a shared location every node can reach (UNC share, database via `PersistKeysToDbContext`, or Azure Blob) and
  `ProtectKeysWithCertificate` with the same certificate on every node. DPAPI machine keys are **not** shareable.
- Set the same `SetApplicationName` on every node.

### Azure App Service

- The platform key ring is shared by instances of one app, but it is **not** shared with other apps, and slot swaps or
  moving to another app can change it. Do not rely on it for credentials.
- Recommended: `PersistKeysToAzureBlobStorage(...)` with `ProtectKeysWithAzureKeyVault(...)` (packages
  `Azure.Extensions.AspNetCore.DataProtection.Blobs` and `Azure.Extensions.AspNetCore.DataProtection.Keys`), using a
  managed identity. Give staging and production **separate** blobs and keys unless they deliberately share a database.

### Containers (Docker, Kubernetes, Azure Container Apps)

- The default container location (the user profile inside the container) is lost when the container is replaced.
  **Never attest a container deployment that uses defaults.**
- Mount a persistent volume and `PersistKeysToFileSystem` onto it, or use Azure Blob + Key Vault, Redis
  (`PersistKeysToStackExchangeRedis`) or a database-backed store. Protect keys with a certificate or Key Vault.
- Every replica must mount or reach the same store and use the same application name.

### Multi-node / load-balanced Umbraco

- All nodes (scheduling publisher and subscribers) need the same key ring and application name, because any node may
  serve the backoffice request that writes or reads a credential.
- Roll out key-ring changes to every node **before** setting the attestation, then recycle all nodes.
- After the first credential is stored, check the key-ring endpoint on each node (or test a connection through each
  node). A node that reports `CanaryUnreadable` is not sharing the key ring.

## Operations

| Situation | What to do |
| --- | --- |
| Key ring lost or replaced | Expect `CanaryUnreadable` and `UnavailableCredentialUnreadable`. Restore the key ring if possible. Otherwise delete the canary row (`DELETE FROM umbfyContentStudioAiKeyRingCanary`) so a new one is written, then replace every credential. Replacing a credential invalidates its consent, which must be recorded again. |
| Database restored into another environment | Credentials from the source environment are unreadable unless that environment's key ring is also present. This is intended. Re-enter credentials for the new environment. |
| Key rotation | Normal Data Protection rotation is transparent: old keys stay in the ring and can still decrypt. Do not delete expired keys while credentials protected by them are still stored. Replacing a credential re-protects it with the current key. |
| Revoking a leaked provider key | Revoke it at the provider first, then replace the credential in Content Studio. Rotating the Data Protection key ring alone does not revoke anything at the provider. |
| Disabling the feature | Set `DurableKeyRingAttested` to `false`. Stored ciphertext stays untouched; credential use is refused until it is set back. |

## What never happens

- Content Studio never returns a credential, ciphertext or derived value from any API, log or export.
- Audit rows record the action, actor, connection and a short key-ring fingerprint (16 hex characters derived from the
  key id), never the secret.
- Failure messages name the condition, not the secret or the payload.
