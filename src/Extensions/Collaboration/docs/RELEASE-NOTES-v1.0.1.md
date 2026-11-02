# UMBFY Collaboration 1.0.1

Critical presence & publishing reliability patch.

## Root causes

1. **False “Review latest” after own publish (solo editor)**  
   When ContentSaved/Published fired, the originating tab often still had `UnsavedChanges` on the server session. Conflict evaluation treated that as `ConflictRisk` and prompted a reload for the editor’s own write.

2. **“Unavailable” while the editor was active**  
   Team Pulse treated `Connected` + not-yet-hydrated presence the same as `Disconnected`, labeling Collaboration Unavailable and implying authoring was blocked (it was never server-blocked).

## Fixes

- Solo actor session on a resource always accepts the own-write revision (baseline refresh) even if still marked dirty.
- Multi-tab dirty sessions of the same user still receive cross-tab `ConflictRisk`.
- Team Pulse: only `Disconnected` shows Unavailable; Connecting/Connected-without-snapshot show Connecting…; Unavailable copy states editing/publishing continue.
- Longer own-persist grace + solo-on-resource quiet settle; header suppresses own-write conflict actions during that window.
- Presence snapshot includes server-verified `selfUserKey` (self-filter before first heartbeat).
- Hub teardown/retry preserves resource intent and authenticated identity for reclaim.
- Actor resolver uses authenticated HTTP principal when `CurrentUser` is null (reduces originless System false prompts).

## Not changed

- Collaboration still does **not** cancel Umbraco save/publish (no exclusive edit lock).
- Publish Guard / Content Guard / Umbraco permissions remain independent.
- Redis outage continues to degrade Collaboration only.

## Upgrade

1. Install `UMBFY.Umbraco.Collaboration` **1.0.1**.
2. Soft-reload the backoffice (or sign out/in) so the App_Plugins client updates.
3. Solo-edit: edit → publish → confirm no “Review latest” / reload prompt.
4. Disconnect network briefly: Unavailable may appear; editing/publishing must still work.

## Residual risks

- Multi-tab same-user: the non-originating dirty tab still gets ConflictRisk (intended).
- Originless/system actors cannot be correlated to a tab; solo/grace heuristics cover the common case.
