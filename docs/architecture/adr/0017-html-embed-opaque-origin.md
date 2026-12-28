# ADR-0017: Third-party widget code runs only in an opaque-origin sandboxed frame (HTML Embed)

- **Status:** Accepted
- **Date:** 2026-10-25
- **Scope:** Starter Kit (refines ADR-0015; supersedes the "no raw HTML or script block" rule in `EMBED-CODE.md` 0.97)

## Context

Safe Embed (0.97) only puts an allow-listed `https` address in a frame, and Code Block only shows code. That covers
Google Maps, Calendly, Typeform and similar, but not the many widgets delivered as **script snippets**: weather,
review badges, booking and chat widgets, social embeds. Agencies need them on client sites. Running an editor's HTML
directly in the page would let any editor (or a compromised account) inject script with the site's origin: steal
sessions, read the backoffice, deface pages.

## Decision

- Add an **HTML Embed** block that runs the pasted HTML and scripts only inside an `<iframe srcdoc>` sandboxed with
  `allow-scripts allow-forms allow-popups allow-popups-to-escape-sandbox` and **never** `allow-same-origin` or
  `allow-top-navigation`. The frame has an opaque origin: no access to the site's cookies, storage, DOM or backoffice,
  no navigation of the page, no downloads.
- The editor's code appears in the page only HTML-encoded inside the `srcdoc` attribute; the renderer adds a tiny
  height reporter (`postMessage`) so "Fit content" frames size themselves. The page accepts the height only from its
  own frames' windows and clamps it.
- **Click to load** is the default (no third-party request or cookie before the visitor chooses), as for Safe Embed and Map.
- **Who:** a save that adds or changes HTML Embed code is refused unless the user is in
  `UMBFY:StarterKit:HtmlEmbed:EditorGroups` (default `admin`). **Kill switch:** `UMBFY:StarterKit:HtmlEmbed:Enabled`.
  It is a licensed block, so a plan can leave it out.
- Safe Embed remains the recommended choice for plain iframes from approved providers (stricter: allow-list).
- Code Block stays display-only.

## Consequences

- Widgets that need the parent page's origin (reading the page URL's cookies, `localStorage` under the site's origin,
  `top` navigation) do not work. They are the ones that would be unsafe; the docs say to use the provider's iframe
  address in Safe Embed instead, where one exists.
- Third-party content can still show misleading UI inside its own frame; the editor-group restriction and the visible
  "loads from …" notice are the controls for that.
- Sites that send a Content Security Policy: a `srcdoc` frame inherits it, so `script-src`/`frame-src` must allow the
  widget's hosts.

## Enforced by

- `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Marketing/EmbedCodeLayout.cs` (`HtmlEmbedLayout.Sandbox`, `Document`)
- `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Marketing/HtmlEmbedEditGuard.cs`
- `Sk101HtmlEmbedTests` (sandbox without `allow-same-origin`, encoding, attribute break-out, guard JSON scan)
