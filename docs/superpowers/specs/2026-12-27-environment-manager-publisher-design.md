# Environment Manager: publish between environments — design

Approved by the owner on 2026-12-27 (scope answer: "Add content and media").

## Intent

Moving work between Umbraco sites must be as easy as uSync Publisher, safer, and configured from the backoffice.
Today it moves schema only, and even Local → Development takes seven separate actions.

## Goals

1. **Security.** Separate read and deploy keys; a site decides whether it accepts deployments; managing environments,
   approving and deploying each need their own permission.
2. **One deploy screen.** Choose a target, review fresh changes, press Deploy. Plan, checks, apply and verify run by
   themselves with progress.
3. **Rules per target type**, editable in Settings: `Direct`, `Confirm`, `Approval`.
   Defaults: Local and Development `Direct`; Testing and Staging `Confirm`; Production and Custom `Approval`.
4. **Push and pull from the tree** for content, media and document types: children, linked media and required schema
   are options; a preview always comes first.
5. **Safe content.** Warn when the target was edited since the last sync, delete only when ticked, keep a restore point.

## Non-goals

Database backup/restore, deploying binaries or NuGet packages, members and users, background two-way sync.

## Anti-goals

A second, weaker path around the plan/approval/lock engine. A one-click deploy that hides a destructive change.

## Constraints

Umbraco 17 and 18 from one package; package boundaries (ADR-0002); configuration > backoffice > default; paid
capabilities stay behind the existing entitlement check.

## Approaches

| Approach | Trade-off |
| --- | --- |
| **A. Orchestrate the existing engine (chosen)** | Every gate, lock, receipt and audit record is kept; the flow becomes one call |
| B. New direct push path next to the engine | Simplest code, but two mutation paths with different safety |
| C. Depend on uSync serializers | Fast content support, but a third-party dependency under a competing paid product |

## Rules that matter

- A rule of `Direct` or `Confirm` still creates an approval record, granted by the rule and naming the person.
- A destructive or critical change always needs an explicit acknowledgement, whatever the rule.
- Tightening a rule to `Approval` invalidates approvals that a looser rule granted and that were not used yet.
- A target refuses changes unless it accepts deployments **and** the caller holds its deploy key.
- Deploys continue on the server when the browser tab closes.

## Delivery

PR 1: goals 1–3. PR 2: goals 4–5, on top of PR 1.
