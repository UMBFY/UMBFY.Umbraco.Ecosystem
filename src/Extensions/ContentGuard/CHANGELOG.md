# Changelog

All notable changes to UMBFY Content Guard will be documented in this file.

## [0.1.0] — Unreleased

### Added

- CG-00: Package foundation — project structure, composer, backoffice entry point, configuration, and test scaffolding.
- CG-01: Content Dependency Engine — scanner-based dependency discovery with built-in scanners for Content Picker, Multi-Node Tree Picker, Media Picker, Block List, Block Grid, and Rich Text (structured JSON only). Bounded traversal with configurable depth/element/result limits. Deterministic deduplication. Culture-aware scanning. Extensible via custom `IContentDependencyScanner` registration.
- CG-02: Dependency Index — durable NPoco projection of CG-01 edges (`umbfyContentGuardDependency` + meta table), source replacement semantics, reverse lookup by target key, rebuild with batching/cancellation/failure isolation, ContentSaved/MediaSaved lifecycle integration, source delete/recycle outbound cleanup, inbound edges retained on target removal for future broken-reference detection.
