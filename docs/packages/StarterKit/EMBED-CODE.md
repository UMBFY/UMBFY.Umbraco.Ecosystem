# Safe Embed, HTML Embed and Code Block (0.97, HTML Embed 0.101)

| Block | Content alias | Settings alias | Layout rule | Block group |
| --- | --- | --- | --- | --- |
| Safe Embed | `umbfyEmbed` | `umbfyEmbedSettings` | `EmbedLayout` + `IUmbfyEmbedPolicy` | Media |
| HTML Embed (0.101) | `umbfyHtmlEmbed` | `umbfyHtmlEmbedSettings` | `HtmlEmbedLayout` + `HtmlEmbedEditGuard` | Media |
| Code Block | `umbfyCodeBlock` | `umbfyCodeBlockSettings` | `CodeLayout` | Content |

Which one to use:

| You have | Use |
| --- | --- |
| A provider's **iframe** (Google Maps "Embed a map", Calendly, Typeform, YouTube, Power BI…) | **Safe Embed**: paste the iframe code or its address |
| A provider's **script snippet** (weather widget, review badge, booking or chat widget) | **HTML Embed** (administrators): runs in an isolated frame |
| Code to **show** visitors (docs, instructions) | **Code Block**: never run |

No block ever runs an editor's script in the site's own pages ([ADR-0017](../../architecture/adr/0017-html-embed-opaque-origin.md)).

### Google Maps

In Google Maps, **Share › Embed a map › Copy HTML**, then paste the whole `<iframe …>` into Safe Embed's **Embed
Address or Code**. Only its `https://www.google.com/maps/embed?…` address is kept. For a styled map with address,
opening hours and directions, use the **Map & Location** block instead.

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

## HTML Embed (0.101)

Runs a provider's widget code, scripts included, for widgets that have no plain iframe: weather, review badges,
booking and chat widgets, social posts.

| Field | Notes |
| --- | --- |
| HTML and Scripts | The provider's snippet exactly as given, up to 50,000 characters (`MaxLength`). |
| Frame Title | Names the frame for screen readers (default: the heading). |
| Size (Design) | **Fit content** (default): the frame takes the widget's height. Or a Safe Embed shape / fixed height. |
| Loading (Design) | Click to load (default) or Load automatically. |

Styles: Centred, Page Width, Text Beside (as Safe Embed).

**Isolation.** The code runs in `<iframe srcdoc>` with
`sandbox="allow-scripts allow-forms allow-popups allow-popups-to-escape-sandbox"` and **without** `allow-same-origin`,
so it has an opaque origin of its own:

- it cannot read the site's cookies, `localStorage`, pages or the backoffice, and cannot navigate the page or download
  files;
- links open in a new tab;
- a widget that needs the site's own origin (rare) will not work. Use its iframe address in Safe Embed if it has one.

The editor's code is never part of the page markup: it is HTML-encoded inside the `srcdoc` attribute. For Fit content
the frame reports its height with `postMessage`; `umbfy-embed.js` only accepts it from the page's own HTML Embed frames
and clamps it (60–4,000 px).

**Click to load** names the hosts the code loads from, e.g. "This content loads from forecast7.com, weatherwidget.io
when you choose to show it", so nothing is requested from a third party before the visitor chooses.

**Who may add it** (`UMBFY:StarterKit:HtmlEmbed`):

```json
"UMBFY": { "StarterKit": { "HtmlEmbed": {
  "Enabled": true,
  "EditorGroups": [ "admin" ],
  "MaxLength": 50000
} } }
```

- A save that **adds or changes** HTML Embed code is refused unless the user is in `EditorGroups` (group aliases).
  Other editors can still move, hide or delete the block and edit its heading and description.
- Saves with no backoffice user (starter-site import, code) are trusted.
- `Enabled: false` hides every HTML Embed on the site; preview explains why.
- It is a licensed block (`umbfy.component.html-embed`), so a plan can leave it out.
- **Content Security Policy:** a `srcdoc` frame inherits the page's CSP; sites that send one must allow the widget's
  hosts in `script-src` / `frame-src`.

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
- **Data types:** `UMBFY - Embed Size` (`…5555-…042`), `UMBFY - Embed Loading` (`…043`), `UMBFY - Code Language`
  (`…044`) and `UMBFY - HTML Embed Size` (`…045`, 0.101).
- **0.101:** `umbfyHtmlEmbed` (`…0007-…04c`) and `umbfyHtmlEmbedSettings` (`…04d`).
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

## Automated acceptance (#272)

QA suite `17-maps-and-embeds` checks on a rendered page what the unit tests check on a string:

- A Safe Embed names the host it would call (`data-umbfy-embed-host`) before the visitor connects to it, shows
  the notice, and puts no frame in the page until the button is pressed. The frame that then appears has a
  title and a sandbox.
- An HTML Embed renders through `srcdoc` in a frame whose sandbox **withholds `allow-same-origin`**. That is
  what stops an editor's script reading this website's cookies, calling the backoffice or rewriting the page
  around it; the test fails if `allow-same-origin` ever appears there.
- None of these pages carries inline script that calls `alert(` or `document.write`, an inline event handler
  (`onclick`, `onerror`, `onload`) or a `javascript:` link. Editor content never becomes executable code on
  this origin.

**Result:** 16/16 at 1440, 768 and 390 on a real Umbraco 18 host and again on a real Umbraco 17 host,
2026-12-21, package 0.104.0.

Who may paste HTML is configuration, not markup: `UMBFY:StarterKit:HtmlEmbed:EditorGroups` defaults to
`admin`, so an ordinary editor can move, hide, delete or re-head an HTML Embed block but a save that changes
its HTML is refused. `UMBFY:StarterKit:HtmlEmbed:Enabled` turns the block off for a whole installation.
