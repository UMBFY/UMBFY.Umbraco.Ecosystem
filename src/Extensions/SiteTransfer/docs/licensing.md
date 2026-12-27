# Licensing

Package: `UMBFY.Umbraco.SiteTransfer`  
Policy version: `env-manager-entitlements-v1`

## Principles

1. **Free capabilities work without Hub.**
2. **Paid capabilities require a valid RS256 signed license** (or usable Hub-reported license with mapped edition).
3. **Hub unavailable never grants paid access.**
4. **Previously activated valid signed licenses work offline until expiry.**
5. **License credentials ≠ Environment API credentials.**
6. **Development hosts** (`localhost`, `*.localhost`, `*.local`, `*.test`) **need no licence** while the target is one too.
   Deploying, bootstrapping or recovering any other target needs a licence.
7. **Site counting uses logical environments**, not application nodes.

## Entitlement matrix

See [commercial editions](marketplace/commercial-editions.md) and `SiteTransferEntitlementPolicy`.

### Capability keys

| Key | Edition floor |
| --- | --- |
| `EnvironmentManager.Dashboard` | Free |
| `EnvironmentManager.ConnectionDiagnostics` | Free |
| `EnvironmentManager.Snapshots` | Free |
| `EnvironmentManager.Compare` | Free |
| `EnvironmentManager.Drift.Basic` | Free |
| `Promotion.Plan.Create` | Professional |
| `Promotion.Execute` | Professional |
| `Bootstrap.Execute` | Professional |
| `Verification.Execute` | Professional |
| `Recovery.Execute` | Professional |
| `EnvironmentManager.MultiEnvironment` | Professional |
| `Approval.Advanced` | Professional |
| `Cluster.Advanced` | Professional |
| `Governance.Advanced` | Agency |
| `Enterprise.IntegrationHooks` | Enterprise |

### What a plan in the portal can include

UMBFY Admin offers the features in `SiteTransferFeatures`. The paid ones are the three that are refused without a licence:
`Promotion.Execute`, `Bootstrap.Execute` and `Recovery.Execute`. The other paid keys in the table are reserved: nothing
checks them, so a plan does not offer them.

A key issued in Admin grants exactly the features of its plan. In older licences the edition can add to the listed keys.

After changing the list, write the portal's copy again:

```bash
UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/SiteTransfer/tests/UMBFY.Umbraco.SiteTransfer.Tests --filter PortalCapabilityCatalog
```

### Signing key

A key is accepted only when the site trusts the public key it was signed with. The package ships no production key yet,
so a production site needs the public half of the platform's signing key. `KeyId` is the platform's
`Ecosystem:LicenceSigning:KeyId`:

```json
"UMBFY": { "SiteTransfer": { "LicenseSigningKeys": [
  { "KeyId": "<key id>", "PublicKeyPem": "-----BEGIN PUBLIC KEY-----\n…\n-----END PUBLIC KEY-----" }
] } }
```

### Domains

A key from Admin works only for the domains in it. It has to cover the site you work on **and** the site that changes:

- the domain, with or without `www.`;
- test sites one level below it: `staging.`, `uat.`, `test.`, `qa.`, `dev.`, `preview.` and similar;
- the staging or UAT hosts entered in Admin. Enter a cloud address such as `name.azurewebsites.net` there when an
  environment is registered with it;
- development sites (`localhost`, `*.test`), which need no licence. From there the key deploys only to its own domains.

A licence without domains, from before the portal, is for any site. A key for another site is ignored; the Hub's licence
then decides.

## Activation

See [license activation](getting-started/license-activation.md).

## Offline & site counting

- [OFFLINE-POLICY.md](licensing/OFFLINE-POLICY.md)
- [SITE-COUNTING.md](licensing/SITE-COUNTING.md)

## Scope model

Entitlements gate **product capabilities**, not Umbraco backoffice section visibility alone. APIs and services evaluate `IUmbfyEntitlementService` before paid operations. Wrong product id, expired signature, or unknown edition → Free / deny paid.
