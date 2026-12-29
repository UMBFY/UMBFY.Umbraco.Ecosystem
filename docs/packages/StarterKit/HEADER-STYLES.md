# Header styles and Header Design (0.19.0, SK-08.4.3)

Headers are configured on **Header** nodes in a website's **Navigation** folder; the website uses the one picked
under Settings › Header & Menu › **Website Header** (0.32.0), and a page can pick another on its Layout tab.

- **Header Style** picks a preset.
- **Header Design** fine-tunes it with fixed choices.
- **Custom Header Layout** (0.29.0) builds the header from rows of blocks instead; see
  [HEADER-BUILDER.md](./HEADER-BUILDER.md).

The same page and menu data render under every style, using one navigation implementation.

## 1. Header Styles (presets)

| Style (id) | Picker label | Look |
| --- | --- | --- |
| Classic (`standard`) | Standard | Logo left, menu right, buttons at the end. The default. |
| Floating (`floating`) | Floating | A rounded bar floating `1rem` below the top of the window, with a soft shadow and a border. The band around it is transparent. |
| Centered navigation (`centered`) | Centered | Logo left, menu centred, buttons at the end. |
| Split (`split`) | Split | Menu left, logo centred. The menu keeps to the space left of the logo; a longer one moves behind the menu button on the left. With **Logo: Centre** in Header Design, the menu is split into balanced halves around the logo (editorial). |
| Minimal (`minimal`) | Minimal | Compact bar (`3.5rem`) with up to four menu entries on desktop. If there are more, the menu button stays visible and opens the rest. Only the last (focused) button is shown. |
| Overlay (`overlay`) | Overlay | Transparent over the opening Hero, solid after scrolling. On pages without a Hero it renders as a normal solid header. |
| Landing (`landing`) | Landing | Unchanged: logo and buttons only, no menu or drawer. |

The **Transparent Over Hero** switch still works with every style. Overlay simply turns it on.

## 2. Header Design (`headerDesign`)

The value is a small JSON object of choices, stored with the **Header Designer** editor (`Umbraco.Plain.Json`).

- Unknown options and values are dropped on read (`HeaderDesign.Parse`), so a stored value can never inject CSS.
- Every option starts on **Default**, which keeps the style as designed. The editor shows what Default means for the chosen style.

| Option | Choices | Effect |
| --- | --- | --- |
| `width` | `standard`, `wide`, `full` | Content width of the header (and its top bar) |
| `height` | `compact`, `standard`, `tall` | Bar height: 3.5 / 4.5 / 5.75 rem |
| `paddingX` | `tight`, `standard`, `roomy` | Side padding inside the bar |
| `paddingY` | `none`, `small`, `medium` | Top and bottom padding inside the bar |
| `logoPosition` | `start`, `center` | `center` puts the logo in the middle and splits the menu around it |
| `menuAlign` | `start`, `center`, `end` | Menu next to the logo, centred, or at the end |
| `menuGap` | `tight`, `standard`, `loose` | Space between menu entries |
| `ctaPosition` | `end`, `menu`, `hidden` | Buttons at the far end, right after the menu, or hidden |
| `background` | `solid`, `translucent`, `transparent`, `brand`, `dark`, `glass`, `dark-glass`, `gradient` | Initial appearance (independent of Header Style / sticky). `glass` and legacy `translucent` are Frosted Glass; `dark-glass` is Dark Glass. `transparent` only overlays an opening Hero and is never auto-converted to glass or solid. On `brand`, the primary button turns light. |
| `borderPosition` | `none`, `bottom`, `top`, `both`, `around` | Header border |
| `borderWidth` | `thin`, `medium`, `thick` | 1 / 2 / 3 px |
| `radius` | `none`, `small`, `medium`, `large`, `pill` | Corner radius of the bar (Floating) or the header |
| `shadow` | `none`, `subtle`, `soft`, `elevated`, `floating` | Header shadow |
| `offset` | `none`, `small`, `medium`, `large` | Distance from the top of the window (Floating) |
| `hideOnScroll` | `true` | Sticky headers hide while scrolling down and return when scrolling up |
| `scrollBackground` | `none`, `solid`, `elevate`, `change` | Scroll behaviour: keep appearance, opaque (legacy), elevate (shadow only), or change to `scrolledAppearance` |
| `scrolledAppearance` | same as `background` | Appearance after scroll when behaviour is `change` (legacy `solid` implies solid) |
| `glassOpacity` / `glassBlur` / `glassSaturation` / `glassBorderOpacity` | clamped numbers | Glass fine-tuning → `--umbfy-header-glass-*` inline variables |
| `glassTransition` | `true` | Subtle transition between initial and scrolled appearances |
| `mobileLayout` | `drawer`, `fullscreen`, `dropdown` | Phone menu as a side drawer (modal), full screen (modal), or a panel under the header (not modal) |

See [HEADER-APPEARANCE.md](./HEADER-APPEARANCE.md) for the surface cascade, Floating scroll fix and glass notes.

## 3. How it renders

- **Structure stays in the renderer.** `FoundationMarkupRenderer.RenderHeader` emits one header for every style.
  - It adds `umbfy-header--{option}-{value}` classes only for choices that were made.
  - It marks the first entry of the second half of the menu for a centred logo (`umbfy-nav__item--split`).
  - It adds `umbfy-header--overflow` for Minimal headers with more than four entries.
  - The `dropdown` phone menu is rendered as a `region` instead of a modal `dialog`.
- **Appearance comes from CSS variables.**
  - The classes set `--umbfy-header-*` variables: `bg`, `fg`, `min-height`, `padding-x`, `padding-y`, `menu-gap`, `border-width`, `radius`, `shadow`, `offset`.
  - Existing rules read them with their previous values as fallback.
  - Header markup without choices is byte-identical, and computed styles are unchanged.
- **Frosted / Dark glass.** The blur sits on a `::before` pseudo-element. A `backdrop-filter` on the header itself would make it the containing block for the fixed phone menu. Without blur support the bar keeps a stronger tint.
- **Surface cascade.** Appearance sets `--umbfy-header-bg` / `--umbfy-header-surface`. Floating and custom floating rows keep the outer header clear; only the inner panel paints. Scrolled appearance follows `scrollBackground` / `scrolledAppearance` (see HEADER-APPEARANCE.md).
- **Script** (`umbfy-mobile-nav.js`):
  - It sets `umbfy-header--scrolled` for headers that react to scrolling (including `scroll-change` and scrolled appearance classes).
  - It sets `umbfy-header--stuck` for sticky headers (Theme sticky colours; independent of appearance).
  - It hides sticky `hide-on-scroll` headers while scrolling down. They never hide while keyboard focus, an open dropdown or the phone menu is in them, and focusing them brings them back.
  - The toggle's label switches between "Open menu" and "Close menu".
  - The phone menu closes when the window grows to the desktop layout.

## 4. Accessibility

Every style keeps the SK-08.2 behaviour: disclosure dropdowns (Enter/Space, Escape returns focus) and
`aria-current`.

| Phone menu | Behaviour |
| --- | --- |
| Drawer, full screen | Modal: focus moves in and stays inside; Escape and Close return focus to the toggle; the page doesn't scroll behind it |
| Under the header | Not modal: the page stays usable; Escape or a click outside closes it |

`prefers-reduced-motion` turns transitions off, including the hide-on-scroll slide.

## 5. Compatibility

- **No data migration.** `headerDesign` is a new optional property (schema `starter-kit-site-builder-v8`), added on startup to Site Settings and Header nodes.
- **Unchanged without choices.** Headers without choices render exactly as before.
- **Minimal is the exception.** It now limits the desktop menu to four entries and shows one button. A site already using Minimal with more entries or buttons will see that change. The starter kits don't use Minimal.
