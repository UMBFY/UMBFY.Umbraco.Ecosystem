# Promotion planning

Create an **immutable** promotion plan from comparison evidence.

## Steps

1. Select source/target (and comparison as required).
2. Generate plan — server orders steps and records fingerprints.
3. Review blockers, unsupported operations, and production acknowledgements.
4. Submit for approval when ready.

## Exact-plan rule

Later execution accepts only the plan id. The server loads the persisted plan; clients cannot supply alternate steps.

## Unsupported operations

Composition standalone CUD and Domain CUD remain blocked (never faked). Content and media are planned like schema; see [Push and pull](content.md).
