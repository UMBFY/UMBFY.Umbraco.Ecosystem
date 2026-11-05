# Human release checklist — UMBFY.Umbraco.Collaboration 1.0.1

Owner-only. **Do not publish** until every box is explicitly approved.

- [ ] Collaboration 1.0.1 merged to `develop` and CI green
- [ ] Version bump to `1.0.1` approved (csproj + client package JSON + CHANGELOG + release notes)
- [ ] `develop` promoted to `main`
- [ ] Release notes approved ([RELEASE-NOTES-v1.0.1.md](RELEASE-NOTES-v1.0.1.md))
- [ ] Artifact record approved ([RELEASE-ARTIFACT.md](RELEASE-ARTIFACT.md))
- [ ] **Shared 1.0.0** published to nuget.org first (`Shared/v1.0.0`)
- [ ] Nuspec has `UMBFY.Umbraco.Shared` `[1.0.0,2.0.0)` and **no** `UMBFY.Umbraco.Hub`
- [ ] nuget.org Trusted Publishing policy confirmed
- [ ] **Explicit human approval to publish** — then push tag `Collaboration/v1.0.1`

See [RELEASE-1.0.1-COLLABORATION-CONTENTGUARD.md](../../../docs/publishing/RELEASE-1.0.1-COLLABORATION-CONTENTGUARD.md) for the dual-package sequence. **Do not publish Hub.**
