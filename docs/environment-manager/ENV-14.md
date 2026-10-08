# ENV-14 — Commercial Packaging

ENV-14 packages Environment Manager as **1.0.0-rc.1** with commercial licensing, marketplace assets, and consumer documentation.

## Delivered

| Area | Outcome |
| --- | --- |
| Version | `1.0.0-rc.1` across csproj / client package manifests |
| Licensing | Shared Entitlements SDK + EM entitlement policy + activation API + file license store |
| Editions | Free / Professional / Agency / Enterprise capability matrix |
| Offline | Valid signed license works offline until expiry; Hub outage does not grant paid |
| Site counting | LogicalEnvironment model |
| Docs | README, CHANGELOG, marketplace JSON/copy, consumer docs (+ monorepo mirror) |
| Hosting | Evidence-based matrix reused from ENV-13 — no fabricated live cloud validation |

## Non-goals / non-claims

- No Marketplace approval claim
- No public NuGet publication claim
- No live cloud certification claim
- No content/media sync, app binary deploy, or full DB restore
- Hub not required for Free capabilities

## Credential separation

License envelopes and Hub license context are distinct from Environment Manager API keys used for peer protocol authentication.

## Related phases

ENV-00…ENV-13 deliver the product capability surface that ENV-14 packages commercially.
