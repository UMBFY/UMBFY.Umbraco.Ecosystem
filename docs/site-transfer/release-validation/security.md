# Security

## Automated unit / architecture

| Area | Result |
| --- | --- |
| SSRF / private IP / DNS rebinding guards | PASS (unit) |
| Unauthorized Management API | PASS (controller tests) |
| Deny-by-default remote mutation gateway | PASS |
| Credential rotate without secret echo | PASS (ENV-12 dashboard proof) |
| License ≠ remote API key | PASS |
| Approval / execution gates | PASS |

## Live negatives

| Scenario | Result |
| --- | --- |
| Wrong expected remote identity | PASS (`proof/negative-identity`) |
| Integrity tamper | PASS (`proof/integrity`) |

TLS failure modes and cloud metadata SSRF against real networks: **NOT LIVE-TESTED**.
