# INQ-01B — Native Overview validation

- Native section alias: `umbfyInqivo`. Hub consumes the existing `umbfyPackageNavigation` manifest; no Hub implementation code is referenced; the section also works outside the Hub shell.
- In the host, an administrator must grant the native Inqivo section to the intended user group. There is no automatic permission grant, group mutation or separate role model.
- `GET /umbraco/management/api/v1/umbfy/inqivo/status` returns only package ID, name, version and foundation state. It requires authenticated backoffice access and the native section. No public form endpoint, portal calls or runtime capability claims.
- Client states: loading, real metadata, no session, forbidden, failure and retry. Requests are cancelled on navigation/disconnect. No sensitive server error text is displayed.

## Checks

From root: `npm ci`, then `npm run lint --workspace @umbfy/umbraco-inqivo`, `npm run check --workspace @umbfy/umbraco-inqivo`, `npm run test --workspace @umbfy/umbraco-inqivo` and `npm run build:inqivo`. The focused foundation workflow also builds/tests both Umbraco channels.

Live-host verification remains a separate INQ-01 slice: wire the validation host, boot each supported channel, manually assign the native section, verify anonymous/section-denied/authorized GETs and confirm standalone and Hub Overview navigation; capture genuine Playwright screenshots. Neither a shared portal account nor a licence is required for the preview. No schema or release change is introduced.
