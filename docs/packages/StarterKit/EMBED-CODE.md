# Safe Embed and Code Block (0.97)

| Block | Content alias | Settings alias | Layout rule | Block group |
| --- | --- | --- | --- | --- |
| Safe Embed | `umbfyEmbed` | `umbfyEmbedSettings` | `EmbedLayout` + `IUmbfyEmbedPolicy` | Media |
| Code Block | `umbfyCodeBlock` | `umbfyCodeBlockSettings` | `CodeLayout` | Content |

There is no "raw HTML" or "script" block, and there won't be. Third-party widgets go through Safe Embed and code
samples through Code Block. Neither can run an editor's script on the site.

## Safe Embed

Puts a page from an approved provider in a sandboxed frame. Examples: a Calendly booking calendar, a Google, Microsoft
or Typeform form, a Power BI dashboard or a Figma prototype.

### What editors paste

**Embed Address or Code** accepts either:

- **an `https` address**, e.g. `https://calendly.com/harbor/intake`; or
- **the provider's embed code.** Only the first iframe's `src` is kept. Every other attribute (`onload`, `style`, …),
  every `<script>` and all surrounding markup is dropped.

The address is shown only if:

1. it is a valid absolute `https` address;
2. it has no user name or password; and
3. its host is approved.

Otherwise the block is **not shown to visitors**. In backoffice preview, editors see why, e.g. "evil.example is not an
approved embed host. A developer can add it to UMBFY:StarterKit:Embed:AllowedHosts in appsettings."

**Frame Title** names the frame for screen readers (default: the heading).

### Approved hosts (`UMBFY:StarterKit:Embed`)

```json
"UMBFY": { "StarterKit": { "Embed": {
  "AllowedHosts": [ "widgets.example.com", "*.partner.example" ],
  "IncludeDefaultHosts": true
} } }
```

- **Built in:**
  - **Scheduling and forms:** calendly.com, docs.google.com, forms.office.com, forms.microsoft.com, `*.typeform.com`,
    tally.so.
  - **Maps:** www.google.com, maps.google.com, www.openstreetmap.org.
  - **Video and audio:** www.youtube-nocookie.com, player.vimeo.com, open.spotify.com, w.soundcloud.com.
  - **Code playgrounds:** codepen.io, codesandbox.io, stackblitz.com.
  - **Collaboration and data:** airtable.com, www.figma.com, embed.figma.com, miro.com, www.loom.com, app.powerbi.com,
    datawrapper.dwcdn.net.
- **Patterns:** `*.example.com` matches sub-domains, not `example.com` itself.
- **Strict mode:** `IncludeDefaultHosts: false` approves only your own list.
- **Content Security Policy:** sites that send a CSP must also allow the hosts in `frame-src`.

### The frame

`<iframe>` attributes:

- `sandbox="allow-scripts allow-same-origin allow-forms allow-popups allow-popups-to-escape-sandbox allow-presentation"`.
  Forms and booking widgets need scripts and forms. The frame can still never navigate the page, download files or
  run in the page's own origin.
- `allow="fullscreen; encrypted-media; picture-in-picture"`.
- `referrerpolicy="strict-origin-when-cross-origin"`.
- `loading="lazy"` and a `title`.

**Loading:**

- **Click to load (default):** a placeholder ("This content loads from calendly.com when you choose to show it."), a
  **Show content** button and an **Open in a new tab** link. The frame waits in an inert `<template>` until the click
  (`umbfy-embed.js`, shared with the Map block), so nothing loads from the provider and no third-party cookies are set
  before the visitor chooses. After the click, focus moves into the frame.
- **Load automatically:** the frame loads straight away, still lazily.

### Styles and settings

| Style | Name | What it does |
| --- | --- | --- |
| `contained` | Centred (default) | Heading, frame (up to 56rem wide) and buttons centred. |
| `wide` | Page Width | The frame across the page width. |
| `split` | Text Beside | Heading, description and buttons beside the frame (above it on phones). |

| Setting | Choices |
| --- | --- |
| Size | Widescreen 16:9 (default), Classic 4:3, Square, Cinema 21:9, or a fixed height: short (25rem), medium (37.5rem), tall (50rem) for forms and calendars that scroll inside |
| Loading | Click to load (default), Load automatically |

## Code Block

Shows code as text, for developer docs, integration instructions and snippets for clients to copy. The code is
**never run**:

- every line is HTML-encoded, so `<script>` shows as text;
- nothing is parsed or highlighted on the server or in the browser.

| Field | Notes |
| --- | --- |
| Code | Shown exactly as typed: indentation kept, line endings normalised, blank lines at the start and end removed, at most 20,000 characters. |
| Language | Plain text, HTML, CSS, JavaScript, TypeScript, JSON, C#, Razor, XML, SQL, Shell, PowerShell, YAML, Python, PHP, Markdown. Shown above the code and added as a `language-*` class, so a site can add its own highlighter. |
| File Name | Optional, shown above the code (e.g. `Program.cs`). |
| Line Numbers | Numbers every line. They come from CSS, so they are never selected or copied. |
| Wrap Long Lines (Design) | Wraps instead of scrolling sideways. |

- **Copy:** copies the code exactly as written (`umbfy-code.js`). It uses the Clipboard API on https sites and falls back
  to `execCommand("copy")` elsewhere. The button says "Copied" for two seconds, and a status line announces it to screen
  readers. Without scripts the button is hidden and the code can be selected.
- **Keyboard:** the code area takes keyboard focus (so long lines can be scrolled with the keyboard) and is labelled
  with the file name and language.

| Style | Name |
| --- | --- |
| `dark` | Dark Panel (default) |
| `light` | Light Panel (tinted with the theme's primary colour) |
| `split` | Text Beside Code (dark panel) |

## Visitor texts (Translation › Umbfy.Forms)

| Key | Default |
| --- | --- |
| `Umbfy.Forms.EmbedShow` | Show content |
| `Umbfy.Forms.EmbedNotice` | This content loads from {0} when you choose to show it. |
| `Umbfy.Forms.EmbedOpen` | Open in a new tab |
| `Umbfy.Forms.CodeCopy` | Copy |
| `Umbfy.Forms.CodeCopied` | Copied |

## Schema (additive)

- **Element types:** `umbfyEmbed` (`…0007-…045`), `umbfyEmbedSettings` (`…046`), `umbfyCodeBlock` (`…047`) and
  `umbfyCodeBlockSettings` (`…048`).
- **Data types:** `UMBFY - Embed Size` (`…5555-…042`), `UMBFY - Embed Loading` (`…043`) and `UMBFY - Code Language`
  (`…044`).
- **Scripts:** `umbfy-code.js` is added to `@Html.UmbfyScripts()`.

## Verified

On the test host, published blocks on Harbor Physio's home page were checked at 390px and 1280px in every style.

**Safe Embed:**

- **Pasted embed code:** a Calendly snippet with `onload` and a `<script>` became only the iframe `src`.
- **Click to load:** no request to Calendly before Show content; after it, the sandboxed frame loaded and took focus.

**Code Block:**

- **Escaping:** the code, including `<script>alert(…)</script>`, rendered as text, and no dialog opened.
- **Copy:** put exactly the original code on the clipboard and announced "Copied".
- **Layout:** no sideways overflow.
