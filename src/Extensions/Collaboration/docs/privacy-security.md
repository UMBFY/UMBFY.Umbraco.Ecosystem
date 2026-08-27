# Privacy & security

UMBFY Collaboration is an **awareness** product for Umbraco teams, not employee monitoring.

## Guarantees (COL-09 retained)

- Backoffice authentication required (`BackOfficeAccess` on the hub).
- Resource visibility uses Umbraco content/media permissions.
- Unauthorized resource ids are denied without disclosure.
- Display names never fall back to email.
- Hub methods are throttled per connection.
- Client-controlled inputs are length-bounded.
- No navigation history, editing-duration analytics, or productivity metrics.
- Presence is ephemeral (TTL / disconnect cleanup).

## Privacy options

| Option | Default | Effect |
| --- | --- | --- |
| `Privacy:ShowResourceNames` | `true` | Authorized resource titles only |
| `Privacy:ShowEditingState` | `true` | Viewing/Editing/Unsaved indicators |

These switches cannot grant access beyond Umbraco permissions.

## Secrets

- Do not put Redis credentials in the package, docs with real values, or committed appsettings.
- Prefer `ConnectionStrings` + `ConnectionStringName`.
- Collaboration code paths must not log connection strings.

## Secure defaults

- Distributed Redis **off** by default.
- Fail-fast validation for invalid presence/distributed options.
- Deny unauthorized resource claims.

## Reporting

Use the repository issue tracker: https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues
