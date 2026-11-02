# Hosting compatibility

Evidence-based matrix from ENV-13 production hardening. **Architectural compatibility ≠ live cloud certification.**

| Platform | Connection | Snapshot | Promotion | Recovery | Multi-node | Live proof |
| --- | --- | --- | --- | --- | --- | --- |
| [Azure](azure.md) | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| [AWS](aws.md) | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| [Google Cloud](google-cloud.md) | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| [IIS / ARR](iis-arr.md) | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| [NGINX](nginx.md) | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| [Docker](docker-kubernetes.md) | PASS | PASS | PASS | PASS | PASS (disposable) | PASS (disposable) |
| [Kubernetes](docker-kubernetes.md) | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| Dedicated / VPS | PASS (protocol) | PASS | PASS | PASS | PARTIAL | NOT TESTED |
| [Shared hosting](shared-hosting.md) | PARTIAL | PARTIAL | PARTIAL | PARTIAL | BLOCKED | NOT TESTED |

Core promotion uses the authenticated Environment Manager protocol. No Azure/AWS/GCP SDK is required.
