# Compatibility

## Umbraco

| Version | Clean install | Live disposable proofs | Notes |
| --- | --- | --- | --- |
| 17.6.2 | PASS (restore/build) | Run `Validate-EnvironmentManager-Live.ps1 -Channel 17` | Declared supported |
| 18.1.1 | PASS | Primary live channel | Declared supported |

## Hosting (ENV-15 honesty)

| Provider | Architecture | Automated | Live certified |
| --- | --- | --- | --- |
| Docker disposable | Yes | Yes (local process) | Yes (disposable) |
| Azure App Service | Compatible | No | **No** |
| AWS EC2/ECS | Compatible | No | **No** |
| Google Cloud | Compatible | No | **No** |
| IIS / ARR | Compatible | No | **No** |
| NGINX | Compatible | No | **No** |
| Kubernetes | Compatible | No | **No** |
| Shared hosting | Limited | No | **No** |

Unverified providers must not be marketed as certified.
