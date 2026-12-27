# Known limitations

1. Content / media — supported, within the [limits](../operations/content.md#limits)
2. Application binary / NuGet deploy — not supported
3. Full database backup/restore — not supported
4. Domain CUD — not supported (needs site binding)
5. Composition standalone CUD — applied via owner types
6. Cloud hosting providers — architecture only, not live certified
7. Dual physical shared-DB Umbraco processes — fencing semantics validated; dual-process SQLite not automated
8. Live 5000-artifact scale — not measured
9. Marketplace screenshot `10-verification-results.png` — still pending from ENV-14
10. UMBFY Hub production deployment — out of scope
11. Public NuGet / Marketplace publish — requires explicit authorization
