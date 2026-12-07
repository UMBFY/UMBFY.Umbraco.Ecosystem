# Component Tracking Metadata

Connects SK-03 `TrackingSettingsValue` to component/button models without analytics dispatch.

## `ComponentTrackingMetadata`

- Event preset id
- Validated event name
- Approved parameter bag (sensitive keys filtered: password, email, token, secret, ssn, credit)
- Consent category
- Tracking placement
- Interaction id

## Non-goals (SK-05)

- No GTM/GA4 adapters
- No inline JavaScript injection
- No consent-aware dispatch

Future phases consume this metadata from a dedicated tracking pipeline.
