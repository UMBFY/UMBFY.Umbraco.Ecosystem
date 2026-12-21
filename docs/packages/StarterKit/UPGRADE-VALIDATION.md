# Upgrading a site that is already live

The clean-host checks in [CLEAN-VALIDATION.md](CLEAN-VALIDATION.md) install into an empty database. This one
answers the question an agency actually asks before it takes a package update: *what happens to a website that
is already built, published and being edited?*

ADR-0011 promises an additive schema — fixed GUID keys, `EnsureMissingPropertiesAsync`, nothing deleted on
upgrade. This is how that promise is tested against real content, on both Umbraco channels (#266).

## What the run does

```bash
# the build the customer is on
git worktree add /tmp/sk-old <commit>
cd /tmp/sk-old && ln -s <repo>/node_modules node_modules
pwsh -NoProfile -File scripts/Pack-Extension.ps1 -Name StarterKit -Version 0.100.0

# the upgrade, on a disposable host
pwsh -NoProfile -File scripts/Validate-StarterKitContentUpgrade.ps1 \
  -Channel 18 -FromNupkg artifacts/starter-kit/upgrade-from/UMBFY.Umbraco.StarterKit.0.100.0.nupkg
```

1. The earlier Starter Kit is installed into a disposable host **over HTTPS**, so the backoffice can actually
   be signed in to — an HTTP host reports `RuntimeLevel.Run` and still refuses every sign-in, because the
   OpenIddict endpoint will not issue a token over plain HTTP.
2. A website is created through the same API the Starter Sites dashboard calls, the page under test is
   published, and then edited again and saved — so it carries **unpublished changes** and a version history.
   A snapshot records every document, the draft, the published front end and the version count.
3. The host is stopped. The current build is installed **over the same database** and the host starts again.
4. The run then proves, in this order: the schema stamp moved on and the package recorded a successful
   upgrade; no document type and no property was removed; every website is still there; every document
   survived; the unpublished edit survived; the front end still serves the *published* version, not the
   draft; the version history survived; and the page can still be **rolled back** to a version that predates
   the upgrade.

Evidence lands in `artifacts/starter-kit/upgrade/<run>/`: `report.json`, the inventory before and after, the
host logs, and screenshots of the content tree before the upgrade, after it, and after the rollback.

Credentials come from `UMBFY_SK001_ADMIN_EMAIL` / `UMBFY_SK001_ADMIN_PASSWORD` and are never written to the
report. Nothing outside `artifacts/starter-kit` and the host's own disposable scratch is touched, and no
development or production database is opened.

## Last run

Umbraco **18.4.0** and **17.9.0**, 21 December 2026, branch `feature/starterkit-v1-final-qa`
(`7ad15d90`), upgrading `0.100.0` (source `b02d6698…`, Starter Kit schema `site-builder-v55`) to `0.103.0`
(source `55b0edbc…`, `site-builder-v59`). **9 of 9 steps passed on each channel.**

| What | Result |
| --- | --- |
| Schema stamp | `…site-builder-v55…` → `…site-builder-v59…` |
| The package's own record | `{"Success":true,"Changes":42}` |
| Document types | 143 before, 143 after, none removed |
| Properties | 1326 before, 1326 after, none removed |
| Websites | 2 content roots before and after |
| Documents | 17 before, none lost |
| Unpublished edit | survived (page name and `metaDescription`) |
| Published front end | 200, still the published version, no draft text |
| Version history | 2 versions, unchanged |
| Rollback to a pre-upgrade version | restored the page |

Two things the numbers say and the headline does not:

- **No property was added either.** Between `v55` and `v59` the work was in data types, property editors and
  the native theme tabs rather than in new document-type properties, so an unchanged property count is the
  right answer here, not a sign that the upgrade did nothing. What proves the upgrade ran is the stamp and
  the package's own record of 42 changes.
- **Culture-specific values are not covered.** The Starter Kit's document types do not vary by culture yet,
  so there is no variant value to migrate. That stays open until they do.
