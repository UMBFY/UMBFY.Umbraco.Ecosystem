# Collaboration V2 – live browser evidence

Real Playwright captures from the disposable validation host, not generated mockups. The host contains synthetic CI content only.

- Tested commit: `463f286947be40323e096c2bc3c8d10e7dd79160`
- Workflow: [Collaboration V2 browser validation, run 51926688282](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/51926688282)
- Package: 2.0.0-preview.1
- Browser: Chromium, 1440 × 900
- Umbraco 17.9.0: [successful job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/51926688282/job/160546174338), captured 2026-12-26 09:17 UTC
- Umbraco 18.4.0: [successful job](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/51926688282/job/160546174569), captured 2026-12-26 09:18 UTC

| State | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Empty discussion list | [Screenshot](umbraco-17-empty.png) | [Screenshot](umbraco-18-empty.png) |
| Open discussion and reply | [Screenshot](umbraco-17-discussion-and-reply.png) | [Screenshot](umbraco-18-discussion-and-reply.png) |
| Resolved discussion | [Screenshot](umbraco-17-resolved.png) | [Screenshot](umbraco-18-resolved.png) |

Both tests assert the published manifest, bundle and native Discussions tab; an editor creates a thread and reply, reloads, verifies persistence, resolves the thread and finds it in the Resolved filter. These captures prove the document-workspace discussion journey on fresh SQLite project-reference hosts, not the media workspace, a clean NuGet install, SQL Server, permission matrix, load-balanced operation, or the rest of V2.

Local checks on this branch: Collaboration client build and TypeScript check succeeded, 64 frontend tests passed, 22 package-version architecture checks passed, and 5 Collaboration package-content metadata checks passed after updating a stale V1 version assertion.

No credentials, tokens, host database, login screen, or logs are included.
