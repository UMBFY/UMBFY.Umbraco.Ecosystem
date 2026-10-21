# EM-UI-02 — Implementation notes

## Navigation

Custom section host (`umbfy-em-section` + `umbfy-em-section-main-views`) filters the tab strip to four primary destinations:

1. Overview  
2. Environments  
3. Sync & Deploy (`sync-deploy`)  
4. Activity  

Settings is reached via the gear control in the section header (and `/view/settings`). Legacy pathnames (`compare`, `deployments`, `verification`, `recovery`, …) remain registered for bookmarks; several redirect to the consolidated workspace.

## Overview

Three API-backed metrics: Environments, Active Operations, Needs Attention. Shows environment summary, recent activity, active transfer progress, and a first-run empty state. Add Environment and Settings open native Umbraco modals.

## Environments

Add/Edit open `UMBFY.EnvironmentManager.Modal.EnvironmentForm` (sidebar). Existing snapshot/drift/diagnostics/credentials panels remain on the page for operational depth (further modal extraction can continue iteratively).

## Sync & Deploy

`sync-deploy.element.ts` presents a four-step chrome and embeds the existing compare/plan/execute surface. Backend eligibility and approvals are unchanged.

## Activity

Consolidates deployment list + operational event feed with filters and inline durable transfer details.
