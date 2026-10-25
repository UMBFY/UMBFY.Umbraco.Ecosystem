# Docker E2E test plan

## Installation

1. Publish and build `umbfy-platform-web:17.6.2`.
2. Start staging and wait until `/umbraco/management/api/v1/server/status` returns `Run`.
3. Confirm backoffice, login, Environment Manager script, package manifest, and icons return HTTP 200.
4. Confirm unauthenticated remote identity is rejected and the API key returns `ENV-DOCKER-STAGING`.
5. Restart the container and confirm the SQLite file and Data Protection key remain.

## Connection

1. Start the host Local process as `ENV-LOCAL`.
2. Activate a signed Professional test envelope through the backoffice licensing endpoint.
3. Register Docker with the wrong expected identity and confirm `IdentityMismatch`.
4. Correct the identity and confirm Test Connection is Healthy or Degraded, with the detected identity different from `ENV-LOCAL`.

## Transfer

Disposable aliases only:

- `umbfyDockerE2eDoc`
- `umbfyDockerE2eElement`
- `umbfyDockerE2eSeo`
- `umbfyDockerE2eTemplate`
- `UMBFY Docker E2E Text`
- `umbfy.docker.e2e.greeting`
- `sv-SE`

The full comparison may contain Clean starter-kit template updates. That plan is saved and not executed.

1. Capture snapshots and compare Local to Docker.
2. Create a document-type-only plan and record dependency inclusion. Do not execute it.
3. Create the disposable plan, including composition rows. Composition create is applied by the owning document type and is not sent as a remote composition mutation.
4. Confirm the requesting administrator cannot approve the plan (`SelfApprovalNotAllowed`).
5. Approve with the second administrator.
6. Confirm an anonymous execute is rejected.
7. Execute with `productionConfirmed` false. Deletes must stay zero.
8. Verify the deployment, read deployment history, and assess recovery.
9. Mutate the disposable document type, plan only differences still present, approve, mutate again, and confirm the stale execute does not succeed.
10. Plan the disposable document-type delete and do not approve or execute it.

## Near-empty bootstrap

Build the noclean image and record managed-item counts against `BootstrapNearZeroManagedItemThreshold` (2). Do not change the threshold when core Umbraco data types exceed it.

## Explicitly out of this SQLite run

- Windows host `https://localhost:44372`
- SQL Server two-node fencing
- Executing Clean starter-kit template updates
- Lowering the bootstrap threshold
- Disabling SSRF, API-key, or certificate checks

Results belong in `VALIDATION-REPORT.md`.
