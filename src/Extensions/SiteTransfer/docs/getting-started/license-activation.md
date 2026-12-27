# License activation

## When you need a license

| Need | License |
| --- | --- |
| Dashboard, diagnostics, snapshots, compare, basic drift | Free — no activation |
| Push and pull, set up an empty site, roll back | Paid license. Not needed between development sites |

## Activate (backoffice)

1. Sign in as a backoffice **administrator**.
2. Open Site Transfer licensing / Settings.
3. Paste the **license key** (`UMBFY1.…`). Signed envelope JSON works too.
4. Activate and confirm the returned edition.

## Activate (API)

```http
POST /umbraco/management/api/v1.0/umbfy/site-transfer/licensing/activate
Content-Type: application/json

{ "envelopeJson": "UMBFY1.…" }
```

Status:

```http
GET /umbraco/management/api/v1.0/umbfy/site-transfer/licensing/status
```

Clear (returns to Free):

```http
POST /umbraco/management/api/v1.0/umbfy/site-transfer/licensing/clear
```

Only administrators may activate or clear.

## Validation rules

- Product id must match `UMBFY.Umbraco.SiteTransfer`
- Algorithm **RS256** with a trusted public key (`kid`), see [signing key](../licensing.md#signing-key)
- Current time must be before `expiresUtc`
- The key is for this site, see [domains](../licensing.md#domains)
- Invalid / expired / wrong product → activation rejected; paid stays denied

## Separation of credentials

License envelopes are **not** Environment API keys. See [api-credentials](../environments/api-credentials.md) and [licensing](../licensing.md).
