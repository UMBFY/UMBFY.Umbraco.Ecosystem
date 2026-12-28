# Dashboard migration plan (M3.10.1)

> **Done.** The four redirecting tabs in Content and Settings and the old dashboard are removed. Access is the Content Studio
> section only.

## Status

| Surface | M3.10.1 behavior | Later |
| --- | --- | --- |
| New Content Studio section | Primary navigation | Keep |
| Overview section view | New foundation screen | Expand metrics honestly |
| AI Workspace / Explorer / Health / BI / Knowledge / Proposals / Activity / Settings | Host existing components | Purpose-built screens |
| Content › Content Studio dashboard | Redirect → Studio Content Explorer **when** user has Studio section; else keep dashboard | Remove when unused |
| Content › Business Intelligence | Redirect → Studio Business & Brand **when** permitted; else keep BI dashboard | Remove when unused |
| Settings › Mappings / AI providers | Redirect → Studio Settings **when** permitted; else keep settings dashboards | Remove when unused |
| Document Health & SEO / AI Studio workspace views | Unchanged | Keep contextual |

## Safety rules

1. Do not remove a working screen until its Studio route hosts equivalent functionality.
2. Do not show duplicate primary navigation once Studio is the intended entry point (legacy dashboards redirect for users who have the section).
3. Do not invent metrics; Overview uses real API responses and marks unavailable states honestly.
4. Do not grant new capabilities solely because a user can open the Studio section.
5. Do not redirect editors without Studio section access into inaccessible Studio routes.
