# UMBFY Environment Manager — Overview

UMBFY Environment Manager helps teams move **managed Umbraco schema** safely between environments.

## Pipeline

```text
Compare → Plan → Approve → Execute → Verify → Recover
```

Mutation is deny-by-default. Clients never submit arbitrary mutation steps — only plan/deployment identifiers.

## What is managed

Supported V1 schema kinds for promotion / recovery:

- Document Types, Element Types, Data Types, Templates, Dictionary Items, Languages

Content and media, with their files: see [Push and pull](operations/content.md).

Composition relationships apply via owning type updates. Standalone Domain CUD is unsupported in V1.

## What is not managed

- Members, users, media types, hostnames and public access
- Application binary / NuGet deployment
- Full database backup or restore
- Undocumented Umbraco cache invalidation APIs

## Editions at a glance

| Free (no Hub) | Paid (signed license) |
| --- | --- |
| Dashboard, diagnostics, snapshots, compare, basic drift | Promotion, bootstrap, verification, recovery, multi-environment, governance |

## Logical environments

One **logical environment** (`LocalIdentity`) may span many application nodes. Licenses and promotion targets use the logical environment — not each node.

## Next steps

1. [Requirements](getting-started/requirements.md)
2. [Installation](getting-started/installation.md)
3. [First-time setup](getting-started/first-time-setup.md)
4. [License activation](getting-started/license-activation.md)
