# Component Design & Motion (0.22.0, SK-08.4.6)

Sections and marketing components get a **Design & Motion** tab on their settings. It is edited with the
**Component Designer** and stored as `componentDesign`.

- It adds what the Appearance tab didn't have: a panel look, borders, corners, shadow, spacing, an
  entrance animation and hover effects.
- Background, text colour, padding, width and alignment, and visibility per device stay on the
  Appearance and Responsive tabs.
- Everything starts on **Default**, which inherits the theme. A component without choices renders
  exactly as before.

## 1. Where it applies

| Gets Design & Motion | Doesn't |
| --- | --- |
| Section, Two Columns, Three Columns | Spacer and single Image blocks: a panel or entrance means nothing there |
| Hero, Text Section, Feature Grid, Card Grid, Content + Media, CTA Banner | Items inside components (cards, plans, logos): hover effects style them from their component |
| FAQ, Testimonials, Statistics, Logo Cloud, Pricing Table, Image Gallery | Header and footer: they have their own designers |
| Icon List, Related Content, Video Embed, Tabs, Contact Form, Newsletter Signup | |

## 2. Options

| Group | Option | Choices |
| --- | --- | --- |
| Style | `preset` (Panel) | Card, Outlined, Elevated, Tinted, Dark panel |
| | `border` | None, Thin, Strong, Brand-coloured top |
| | `radius` (Corners) | Square, Small, Medium, Large |
| | `shadow` | None, Subtle, Soft, Elevated |
| Spacing | `margin` | None, Small, Medium, Large (space above and below) |
| | `density` | Compact, Comfortable, Spacious (inside cards, rows and steps, or between the heading, text and buttons) |
| | `columnGap` | Tight, Standard, Loose (space between columns, cards and items, or between the copy and its picture) |
| Animation | `animation` (Entrance) | None, Fade in, Slide up, Slide left, Slide right, Grow, Items one by one |
| | `duration` (Speed) | Fast 350 ms, Normal 600 ms, Slow 900 ms |
| | `delay` | None, Short 150 ms, Medium 300 ms, Long 600 ms |
| | `easing` (Feel) | Standard, Smooth, Snappy, Gentle (Default: the theme's motion easing) |
| | `trigger` (Starts) | When scrolled into view (default), As the page opens |
| Hover | `hover` | Lift, Grow slightly, Highlight border, Deeper shadow, Tint |

**Rules for stored values:**
- Unknown options and values are dropped (`ComponentDesign.Parse`).
- Speed, delay, feel and trigger are dropped when there is no entrance animation.

**How the style options render:**
- The panel styles the component's content (its `.umbfy-container`), not the full-width band.
- **Hero (0.57+ / 0.58+ / 0.59+):** Card / Elevated / Inverted (any `umbfy-cd--panel`) without full-width paints
  Background colour / image / video on the **floating panel**; the band around it uses the page
  background. Video/image panels keep a transparent/dark fill so media is not covered by the Card
  colour. Layout › Height (Small / Medium / Large / Fit to viewport) sizes that panel. Unmute sits
  top-right. Hero no longer has Design Text Colour / Heading Style / Intro Text Style (use Heading
  Editor + Background). Plain, or Width = Full (`umbfy-width-full`), keeps media on the full section band.
- Other components: a card sits inside the page width while Background still spans the window.
- **Card Background** (`cardBackground`, the Background Editor with `scope: "card"`) gives that card a colour scheme,
  custom colour, gradient, image or video. The block then carries the card's background classes, so its text follows the
  card, and Background / Section style become `--umbfy-band-paint` around it (`BlockAppearance.Panel.cs`). Without a
  Panel choice it looks like Card. Not on the Hero.
- Corners and colours come from the theme's tokens, so a square-cornered theme keeps square cards.

## 3. How it renders

**Classes**
- `BlockAppearanceMapper` adds `umbfy-cd--{option}-{value}` classes, plus `umbfy-cd--panel` when the
  content is styled as a panel.
- The classes set `--umbfy-cd-*` variables, `--umbfy-card-padding` (density) and `--umbfy-card-gap`
  (column gap). Components without cards use `--umbfy-cd-inset`, `--umbfy-cd-flow` and `--umbfy-cd-cols`.
- A choice with nothing to act on is not offered: `ComponentDesign.Unused` and `optionApplies` in
  `component-design.ts` (`ComponentDesignReachTests` keeps them equal). A saved value keeps its control.

**Motion runtime**
- `umbfy-motion.js` is about 2.6 KB with no dependencies.
- An animated block flags the request while rendering. Razor renders the page body before the layout,
  so `UmbfyHeadAsync` then adds the script. Pages without animations never load it.
- It is a small classic script in `<head>`:
  1. It adds `umbfy-motion-on` to `<html>` before first paint, so animated components start in their
     "before" state without flashing.
  2. It reveals each component (`umbfy-in`) when it scrolls into view (IntersectionObserver), or right
     away for "As the page opens".
  3. "Items one by one" numbers the items (`--umbfy-i`); each waits 90 ms longer, up to 12 steps.

**Performance**
- Only `opacity` and `transform` animate.
- The reveal never changes layout: heights are identical before and after, and layout shift measured
  0.001 on a fully animated kit home page.
- During motion the main area clips horizontal overflow (`overflow-x: clip`), so slide-ins never cause
  sideways scrolling on phones.

## 4. Never hidden, always accessible

- **Without JavaScript** the marker class is never set, so nothing is hidden.
- **Reduced motion** (`prefers-reduced-motion: reduce`):
  - the runtime does nothing;
  - CSS forces content visible with no transitions;
  - lift and grow hover effects become static.
- **Keyboard:**
  - focusing a link inside a component that hasn't appeared yet reveals it immediately;
  - hover effects also show on `:focus-within`.
- **Printing** (and `beforeprint`) shows everything.
- **No IntersectionObserver** (very old browsers): the runtime backs off and content simply shows.
- Nothing autoplays or loops. Entrances run once.

## 5. Kits

- **SaaS:** the hero fades in as the page opens; the features and pricing plans appear one by one with
  lift and border hovers; testimonials slide up; the call to action grows in.
- **Agency:** staggered services with a lift hover, a slide-in story section, testimonials in a card
  panel, and a slide-up call to action.

Sites imported before 0.22.0 are unchanged until an editor makes a choice.

## 6. Position and section overlap (0.34.0)

Component Design → **Position** (on every section and component):

| Option | Values | Class |
| --- | --- | --- |
| Position | default, overlap previous, overlap next, float (raised panel) | `umbfy-cd--overlap-{previous,next,float}` |
| Overlap amount | small (2rem), medium (4rem), large (6rem) | `umbfy-cd--overlap-size-*` |
| On phones | keep, off | `umbfy-cd--overlap-mobile-off` (normal stacking below 40rem) |

How it renders: the block and its background stay in place; its **content** (`.umbfy-container`) rises into the
previous section (or reaches into the next). The block gives up the matching padding and the neighbour grows by
the same amount through a transparent border (`--umbfy-overlap-room`), so nothing of the neighbour is covered.
`display: flow-root` keeps the content's negative margin from moving the block. Pair it with a panel style
(Card, Elevated, Inverted …) for the classic card-over-two-sections look. Vertical only: no horizontal scroll,
and DOM, reading and focus order never change. Size and phone options without a Position are ignored.

Also new: **Dashed** border, and the same Design & Motion choices on a single card (Card Settings).
