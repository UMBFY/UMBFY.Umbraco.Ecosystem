# Site counting

## Model

Licenses count **logical environments**, not application nodes.

| Counts as one site | Does not add sites |
| --- | --- |
| One `LocalIdentity` (e.g. `PROD`) | Additional load-balanced app nodes for that identity |
| Separate Dev / Staging / Production identities | Scale-out instances sharing the same logical identity |

## Payload field

Signed licenses may include optional `licensedSiteAllowance`. `null` means unspecified — do not invent a limit in product code.

Status responses expose:

```text
SiteCountingModel: "LogicalEnvironment — application nodes in a load-balanced site do not consume additional licenses."
```

## Examples

| Topology | Sites |
| --- | --- |
| Single Production node | 1 |
| Production behind ARR with 4 nodes, one `LocalIdentity` | 1 |
| Staging + Production | 2 |
| Agency managing 5 customer Production identities | 5 (subject to allowance) |

## Distinction

Site counting is a **licensing** concern. Promotion still targets one logical environment per approved plan regardless of node count.
