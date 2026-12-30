# INQ-04C.1 — Real browser evidence

Captured from successful [Inqivo browser validation run 52679172281](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52679172281), source commit `cfd5c89aed08d64645f075404321918244f4f665`, on the opt-in fresh disposable Umbraco host using synthetic data only. Both U17 and U18 browser jobs passed. Actual browser captures at 1440 × 900, Chromium; images are the exact unmodified PNG files extracted from the artifact ZIPs. Artifact ZIP digests were verified, and the Git blob SHAs match the extracted bytes. The detail panel extends below the 900px viewport; consent text/grant are asserted by the real browser test, and the panel can be scrolled in the native section.

- [Foundation U17/U18](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52679172189): both passed (client lint/check/test/build, .NET unit and compatibility).
- [Provider host matrix](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52679172233): U17/U18 × SQLite/SQL Server all passed.
- [Browser run](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52679172281): both passed, including anonymous public acceptance, exactly one read-only inbox result after republish/archive, denied native root / section / inbox group, filters and historical values/consent.

| Screen | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Full-width inbox | [Inbox](u17-submissions-inbox.png) | [Inbox](u18-submissions-inbox.png) |
| Historical submission sidebar | [Detail](u17-submission-detail.png) | [Detail](u18-submission-detail.png) |
| Filtered empty state | [Empty](u17-submissions-filtered-empty.png) | [Empty](u18-submissions-filtered-empty.png) |
| No explicit inbox permission | [Denied](u17-submissions-permission-denied.png) | [Denied](u18-submissions-permission-denied.png) |

Artifacts: `inqivo-browser-umbraco-17` (#18211765860, sha256:e3d0644e6e33600b2fe3f5f509b9980c0aa5bc0b40d124af06a48e4b2261c988); `inqivo-browser-umbraco-18` (#18210997493, sha256:ff9f5ad24aa0ece1b82cbbeec246427b29c26e4b6f159a8543448e5062bb443e).

| PNG | SHA-256 |
| --- | --- |
| u17-submission-detail.png | `3dbf829906a963b788fbc966efb6b322a80d06b085828f34edc578237c85393e` |
| u17-submissions-filtered-empty.png | `710da9a9e088263311ad7fd9515c4edbfeb4372727bc72f9844c5502a7e7e756` |
| u17-submissions-inbox.png | `b2e4d80a9be2698c000620892e452a7bfea4305b70b516182de51fbf5f3e6bb7` |
| u17-submissions-permission-denied.png | `6d3b8c0532848730af0512c56e53ce949d6149e7e1d8ad0d4dba5cf3adb11df0` |
| u18-submission-detail.png | `cc80ee0ffdac286aebcc60519837ff43d0d6af58a7fb999ff88ba4b46c4a308d` |
| u18-submissions-filtered-empty.png | `e0dee40a411abd1ebc4bc049edb671a060d74799ae3dfd242e967faf438e9ac6` |
| u18-submissions-inbox.png | `8a11b9772b37ad2e08fb3d74205f50c91a1dd6ba0af68db54d4ab34a509e333d` |
| u18-submissions-permission-denied.png | `9d2e1bf81efae008e069bae16bfd631a4835edcda6bd2a45e5668fe55c08cf7a` |

The package remains an unpublished V1 preview. CSV export and retention are not implemented. These screenshots show synthetic test records, never real visitor submissions.
