# Map & Location (0.96)

| Content alias | Settings alias | Layout rule | Block group |
| --- | --- | --- | --- |
| `umbfyMap` | `umbfyMapSettings` | `MapLayout` | Media |

A map with the place's details, for contact pages, local businesses and offices. It can also run as a full-width
banner across a page.

- **Providers:** OpenStreetMap (default) or Google Maps.
- **Loading:** nothing loads from the provider until the visitor presses **Show map**.

## Styles

| Style | Name | What it does |
| --- | --- | --- |
| `split` | Map Beside Details (default) | Heading, address, contact details, opening hours and buttons on one side, the map on the other. Stacked on phones. |
| `split-reverse` | Map First | The map on the left, the details on the right. The details still come first in the markup and on phones. |
| `banner` | Map Banner | The map across the full width of the page (edge to edge, no section padding), with the heading and details on a card over it. On phones the card sits under the map. |
| `overlay` | Map with Card | The map in the page width, with the details on a card over its lower corner (under it on phones). |
| `stacked` | Map Above Details | The map, then the details in columns underneath. |
| `map-only` | Map Only | The heading, description and map; buttons under the map. |

In Map Banner and Map with Card, the map grows when the card is taller, so the card never spills over the map's edge.
On dark backgrounds the card switches to the dark surface.

## Content

| Field | Tab | Notes |
| --- | --- | --- |
| Heading, Description, Buttons | Content | As on other blocks. |
| Location Name | Location | Shown above the address. Also the map's name for screen readers ("Map: …"). |
| Address | Location | One line per row. Google can find the place from the address alone. |
| Coordinates | Location | `latitude, longitude` in decimal degrees, e.g. `51.9225, 4.47917`. Separated by a comma, semicolon or space; anything else, or values off the globe, is ignored. OpenStreetMap needs them; Google uses them before the address. |
| Phone, Email | Location | Become `tel:` and `mailto:` links. A value that is not a phone number or an email address is left out. |
| Opening Hours | Location | One line per row. |
| Get Directions Button | Location | On by default. Opens the provider's route planner in a new tab. |

The block shows when it has a heading, coordinates or any detail.

## Settings (Design tab)

| Setting | Choices | Default |
| --- | --- | --- |
| Map Provider | OpenStreetMap, Google Maps | OpenStreetMap |
| Zoom | Street (17), Neighbourhood (15), City (13), Region (10) | Neighbourhood |
| Map Height | Short (18rem), Medium (26rem), Tall (36rem); phones use 80% | Medium |
| Loading | Click to load, Load automatically | Click to load |

## Privacy and security

- **Click to load (default):**
  - The page holds a placeholder with a short notice, a **Show map** button and an **Open in …** link.
  - The iframe sits inside an inert `<template>`. Nothing is requested from OpenStreetMap or Google until the visitor
    presses Show map, so the page stays fast and needs no cookie consent for the map.
  - On click, `umbfy-embed.js` swaps the template in and moves focus to the map.
  - Without JavaScript the link still opens the place on the provider's site.
  - The script is shared with the Safe Embed block (0.97).
- **Provider URLs:** built on the server from validated coordinates and the URL-encoded address. Only the two providers
  are allowed, and editors never type a URL. The iframe has:
  - `sandbox="allow-scripts allow-same-origin allow-popups allow-popups-to-escape-sandbox"`;
  - `referrerpolicy="strict-origin-when-cross-origin"`;
  - `loading="lazy"`;
  - a `title`.
- **Content Security Policy:** a site with a CSP needs these hosts in `frame-src`:
  - `https://www.openstreetmap.org`
  - `https://maps.google.com`
  - `https://www.google.com`
- **Encoding:** every editor text is HTML-encoded.

## Visitor texts (translatable)

Translation › Umbfy.Forms, next to the form texts:

| Key | Default |
| --- | --- |
| `Umbfy.Forms.MapShow` | Show map |
| `Umbfy.Forms.MapNotice` | The map loads from {0} when you choose to show it. |
| `Umbfy.Forms.MapOpenIn` | Open in {0} |
| `Umbfy.Forms.MapDirections` | Get directions |
| `Umbfy.Forms.MapOpeningHours` | Opening hours |

`{0}` is replaced with the provider's name. A translation with a broken `{…}` is shown as written. The Google map uses
the page's language.

## Schema (additive)

- **Element types:**
  - `umbfyMap` (key `…0007-…043`) and `umbfyMapSettings` (key `…0007-…044`).
  - They get the shared heading and chrome compositions and Design & Motion, and are added to the page Block Grid in
    the Media group.
- **Data types:** `UMBFY - Map Provider` (`…5555-…03e`), `UMBFY - Map Zoom` (`…03f`), `UMBFY - Map Height` (`…040`) and
  `UMBFY - Map Loading` (`…041`).
- **Get Directions Button:** uses the shared "Toggle (on by default)" data type.

## Verified

On the test host, a published Map block on Harbor Physio's home page was checked in every style at 390px and
1280px:

- **Layout:** no sideways overflow; Map Banner is the full page width; the cards in Map Banner and Map with Card stay
  inside the map.
- **Click to load:**
  - no request to the provider before **Show map**;
  - after it, the iframe replaces the placeholder and takes focus.

## Several locations on one page (#271)

One Map block shows one place. A page that lists branches uses one block per branch, which is how the starter
sites and the Component Showcase do it: each gets its own name, address, opening hours, directions button and
buttons.

There is no multi-marker map, deliberately. Pins on one map need the provider's JavaScript API or a static-map
service, and both mean this package would be calling a third party from a render path, with a key to manage and
a cookie banner to go with it. ADR-0015 rules that out, and click-to-load exists precisely so a map costs a
visitor nothing until they ask for it. If a customer needs clustered pins on a single canvas, that is a V2
conversation about an optional, licensed provider integration, not a change to this block.

## Automated acceptance (#271)

QA suite `17-maps-and-embeds` proves the privacy promise in a browser rather than in a unit test. Provider
requests are intercepted and aborted, so the suite itself never calls Google or OpenStreetMap; what it measures
is whether the page tried to.

- Nothing is requested from the provider before **Show map**, and the frame is not in the page either.
- The button takes keyboard focus and responds to Enter.
- Pressing it puts exactly one frame in the page and does reach the provider.
- Every frame carries a title, `loading="lazy"`, `referrerpolicy="strict-origin-when-cross-origin"` and a
  sandbox.
- Without scripts, the "Open in ..." link is there and carries `rel="noopener"`.

**Result:** 16/16 at 1440, 768 and 390 on a real Umbraco 18 host and again on a real Umbraco 17 host,
2026-12-21, package 0.104.0.
