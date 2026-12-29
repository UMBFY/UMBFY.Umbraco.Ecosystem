# Changelog

## Unreleased — V1 foundation (0.1.0-alpha.1)

- Register Inqivo with Umbraco and the UMBFY shared package registry.
- Expose non-secret foundation diagnostics; keep the registration-only preview visibly incomplete.
- Add idempotency, metadata, diagnostics and dependency-boundary tests for both supported Umbraco channels.

- Add native Inqivo navigation, a read-only Overview and a section-protected Umbraco Management API status endpoint.
- Build the Lit/Vite client through the existing npm workspace and RCL static-asset pipeline.

- Add opt-in validation-host integration and real browser smoke tests for allowed and denied Inqivo section access, anonymous status rejection, Overview navigation and screenshots on both Umbraco channels.

- Add the approved initial Forms persistence schema and package migration; validate actual host migration/replay and database constraints on both channels and both supported providers through CI.
- Preserve the INQ-01C real-host screenshots with source run and checksums.

- Add the internal versioned field model, validation and starter templates, scope-checked draft creation/editing/archiving, transactional publication and paginated version history. No new HTTP contract or grants.
- Add cross-root, stale-revision, concurrent publication, historical snapshot and native access regression tests to both database/provider channels.

This is not a published package. The internal Forms engine has no visual editor or public/management Forms API yet. Form rendering, submissions, workflows and leads are not implemented.
