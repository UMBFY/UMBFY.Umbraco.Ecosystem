# UMBFY Environment Manager

Push and pull Umbraco schema, content and media, with preview, approval, verification and rollback, across Local, Dev, Staging, and Production — with deny-by-default mutation and logical-environment licensing.

## What it does

- Push or pull pages, media and document types from their menu, with what they need
- Register environments and test secure peer connectivity
- Capture schema snapshots and compare environments
- Detect drift, map dependencies, and assess promotion impact
- Build immutable promotion plans with approval gates
- Execute controlled schema promotion for supported kinds
- Verify destination state independently after promotion
- Assess and execute recovery for supported managed schema
- Bootstrap near-empty targets from a source environment
- Operate single-node and multi-node (load-balanced) installations

## Editions

| Edition | Highlights |
| --- | --- |
| Free | Dashboard, diagnostics, snapshots, compare, basic drift — Hub not required |
| Professional | Promotion, bootstrap, verification, recovery, multi-environment, advanced cluster/approvals |
| Agency | Professional + advanced governance |
| Enterprise | Agency + enterprise integration hooks |

Paid features require a valid RS256 signed license. Hub unavailability never grants paid access. A previously activated valid license works offline until expiry.

## Compatibility

- Umbraco CMS 17 and 18 (`[17.0.0,19.0.0)`)
- Architectural hosting compatibility for Azure, AWS, Google Cloud, IIS/ARR, NGINX, Docker/Kubernetes (see hosting docs)
- Live cloud certification is not claimed for this release candidate

## Non-goals

Does not deploy members, users or application binaries, or perform full database restore. Hub is not required for Free capabilities.

## Documentation & support

- Docs: https://docs.umbfy.com/environment-manager/
- Issues: https://github.com/UMBFY/UMBFY-Packages/issues
