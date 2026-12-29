# Changelog

## Unreleased — V1 foundation (0.1.0-alpha.1)

- Register Inqivo with Umbraco and the UMBFY shared package registry.
- Expose non-secret foundation diagnostics; keep the registration-only preview visibly incomplete.
- Add idempotency, metadata, diagnostics and dependency-boundary tests for both supported Umbraco channels.

- Add native Inqivo navigation, a read-only Overview and a section-protected Umbraco Management API status endpoint.
- Build the Lit/Vite client through the existing npm workspace and RCL static-asset pipeline.

- Add opt-in validation-host integration and real browser smoke tests for allowed and denied Inqivo section access, anonymous status rejection, Overview navigation and screenshots on both Umbraco channels.

This is not a published package. Form rendering, submissions, workflows, leads and persistent schema are not implemented.
