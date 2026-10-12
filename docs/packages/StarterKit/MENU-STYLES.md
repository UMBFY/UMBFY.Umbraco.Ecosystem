# Menu Design and structured mega menus (0.20.0, SK-08.4.4)

Dropdowns and mega menus are styled with **Menu Design** and laid out per menu entry. The menu content
schema is unchanged apart from a few optional fields. All menus use the same SK-08.2 navigation:
automatic and **Menu** nodes (Simple Menu Links on the settings is retired in 0.32.0 when unused).

Two starter sites show the range:

| Site (kit) | Menu |
| --- | --- |
| SaaS (e.g. CampCo) | **Floating** style. The *Product* entry is a mega menu with two columns under the category headings *Platform* and *Proof*, plus a featured panel (image, title, text, "Book a demo" button). |
| Agency (e.g. UMBFY Studio) | **Minimal** style: flat service dropdowns with no shadow or border, underlined on hover. |

## 1. Where it is set

```
Menu Design:  the Menu node's Menu Design  →  the header's main Menu's Menu Design  →  the theme
```

- Since 0.32.0 **Menu Design lives on the Menu only** (Design tab). The website-wide Menu Design on the settings
  moved onto the Menu the website header uses during the upgrade.
- For the automatic menu, use a **Menu without entries**: it still lists the pages, and carries the design.
- A Menu picked by a header block without its own design uses the header's main Menu's design.
- Every option starts on **Default**, which keeps the theme's look:
  - `--umbfy-dropdown-radius`, `--umbfy-dropdown-shadow` and the motion tokens from the Theme Designer;
  - otherwise the chosen Style's value. The editor shows what Default means for the current Style.
- Menu Design styles the desktop dropdowns and mega menus only. The phone menu keeps its accordion look.

## 2. Menu Design (`menuDesign`)

The value is a small JSON object of choices, stored with the **Menu Designer** editor (`Umbraco.Plain.Json`).

- Unknown options and values are dropped on read (`MenuDesign.Parse`), so a stored value can never inject CSS.
- **Reset all to default** clears it.

| Option | Choices | Effect |
| --- | --- | --- |
| `preset` (Style) | `compact`, `spacious`, `rounded`, `bordered`, `floating`, `minimal` | A starting point for the options below |
| `width` | `narrow`, `standard`, `wide` | Dropdown width: 11 / 14 / 20 rem |
| `padding` | `tight`, `standard`, `roomy` | Padding of dropdowns and mega panels |
| `itemGap` | `tight`, `standard`, `loose` | Space between entries |
| `background` | `surface`, `subtle`, `brand`, `dark` | `brand` and `dark` turn text, icons and headings light |
| `border` | `none`, `thin`, `accent` | `accent` is a brand-coloured top border |
| `radius` | `none`, `small`, `medium`, `large` | Corners of the panel |
| `shadow` | `none`, `subtle`, `soft`, `elevated`, `floating` | Drawn even on a flat theme (shadow tokens `none`): an explicit choice wins over the theme |
| `iconSpacing` | `tight`, `standard`, `loose` | Space between an entry's icon and its text |
| `hover` | `tint`, `underline`, `accent`, `text` | Hovered/focused entry: tinted background, underline, side bar, or colour only |
| `active` | `bold`, `underline`, `tint`, `accent` | The entry of the current page |
| `animation` | `none`, `fade`, `slide`, `scale` | Opening; visitors with `prefers-reduced-motion` always get none |

| Style | Look |
| --- | --- |
| Compact | Narrow, tight padding and entries |
| Spacious | Wide, roomy padding and entries |
| Rounded | Large corners, rounded entries with a tinted hover |
| Bordered | Thin border, small corners, no shadow |
| Floating | Medium corners, a large shadow, offset `0.5rem` below the menu, slides in |
| Minimal | No border, no shadow, underline on hover |

## 3. Mega menu options (per menu entry)

On a menu entry with **Show as Mega Menu** switched on, the **Mega Menu** tab offers:

| Field | Alias | Effect |
| --- | --- | --- |
| Columns | `megaColumns` | Automatic, 2, 3 or 4 columns |
| Width | `megaWidth` | *Aligned to the page* (container) or *Full width* (edge to edge, content still aligned with the page) |
| Featured Title / Text | `featuredTitle`, `featuredText` | A featured panel at the end of the mega menu |
| Featured Image | `featuredImage` | Optional image in the featured panel |
| Featured Link | `featuredLink` | The featured panel's button (label from the link, otherwise "Learn more") |

- **Category headings:** a dropdown link with **Category Heading** switched on (`isHeading`) becomes a
  heading. The links after it, up to the next heading, form its group. Headings are labels, never links,
  and are ignored on top-level entries.
- The featured panel appears only with a title or a link. Unsafe links are dropped as everywhere else.
- Columns are clamped to 2–4. The options apply to top-level mega entries that have dropdown links.

## 4. How it renders

- **Markup.** `FoundationMarkupRenderer` adds `umbfy-menu--{option}-{value}` classes to the desktop
  `<nav>`, only for choices that were made. Mega entries get:
  - `umbfy-mega--cols-N`, `umbfy-mega--full` and `umbfy-mega--featured`;
  - `umbfy-mega--rows-N`, so the featured panel spans the grouped rows.
  - Groups render as:

    ```html
    <li class="umbfy-mega__group">
      <span class="umbfy-mega__heading" id="…-gN">…</span>
      <ul class="umbfy-mega__links" aria-labelledby="…-gN">…</ul>
    </li>
    ```

- **CSS variables.** The classes set `--umbfy-menu-*` variables:
  - `width`, `padding`, `item-py`/`item-px`, `bg`, `fg`, `border`, `radius`, `shadow`, `offset`, `from`, `icon-gap`, `mega-padding`.
  - The existing dropdown rules read them, falling back to the previous values.
  - Menus without choices render byte-identically, and their computed styles are unchanged.
- **Full width.** `.umbfy-header__inner:has(.umbfy-mega--full)` is made static, so the panel spans the
  window, and its padding re-aligns the content with the page container.
- **Images load late.** The featured image is rendered with `data-umbfy-src` / `data-umbfy-srcset` and a
  `<noscript>` fallback. `umbfy-mobile-nav.js` swaps it in the first time its menu opens. It never loads in
  the phone menu, where the image is hidden; the title, text and button stay.

## 5. Accessibility

Dropdowns keep the SK-08.2 disclosure pattern for every style. Verified in a browser on the two
starter sites:

- **Pointer:** hover opens, with a bridge across the Floating offset; leaving closes after 200 ms.
- **Click and touch:** click or tap toggles; a click or tap outside closes.
- **Keyboard:** Enter and Space toggle. Tab walks the links and the featured button. Tabbing out
  closes the menu. Escape closes it and returns focus to its button.
- **Reduced motion:** no opening animation.
- **Category headings** label their link lists (`aria-labelledby`). The featured image is decorative (`alt=""`).
