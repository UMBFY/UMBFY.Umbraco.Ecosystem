# Accordion / FAQ

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.faq-accordion` |
| Content alias | `umbfyFaq` (items: `umbfyFaqItem`) |
| Settings alias | `umbfyFaqSettings` |
| Variants | single-column (default), two-column, bordered, minimal, split, numbered |
| Rendering | `IMarketingMarkupRenderer.RenderFaq` + Razor partial (`Views/Partials/Umbfy/Components/FaqAccordion/Default.cshtml`) |
| Layout rule | `AccordionLayout` (styles), `FaqStructuredData` (FAQPage JSON-LD) |
| Script | None: native `<details>` / `<summary>` |
| Theme | Active theme CSS + appearance tokens |

Questions and answers, or any content that opens on demand (steps, policies, specifications). See
[MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor. |
| Introduction | `introduction` | Short paragraph under the heading. |
| Allow Several Open | `allowMultipleOpen` | Off: opening one item closes the others. |
| Buttons | `buttons` | Under the items (beside them in Side by Side), e.g. "Contact support". (0.86) |
| Mark Up as FAQ for Search Engines | `faqStructuredData` | Adds FAQPage structured data. Use it on one FAQ per page. (0.86) |
| Items | `items` | Each: Question, Answer (rich text), Icon (0.86), Open by Default, Anchor Id. |

## Styles (0.86)

The stored ids are unchanged; the display names say what each style is.

| Style (id) | Layout |
| --- | --- |
| List (`single-column`, default) | Items one under another, divided by lines, at a readable width. |
| Two Columns (`two-column`) | The first half of the items in one column, the rest in the other (one column on phones). The split is fixed, so opening an item never moves questions between columns. |
| Cards (`bordered`) | Each item in its own card; the open card gets the primary border and a shadow. |
| Minimal (`minimal`) | No lines or cards, tighter spacing and a smaller toggle. |
| Side by Side (`split`) | Heading, introduction and buttons in a sticky column beside the items; stacked on phones. |
| Numbered (`numbered`) | Each question led by its number (01, 02…); the answer lines up with the question text. |

- **Toggle.** A plus that turns into a minus.
- **Icons.** An item's Icon sits before its question; the answer lines up with the text.
- **Opening animation.** Items slide open where the browser can animate to auto height (`interpolate-size`). Elsewhere they open instantly. There is no animation under reduced motion.
- **Dark, brand and image sections.** Lines, cards and text follow the section's light text.

## Markup (0.86)

```html
<div class="umbfy-faq__list umbfy-faq__list--{style}">
  <details class="umbfy-faq__item" id="refunds" name="umbfy-faq-{block}" open>   <!-- name only when one-at-a-time -->
    <summary class="umbfy-faq__question">
      <span class="umbfy-faq__number" aria-hidden="true">01</span>                 <!-- Numbered only -->
      <span class="umbfy-faq__icon" data-icon="shield" aria-hidden="true"></span>  <!-- when the item has an icon -->
      <span class="umbfy-faq__title">Do you offer refunds?</span>
      <span class="umbfy-faq__toggle" aria-hidden="true"></span>
    </summary>
    <div class="umbfy-faq__answer">…</div>
  </details>
</div>
```

- **No script.** Native disclosure widgets handle the keyboard (Enter / Space), screen readers (expanded / collapsed), printing and the browser's find-in-page, which opens a closed item.
- **One open at a time.** All items share one `name`, so the browser closes the others.
- **Two Columns.** The list holds two `div.umbfy-faq__column` wrappers.
- **Side by Side.** Wraps the intro and the list in `div.umbfy-faq__split` > `div.umbfy-faq__intro`.

## FAQ structured data (0.86)

With **Mark Up as FAQ for Search Engines** on, the block adds:

```html
<script type="application/ld+json">{"@context":"https://schema.org","@type":"FAQPage","mainEntity":[{"@type":"Question","name":"…","acceptedAnswer":{"@type":"Answer","text":"<p>…</p>"}}]}</script>
```

- **What is included.** Only items with both a question and an answer; with none, nothing is emitted.
- **Answers.** They keep their basic HTML (links, lists, emphasis), as FAQPage allows. `<` is escaped, so an answer can never close the script element.
- **One FAQPage per page.** Turn the option on for one FAQ block per page.
- **Search results.** Google currently shows FAQ results only for some sites; the markup stays valid for all.

## Upgrading to 0.86

- **Schema:** additive. Buttons, Mark Up as FAQ and the item Icon are added to existing installs.
- **Markup:**
  - The summary holds `umbfy-faq__title` and `umbfy-faq__toggle` spans (the "+" was a `summary::after`).
  - The list carries `umbfy-faq__list--{style}`.
  - Two Columns uses column wrappers.
- **Overrides:** overridden `FaqAccordion/Default.cshtml` views keep their markup. Custom CSS on `.umbfy-component--variant-two-column .umbfy-faq__list` and the like should move to the list classes above.
