# Docker Environment Manager validation report

Verdict: **CONDITIONAL**

The Local → Docker SQLite schema transfer passed on a fresh staging database, and the backoffice UI was exercised at desktop and mobile width in light and dark. Bootstrap, SQL Server, and the Windows host were not run. The transfer itself ran on the committed image, not on the later from-scratch Dockerfile image.

Times below are Asia/Calcutta (UTC+5:30).

## Result of the SQLite transfer

| Check | Result |
| --- | --- |
| Staging server | `Run` at `http://127.0.0.1:8085` |
| Host Local server | `Run` at `http://127.0.0.1:44373`, identity `ENV-LOCAL` |
| Fresh target snapshot | 177 items before transfer |
| Source snapshot | 185 items |
| Comparison | 8 added disposable items, 0 other disposable differences |
| Wrong expected identity | `IdentityMismatch` |
| Corrected connection | `Healthy`, remote identity `ENV-DOCKER-STAGING`, Umbraco 17.6.2, protocol 1, package 1.0.0 |
| License | Professional, activated, live validation left disabled |
| Disposable plan | 8 creates, 0 updates, 0 deletes, 0 blockers |
| Execute | Succeeded, 8/8 |
| Verification | `Verified`, matched 8, mismatched 0, unexpected 0, findings empty |
| Self-approval | HTTP 400 `SelfApprovalNotAllowed` |
| Anonymous execute | HTTP 401 |
| Second approver | Approved the create plan and the later update plan |
| Document-type-only plan | 3 steps, `dependencyIncluded` 2, not executed |
| Full plan | 8 creates, not executed |
| Stale execute | `Failed`, `NotEligible`, `Eligibility:Stale`, 0 steps applied |
| Update after a new snapshot | Succeeded 1/1 and verified `Verified` with no findings |
| Delete plan for `umbfyDockerE2eDoc` | Ready, 1 delete, not approved, not executed |
| Recovery assess | HTTP 200, status `Blocked`, applied 8, unapplied 0, blocking 1, recommended 7 |
| Unauthenticated remote identity | HTTP 401 |
| Backoffice and Environment Manager assets | HTTP 200 |

Connection check time: 24 Oct 2026, 07:41:18 IST. License last validated 07:41:17 IST. Evidence file: `artifacts/environment-manager/docker-e2e/transfer.json` (gitignored).

The eight applied creates were Composition (owner-applied, no remote composition call), DataType `UMBFY Docker E2E Text`, DictionaryItem `umbfy.docker.e2e.greeting`, ElementType `umbfyDockerE2eSeo`, ElementType `umbfyDockerE2eElement`, Language `sv-SE`, Template `umbfyDockerE2eTemplate`, and DocumentType `umbfyDockerE2eDoc`.

Recovery stayed an assessment. It was not executed, and it did not delete content.

## Image and database

| Item | Value |
| --- | --- |
| Tag used for the passing run | `umbfy-platform-web:17.6.2` |
| Image id for the passing run | `sha256:6e66af92debf56e8ffb5fb04c9733fcba4a7982036577043b1c2f9f2d7c0e2e8` |
| Size of that image | 471735236 bytes |
| How that image was produced | `docker commit` of the running staging container after the rebuilt `UMBFY.Umbraco.Web.dll` and `UMBFY.Umbraco.EnvironmentManager.dll` were copied in |
| Clean Dockerfile build | Succeeded as `umbfy-platform-web:17.6.2-dockerfile`, id `sha256:e80c3a749c82b20aee43fa61af8aa01f8b51b72fff3a64b32047be6996528324`, size 469607185 bytes. The transfer was not repeated on this image. |
| Dockerfile | `tests/EnvironmentManager/Docker/Dockerfile` |
| Compose | `tests/EnvironmentManager/Docker/compose.yaml` |
| Bind | `127.0.0.1:8085` → container `8080` |
| Database | New SQLite file `/data/db/Umbraco.sqlite.db` on volume `umbfy-environment-manager_umbfy-staging-db` |
| Install | Unattended, Clean starter kit left enabled |
| Data Protection | `UMBFY:DataProtection:KeysPath=/data/keys`, application name `UMBFY.Umbraco.Web` |

An earlier container on this branch was restarted and came back `Run` with the same identity. The SQLite file and the Data Protection key `key-120e4519-dfa7-41bd-a0d4-4977bcf0af99.xml` (mode 600, owner `app`) were still on the volumes. That check is `artifacts/environment-manager/docker-e2e/install.json` at about 07:14 IST. The volume that holds the verified transfer has not been restarted again.

## What changed so the transfer could verify

- Channel JSON is loaded first, then environment variables and the command line override it. Docker sets the loopback HTTP application URL. The Windows channel file still says `https://localhost:44372/`.
- Remote creates and updates are posted to `POST /umbraco/umbfy/environment-manager/v1/mutation/step` with the stored API key. `DenyRemoteMutationGateway` is unchanged.
- Composition Create and Update stay unsupported as standalone remote mutations. The revalidator and the dependency inspector skip that pair, and the owning content type carries the composition.
- Language snapshot identity is a stable SHA-256 GUID of `language:{iso}`. Umbraco does not persist `ILanguage.Key`.
- Template comparison trims a leading BOM and trailing CR/LF. Umbraco drops the trailing newline on save.
- Content-type update copies the canonical property-group key and property key. An earlier run on a recreated source document type verified the mandatory-message update and then failed verification on `propertyGroups[0].key` (`UpdateStateMismatch`). The fresh-volume run verified the creates and the later mandatory update with no findings. Disposable property groups created by the harness now use stable keys `…11111111110b` through `…11111111110d`.

## Regression tests

Umbraco channel 17, Release, client build skipped for the Environment Manager assembly test:

- `EntitlementPolicy|RemoteEndpoint|ConnectionDomain|BootstrapCandidate|USyncIndependence|RemoteMutationSafety`: 58 passed
- `UMBFY.Umbraco.Web.Tests` except `CompiledChannel_MatchesDefaultHostWhenTestsAreNotRetargeted`: 11 passed

`CompiledChannel_MatchesDefaultHostWhenTestsAreNotRetargeted` expects channel 18 and fails when the test project is built as channel 17. That failure is the retarget, not a Docker defect.

## Not run

| Item | Status |
| --- | --- |
| Noclean bootstrap image and managed-item counts against threshold 2 | NOT RUN. `packages.17.noclean.lock.json` was not generated. The threshold was not changed. |
| SQL Server two-node profile | NOT RUN. `sa` in that compose file is not a least-privilege account. |
| Windows host `https://localhost:44372` | NOT RUN |
| Load-balanced cluster | NOT RUN. One SQLite container is not a cluster proof. |
| Clean starter-kit template updates and unsafe deletes | Not executed. The delete plan for `umbfyDockerE2eDoc` was left unapproved. |

## Browser UI

Checked on 24 Oct 2026, about 08:06–08:23 IST, against the host backoffice at `http://127.0.0.1:44373` and the Docker login page at `http://127.0.0.1:8085/umbraco/login`.

The Environment Manager section was not in the administrator navigation until the Administrators user group was given that section in the backoffice. After that grant:

- Overview showed Environment Manager v1.0.0, two environments, both Healthy, zero active operations, and eight items needing attention. Local was snapshot 183. Docker Staging was Umbraco 17.6.2, snapshot 185, checked from this host. Setup remains incomplete because the guided wizard was not run, and neither environment has a drift baseline.
- Environments listed Docker Staging (`Staging`, Healthy, 17.6.2, snapshot 185) and Local (Healthy, snapshot 183).
- Sync & Deploy and Activity were opened. Activity shows the 07:41 IST run: a succeeded Local → Docker Staging deployment and a failed deployment. Those rows match the one-step update and the stale rejection. The eight-step create is in the same history.
- Dark theme kept the overview readable: navy section bar, dark cards, Healthy badges, and the setup warning still visible.
- At 390×844 the environments list became stacked cards with the environment name, Healthy state, Umbraco version, and Details action still on screen. The dark overview stacked the three metric cards and both environment cards without covering the names.
- The Docker backoffice login page rendered the email field, password field, and Login button.

Screenshots from that pass:

- `/opt/cursor/artifacts/screenshots/em-desktop-light-overview.png`
- `/opt/cursor/artifacts/screenshots/em-desktop-light-environments.png`
- `/opt/cursor/artifacts/screenshots/em-desktop-dark-overview.png`
- `/opt/cursor/artifacts/screenshots/em-mobile-light-environments.png`
- `/opt/cursor/artifacts/screenshots/em-mobile-dark-overview.png`
- `/opt/cursor/artifacts/screenshots/docker-login.png`
