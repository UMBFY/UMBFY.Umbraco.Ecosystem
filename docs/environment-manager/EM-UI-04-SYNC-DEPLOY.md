# EM-UI-04 — Schema Sync & Deploy

## Scope

UI label: **Schema Sync & Deploy**. Content and media transfer remain out of scope.

## Steps (guidance chrome)

1. **Select** — source / target environments (compare view)  
2. **Compare** — differences, dependencies, impact  
3. **Review** — server plan, preflight, approvals, eligibility  
4. **Deploy** — production acknowledgement + execute; durable progress  

The step buttons are navigational hints; the embedded `umbfy-environment-manager-compare` element remains the operational surface and continues to call existing Management APIs (`comparisons`, `plans`, `approvals`, `deployments`, `verifications`, `recovery`).

## Safety

- Client checkboxes never grant execution rights  
- Plan freshness, fencing, and entitlement checks stay server-side  
- Cancel requests do not imply rollback  
- Partial failures surface recovery assessment — never blind retry  
