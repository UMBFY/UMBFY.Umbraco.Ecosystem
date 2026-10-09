# Changelog

## 0.9.0

- Production Umbraco schema architecture (schema installer v4): Document Type / Data Type folder trees under `UMBFY Starter Kit`; reusable native Data Types (Media Picker, Multi URL Picker, Block List collections, Dropdown variants, True/False, Integer/Decimal, Rich Text); UMBFY appearance editors (Color Token, Background, Typography, Spacing, Layout, Responsive, Button Style, Tracking); Button Group as Block List; Hero/Text Section/SK-07 marketing Element Types with Content/Items/Appearance/Responsive/Advanced tabs; non-destructive legacy field preservation (`buttonsJson`/`itemsJson`/`mediaUrl`) with structured replacements; schema validator; additive property upgrade on existing installs.

## 0.8.0

- SK-07: Content & marketing components — Feature Grid, Card Grid, Content+Media, CTA Banner, FAQ Accordion, Testimonials, Statistics, Logo Cloud, Pricing Table, Image Gallery, Icon List, Related Content, Video Embed (allow-listed), Tabs; reusable item models; marketing markup renderer; schema installer v3 with native Media/URL/RTE/Toggle fallbacks; `umbfy-tabs.js`; CleanHost marketing smoke.

## 0.7.1

- Fix: Block Grid demo data type now sets `EditorUiAlias` (`Umb.PropertyEditorUi.BlockGrid`) on create and repairs empty UI aliases on package-owned instances so authenticated document-workspace editing can load the Block Grid property editor UI.

## 0.7.0

- SK-06: Foundation & global components — Header, Navigation (incl. mobile drawer JS), Footer, Branding, Hero (5 variants), Section Container, Columns, Button Group (limits/shapes/alignment), Social Links, Breadcrumbs; site-scoped `ISiteConfigurationStore`; schema installer v2 (`umbfyHero`, site settings, SK-06 demo page); theme/CSS integration preserved.

## 0.6.1

- SK-05 hotfix: Block Grid data type provisioning falls back to `PropertyEditorCollection` when clean hosts have no existing Block Grid template data type.

## 0.6.0

- SK-05: Component Framework — extended `IComponentDescriptor`/registry/catalog/variants, content/settings separation, Block Grid Element Type provisioning (`umbfyTextSection` + settings), typed rendering context, Razor + markup Text Section vertical slice, AppearanceResolver + SK-04 stylesheet integration, Button Group + Link + tracking metadata contracts, safe HTML/a11y rendering, idempotent schema installer. Schema family `umbfy.starterkit.component-schema/1`.

## 0.5.0

- SK-04: production CSS asset pipeline — theme CSS compiler (scoped `--umbfy-*` tokens, button/component presets), deterministic minification, content-addressed immutable assets, versioned manifests, local storage with path safety, atomic prepare/activate publishing coordinated with Theme Engine, draft preview isolation, HTTP Cache-Control/ETag delivery, CDN base URL resolution, Umbraco distributed cache refresher, rollback/recovery, diagnostics. Schema `umbfy.starterkit.theme-asset-manifest/1`.

## 0.4.0

- SK-03: production property editors (theme, color, typography, spacing, layout, background, responsive, section appearance, button style, tracking), secured backoffice theme Management API, granular `IThemeMutationGate` with `BackofficeThemeMutationGate` as the production default (no permissive production path), property value schema `umbfy.starterkit.property-editor-value/1`.

## 0.3.0

- SK-02: production Theme Engine — multi-theme registry (built-in vs managed), parent-child inheritance with provenance, NPoco persistence + package migrations, site-scoped activation, draft/publish/archive revisions, optimistic concurrency, safe rollback, JSON import/export, light/dark/system color-scheme policy, component + button style presets, effective-theme caching/invalidation, interaction-tracking extension contracts. Package schema `umbfy.starterkit.theme/1`.

## 0.2.0

- SK-01: production design system — semantic colors (light/dark), typography roles, spacing/container/layout tokens, responsive overrides, radius/shadow/motion, appearance resolution, presets, deterministic namespaced CSS generation. Schema `design-tokens/1` remains additive/backward compatible with SK-00 documents.

## 0.1.0

- SK-00 foundation: design tokens, theme engine, component registry, composer registration, and packaging.
- SK-00.1: clean Umbraco baseline and isolated CMS validation hosts.
