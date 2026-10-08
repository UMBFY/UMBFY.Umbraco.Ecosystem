# Licensing validation

## Automated

| Scenario | Result |
| --- | --- |
| Free dashboard without license | PASS (unit + live `proof/licensing`) |
| Paid deny without license / Hub unavailable | PASS |
| Signed Professional activate → paid allow | PASS (live, test private key path) |
| Invalid signature | PASS |
| Wrong product | PASS |
| Expired | PASS |
| Clear → Free | PASS |
| Logical site counting (not per node) | PASS (unit) |
| Agency / Enterprise matrix | PASS (unit) |

## Keys

- Public verification key embedded for test key id `env14-test-2026`
- Private signing key used **only** when `LiveValidation:Enabled` and `TestLicensePrivateKeyPath` points at the test PEM under the test project (never packed in NuGet)
