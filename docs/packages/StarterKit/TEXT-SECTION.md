# Text Section (0.94)

| Content alias | Settings alias | Layout rule |
| --- | --- | --- |
| `umbfyTextSection` | `umbfyTextSectionSettings` | `TextSectionLayout` |

## Styles

The ids are unchanged; the display names say what each style does.

| Style | Name | What it does |
| --- | --- | --- |
| `default` | Standard (default) | Heading, introduction, text and buttons across the container. |
| `centered` | Centred | Everything centred. |
| `narrow` | Reading Width *(new)* | Heading, text and buttons kept to about 70 characters per line (42rem). |
| `split` | Heading Beside *(new)* | Heading and introduction in a column on the left (sticky on desktops); text and buttons on the right. Stacked on phones and tablets. |
| `columns` | Two Columns *(new)* | The text flows over two columns from desktops. Headings, quotes, tables and list items are kept whole. |
| `highlight` | Highlight Box *(new)* | Everything in a tinted panel with an accent edge, inside the container. On dark or image backgrounds the panel is a light veil. |

A style picked by its display name maps to its id. Every style adds `umbfy-text-section--{id}` to the section.

## Long-form typography

The same rules now style the text of an article (`.umbfy-prose`), a Text Section (`.umbfy-text-section__body`) and
other rich text (`.umbfy-richtext`). Before 0.94, Text Section and rich text had none of these.

They cover:

- **Spacing:** headings (h2–h4), lists and the first and last child.
- **Blockquotes:** an accent bar in italics.
- **Images:** responsive.
- **Horizontal rules.**
- **Inline code:** a tinted chip.
- **Tables:** they scroll sideways on narrow screens instead of widening the page.

## Fixed in 0.94

- **Side by Side styles fell back to the default style.** A legacy alias rewrote a stored `split` to Hero's old
  `split-left`, so every component with its own `split` style lost it when picked in the backoffice. Affected:
  Team, Process, Statistics, Logo Cloud, Icon List, Countdown, Video, CTA Banner and Testimonials (Photo Spotlight).
  - A component's own style id now always wins; the alias only applies to Hero.
  - The Header's Centered Logo resolves its style through its own path and was not affected.
- **Header and footer final check:** all 16 starter sites were checked at phone and desktop. No changes were needed.
  The check covered:
  - horizontal overflow;
  - sticky header;
  - skip link;
  - empty or unnamed links;
  - duplicate ids;
  - burger drawer: opens its panel, Esc closes it, focus returns to the burger;
  - script errors.
