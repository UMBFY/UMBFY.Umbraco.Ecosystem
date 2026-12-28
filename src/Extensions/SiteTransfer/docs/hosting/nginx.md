# NGINX

| Concern | Status |
| --- | --- |
| Protocol path | Architectural PASS |
| Multi-node | PARTIAL |
| Live cloud proof | **NOT TESTED** |

## Guidance

- TLS termination at NGINX is fine; configure upstreams to healthy nodes
- Do not assume heartbeat membership equals full upstream membership
