# Dashboard migration plan (M3.10.1)

## Status

| Surface | M3.10.1 behavior | Later |
| --- | --- | --- |
| New Content Studio section | Primary navigation | Keep |
| Overview section view | New foundation screen | Expand metrics honestly |
| AI Workspace / Explorer / Health / BI / Knowledge / Proposals / Activity / Settings | Host existing components | Purpose-built screens |
| Content › Content Studio dashboard | Redirect → Studio Content Explorer | Remove when unused |
| Content › Business Intelligence | Redirect → Studio Business & Brand | Remove when unused |
| Settings › Mappings / AI providers | Redirect → Studio Settings | Remove when unused |
| Document Health & SEO / AI Studio workspace views | Unchanged | Keep contextual |

## Safety rules

1. Do not remove a working screen until its Studio route hosts equivalent functionality.
2. Do not show duplicate primary navigation once Studio is the intended entry point (legacy dashboards redirect).
3. Do not invent metrics; Overview uses real API responses and marks unavailable states honestly.
4. Do not grant new capabilities solely because a user can open the Studio section.
