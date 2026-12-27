# ADR-0032: Environment Manager publishes content and media, with separate read and deploy access

- **Status:** Proposed
- **Date:** 2026-12-27
- **Scope:** UMBFY.Umbraco.EnvironmentManager

## Context

Environment Manager V1 listed content and media sync as non-goals and moved schema only. Customers compare it with
uSync Publisher, where sending content is the main job. In addition, one inbound key gave a peer both read and write
access, most management endpoints accepted any signed-in backoffice user, and every deployment needed the full
approval ceremony whatever the target was.

## Decision

1. Content and media transfer are in scope. Database restore, binary deployment, members and users stay out.
2. There are two inbound keys. The **read** key never changes anything. The **deploy** key can, and only while
   `AllowInboundDeployments` is on. It is off by default.
3. `UMBFY.EnvironmentManager.ManageEnvironments`, `.ApprovePromotion`, `.ExecutePromotion`, `.VerifyPromotion` and
   `.RecoverPromotion` are separate permissions. Administrators have all of them.
4. Each target type has a deploy rule: `Direct`, `Confirm` or `Approval`. A looser rule changes who approves, never
   whether an approval record, plan, preflight, lock or verification exists.
5. Destructive and critical changes need an explicit acknowledgement under every rule.
6. There is one path that changes a target. New item kinds extend it; they do not go around it.

## Consequences

- Sites that already accept deployments must turn on **Accept deployments** after upgrading.
- Local and Development deployments take one click; Production behaves as before.
- Files are sent before the step that needs them and put in place by that step, so a refused step changes nothing.
- Snapshot schema 2: both sites need a version that has it, and older restore points cannot be used.
- Content must follow the same preview, lock and audit rules as schema.

## Enforced by

`InboundAccessTests`, `LocalSettingsServiceTests`, `EnvironmentDeployServiceTests`, `ManagementEndpointPermissionTests`,
`ContentDeploymentTests`, `RemoteMutationSafetyTests` and `UmbracoBinaryCompatibilityTests` in
`src/Extensions/EnvironmentManager/tests/UMBFY.Umbraco.EnvironmentManager.Tests`.
