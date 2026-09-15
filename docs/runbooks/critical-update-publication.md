# Runbook: critical update publication

## How to detect

- Security/critical release published; installations on older versions.
- Hub / Portal show priority update; customers receive `CriticalUpdateAvailable`.

## Where to inspect

1. Admin → Package releases (draft → publish flags).
2. Installation inventory / update evaluator results.
3. Notification events for critical update (dedupe key per installation/release).

## Safe action

1. Publish once with accurate release notes and compatibility metadata.
2. Confirm affected installations detected; Hub shows priority without spam.
3. Do not republish the same identity to “nudge” — use notifications/ops follow-up.
4. Withdraw only if release is unsafe; document replacement.

## When to escalate

- Wrong package/version targeting production sites.
- Duplicate notification storms.
- Incompatible release marked critical without Hub minimum metadata.
