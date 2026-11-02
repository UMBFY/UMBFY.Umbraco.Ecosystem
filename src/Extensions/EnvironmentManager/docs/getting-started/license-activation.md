# License activation

## When you need a license

| Need | License |
| --- | --- |
| Dashboard, diagnostics, snapshots, compare, basic drift | Free — no activation |
| Promotion, bootstrap, verification, recovery, multi-environment, advanced governance | Paid signed license |

## Activate (backoffice)

1. Sign in as a backoffice **administrator**.
2. Open Environment Manager licensing / Settings.
3. Paste the **signed license envelope JSON** (payload + signature + kid).
4. Activate and confirm the returned edition.

## Activate (API)

```http
POST /umbraco/management/api/v1.0/umbfy/environment-manager/licensing/activate
Content-Type: application/json

{ "envelopeJson": "{ ... signed envelope ... }" }
```

Status:

```http
GET /umbraco/management/api/v1.0/umbfy/environment-manager/licensing/status
```

Clear (returns to Free):

```http
POST /umbraco/management/api/v1.0/umbfy/environment-manager/licensing/clear
```

Only administrators may activate or clear.

## Validation rules

- Product id must match `UMBFY.Umbraco.EnvironmentManager`
- Algorithm **RS256** with a trusted public key (`kid`)
- Current time must be before `expiresUtc`
- Invalid / expired / wrong product → activation rejected; paid stays denied

## Separation of credentials

License envelopes are **not** Environment API keys. See [api-credentials](../environments/api-credentials.md) and [licensing](../licensing.md).
