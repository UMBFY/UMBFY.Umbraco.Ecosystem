# Human release checklist — UMBFY.Umbraco.ContentGuard 1.0.0

Owner-only. **Do not publish** until every box is explicitly approved.

- [ ] Listing / README / marketplace metadata PR merged
- [ ] Version bump to `1.0.0` approved (csproj + client package JSON + CHANGELOG + release notes)
- [ ] Package branch promoted and validated on `main`
- [ ] Release notes approved ([RELEASE-NOTES-v1.0.0.md](RELEASE-NOTES-v1.0.0.md))
- [ ] Marketplace metadata approved (`umbraco-marketplace.json`)
- [ ] Screenshots added (or consciously deferred)
- [ ] U17 customer install gate PASS
- [ ] U18 customer install gate PASS
- [ ] Security / auth-aware behavior spot-check PASS
- [ ] nuget.org Trusted Publishing policy confirmed
- [ ] Repo public (or public PackageProjectUrl host) for Marketplace JSON fetch
- [ ] **Explicit human approval to publish** — then push tag `ContentGuard/v1.0.0`

See [RELEASE-PLAN.md](RELEASE-PLAN.md) for the full sequence.
