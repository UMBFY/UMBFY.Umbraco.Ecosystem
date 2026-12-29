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

This is not a published package. The Forms schema has no runtime write store or editor yet. Form rendering, submissions, workflows and leads are not implemented.
