# AWS

| Concern | Status |
| --- | --- |
| EC2 / ECS protocol path | Architectural PASS |
| Multi-node | PARTIAL |
| Live cloud proof | **NOT TESTED** |

## Guidance

- Shared database across load-balanced nodes
- Terminate TLS at the edge; peer URLs remain HTTPS
- Enable `AllowPrivateNetworkEndpoints` only when private VPC endpoints are required
- No AWS SDK is required for schema promotion
