# CI baseline investigation (M3.10.6)

Investigated on baseline merge `54d134a2` / prior PR #421 runs on `feature/content-studio-m3-10-5-unified-ai-workspace-3f00` (commit `089b7442`) and monitored against `feature/ai-content-automation`.

## Observed failures (not Content Studio regressions)

### 1. `starter-kit-cms-validation` — Starter Kit stylesheet / sitemap / licensing asserts

Failing tests (representative):

- `HeaderDesignTests.Stylesheet_ImplementsEveryClass_AndStaysEquivalentWithoutChoices`
- `Sk075CountdownTests.Stylesheet_PhoneGrid_InlineWraps_MinimalSeparators_EndAlignedHeadings`
- `Sk073LogoCloudTests.Stylesheet_HeaderOverTheHero_ReadsWhatIsBehindIt`
- `StarterSitesTests.Sitemap_IsValidXml_WithEscapedUrls`
- `Sk099LicensingTests` (related kit packaging path)

**Cause:** CRLF vs LF line-ending mismatches on Windows CI runners reading repository stylesheets/sitemaps.  
**Content Studio relation:** none — PR #421 / M3.10.6 diffs do not touch Starter Kit sources.  
**Action:** separate corrective PR for Starter Kit / gitattributes / assert normalization. Do **not** fold into Content Studio 0.3.26.

### 2. `ci` job — Infrastructure SQLite backup file lock

Failing test:

- `UMBFY.Ecosystem.Infrastructure.Tests.ProductionOpsTests.Sqlite_backup_copies_file_and_surfaces_verify_failure_for_invalid_db`

**Cause:** Windows runner `IOException` — file in use by another process during backup/verify.  
**Content Studio relation:** none — same run reported ContentStudio.Tests **713/713** (0.3.25). Local 0.3.26 suite is **747/747** per channel after M3.10.6 language/mapping + discovery culture coverage.  
**Action:** separate Infrastructure flake fix (retry / unique temp paths / dispose handles). Do **not** fold into Content Studio 0.3.26.

## Content Studio signal

In the same CI runs that failed the jobs above, `UMBFY.Umbraco.ContentStudio.Tests` passed with zero failures. Local M3.10.6 validation: **747** U17 + **747** U18.
