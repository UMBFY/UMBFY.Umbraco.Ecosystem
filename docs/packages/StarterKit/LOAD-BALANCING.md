# Load balancing

Requirements for multi-node correctness:

1. Shared authoritative database (Theme Engine tables)
2. Shared asset store **or** replicated delivery of content-addressed objects
3. Distributed invalidation via Umbraco `ThemeAssetCacheRefresher` (`RefreshByPayload`)

Flow: Node A publishes → active pointer updates → refresher notifies peers → Node B clears active-reference caches → both resolve the same immutable CSS URL.

Process-local tests with shared storage simulate coordination; they are **not** a substitute for production multi-node validation with a real `IServerMessenger` transport.
