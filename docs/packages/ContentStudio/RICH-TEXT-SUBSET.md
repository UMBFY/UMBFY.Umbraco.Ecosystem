# ContentStudio rich-text subset (M3.4)

> **Status:** Implemented policy for schema-driven generation output validation.
> Package version **0.3.6**. Raw model HTML is never stored; the package parses and re-serialises accepted markup.

## Allowed tags

`p`, `h2`, `h3`, `h4`, `ul`, `ol`, `li`, `strong`, `em`, `br`, `a`

## Allowed `a[href]` schemes

- `http:` / `https:`
- `mailto:`
- In-page `#fragment`
- Root-relative paths starting with `/` (not protocol-relative `//`)

## Rejected (whole field / whole output fails)

- `<script>`, `<style>`, `<iframe>`, `<object>`, `<embed>`, `<form>`, `<link>`, `<meta>`
- Event-handler attributes (`onclick=`, …)
- `javascript:` and `data:` URLs
- Any of the above remaining after attempted normalisation

## Normalisation

- Unknown tags are stripped; their text content is kept
- Allowed tags are lower-cased and re-emitted without arbitrary attributes (except safe `href` on `a`)
- Text nodes are HTML-encoded on re-serialise

## Short / long text

Plain-text primitives must not contain HTML markup (`<…>`). Violations reject the whole provider response.
