# Property editor & theme security (SK-03)

## Mutation gate

Production DI registers `BackofficeThemeMutationGate` (not `PermissiveThemeMutationGate`).

| Operation | Who |
| --- | --- |
| Read | Approved backoffice user |
| Edit draft | Administrator, Settings section, or `umbfyDesigner` group |
| Publish / Activate / Rollback | Administrator or Super user |

Checks run in `ThemeManagementService` and Management API controllers. Frontend permissions are never trusted alone.

## Management API

Route prefix: `/umbraco/management/api/v1/umbfy/starter-kit/`

- `GET themes` — list the built-in themes (read-only; the draft / publish / activate endpoints were retired in 0.69)
- `GET property-editors/catalog`
- `POST property-editors/validate`

Unauthenticated callers receive `401`.
