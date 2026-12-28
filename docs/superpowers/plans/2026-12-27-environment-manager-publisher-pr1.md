# Environment Manager Publisher, PR 1: access, rules, one-click deploy

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:executing-plans. Steps use checkboxes.

**Goal:** Deploy schema in one action per target rule, with separate read/deploy access and real permissions.

**Architecture:** `EnvironmentDeployService` orchestrates the existing capture, compare, impact, plan, approval,
execution and verification services. Rules are options resolved per `EnvironmentType`.

**Tech Stack:** .NET 10, Umbraco 17/18, Lit/TypeScript, xUnit, Vitest.

**Spec:** `docs/superpowers/specs/2026-12-27-environment-manager-publisher-design.md`

## Global Constraints

- Public packages compile against Umbraco 17 APIs; tests run on 18 and 17.
- Defaults: Local/Development `Direct`; Testing/Staging `Confirm`; Production/Custom `Approval`.
- `AllowInboundDeployments` defaults to `false`. Configuration > backoffice > default.
- No key is ever logged; plaintext is returned once.

## Review Focus

- Rule tightened after a rule-granted approval: the approval must not be usable.
- Browser disconnects during apply: the deployment completes.
- Target shares only its read key: a clear message before anything is applied.
- Target changed between review and deploy: nothing is applied, user is told to review again.
- Selection empty or no differences: refused with a message, no plan is created.

### Task 1: Permissions
- [x] `ManagementEndpointPermissionTests`: a non-admin without the verb gets 403 on credentials, environment writes,
      routes and approve/reject; the verb or admin passes.
- [x] `Contracts/EnvironmentManagerPermissions.cs` (`Has(IUser, string verb)`), applied in the controllers.
- [x] `entityUserPermission` manifests, so user groups can be given the five verbs.

### Task 2: Read and deploy keys
- [x] `InboundAccessTests`: read key → `Read`; deploy key → `Deploy` only when allowed, else `Read`; wrong → `None`.
- [x] `enum InboundAccess { None, Read, Deploy }`,
      `ICredentialAdministrationService.MatchInboundApiKeyAsync(string, CancellationToken)`, second sentinel id.
- [x] `mutation/step` requires `Deploy` (403 `DeploymentsNotAccepted` for a valid key without it);
      `capabilities` advertises `AcceptDeployments` to a deploy caller. Pairing codes carry the chosen access.

### Task 3: Rules
- [x] `LocalSettingsServiceTests`, `EnvironmentDeployServiceTests`: defaults, override, approval requirement per rule, tightening invalidates.
- [x] `DeploymentRule { Direct, Confirm, Approval }`, `DeploymentRuleOptions`, `IDeploymentRuleResolver`, settings.

### Task 4: One-call deploy
- [x] `EnvironmentDeployServiceTests`: every Review Focus line plus Direct, Confirm and Approval happy paths.
- [x] `IEnvironmentDeployService.PreviewAsync / DeployAsync / RunApprovedAsync / ListPendingAsync` and `DeployController`.

### Task 5: Deploy screen, settings, docs
- [x] `deploy.element.ts` replaces the Sync & Deploy view; the step-by-step workspace stays reachable.
- [x] Settings: Accept deployments, rule per target type, pairing access choice.
- [ ] README, QUICKSTART, CHANGELOG, skill; verify on Umbraco 18 and 17 and on two running hosts.
