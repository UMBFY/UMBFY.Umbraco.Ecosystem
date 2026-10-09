# Asset diagnostics

`AssetPipelineDiagnostics` exposes process-local counters (and `System.Diagnostics.Metrics` instruments):

- Compilations / failures, last duration, last CSS bytes
- Publishes / failures, write duration
- Cache hits/misses
- Rollbacks, recoveries
- Cross-node invalidations

Avoid high-cardinality labels (no per-revision metric dimensions). Suitable for future Design Studio screens without a new observability platform.
