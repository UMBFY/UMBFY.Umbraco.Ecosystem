# Fresh-target bootstrap

Bootstrap a **near-empty** target from a source environment using comparison + promotion planning (no uSync required).

## Steps

1. Bootstrap → select source and target.
2. Preview — confirm target is near-empty (managed item threshold).
3. Create bootstrap plan.
4. Continue through Compare → Approve → Execute as a normal promotion.

## Honesty

- Does **not** bring content or media; [push](content.md) those afterwards
- Composition / Domain standalone mutation remains unsupported
- Same-host live proof may use a synthetic empty target for preview/plan only
- Full execute against a second empty host is a dual-host scenario

Requires **Professional+** (`Bootstrap.Execute`).
