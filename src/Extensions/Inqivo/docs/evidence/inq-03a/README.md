# INQ-03A — real-host screenshots

Captured from authenticated, synthetic non-admin editors on fresh disposable SQLite validation hosts, Chromium desktop 1440×900. These are unmodified, actual Playwright captures, not design mockups. Both channels passed all four journeys including the end-to-end draft/version/archive operations.

- Runtime commit: [`a83a0afbc9f8578b5ef2fbb43c009f255d0e31a6`](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/commit/a83a0afbc9f8578b5ef2fbb43c009f255d0e31a6)
- [Inqivo browser run 52551042915](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52551042915)
- [Umbraco 17 artifact 18157757066](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52551042915/artifacts/18157757066)
- [Umbraco 18 artifact 18157456715](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52551042915/artifacts/18157456715)
- [Foundation (both channels)](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52551042993): 42 package + 1 compatibility tests per channel; client suite includes browser fetch regression.
- [Migrations/domain (both channels × both providers)](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52551043065): 10 tests per combination (40 total).

| Screen | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| No forms | [PNG](u17-forms-empty.png) | [PNG](u18-forms-empty.png) |
| Create contact draft | [PNG](u17-create-contact-draft.png) | [PNG](u18-create-contact-draft.png) |
| Draft and published list | [PNG](u17-forms-list.png) | [PNG](u18-forms-list.png) |
| Archived form retained | [PNG](u17-forms-archived.png) | [PNG](u18-forms-archived.png) |

Publish and archive were exercised through the authenticated API. Their dedicated editor controls, builder and versions UI belong to INQ-03B/C. Evidence is desktop only, not a responsive or packaged-host release certification.

Original artifacts' ZIP SHA-256 matched the GitHub artifact digest before extraction. Original PNG bytes (SHA-256):

```text
3e7f0bd36efd06bc69e076a720342f9d1a44b220f9af870f1cde369169b4b340  u17-create-contact-draft.png
dbd236d4ecb5a76820f1146469944a854ff863eeca05337c20b76f0f0a8dcfed  u17-forms-archived.png
753cdc1bb70fa3ef4d2a9e398d3ad91d719abc34957a680fd7fe44dea42df26e  u17-forms-empty.png
95fd0285b9cc5080c3099afe799a4bd8070d1d868181325f23a458a96ddb2c7c  u17-forms-list.png
bf6e822b838059d410d6ffac01bb3249d7509061ac1a40e244a4c59171dcf506  u18-create-contact-draft.png
66be6c7636e9ea51865efd23caca1e411ef8e48293357e5f3ef72742d8b78395  u18-forms-archived.png
0eed220fab1a419cf8af5d54190b276793ea8991d89806606187f8b2453e4177  u18-forms-empty.png
ff9dc75788bf53b2456d1ca3b8ce73980dddfab92201b5e0c486c524d257c3bd  u18-forms-list.png
```
