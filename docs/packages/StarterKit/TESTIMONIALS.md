# Testimonials

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.testimonials` |
| Content alias | `umbfyTestimonials` (items: `umbfyTestimonialItem`, item settings: `umbfyTestimonialItemSettings`) |
| Settings alias | `umbfyTestimonialsSettings` |
| Variants | grid (default), single, highlighted, featured-card, carousel, masonry, split, minimal |
| Rendering | `IMarketingMarkupRenderer.RenderTestimonials` + Razor partial (`Views/Partials/Umbfy/Components/Testimonials/Default.cshtml`) |
| Script | `umbfy-carousel.js` (carousel buttons; loaded with the other page scripts by `Html.UmbfyScripts()`) |
| Theme | Active theme CSS + appearance tokens |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor. |
| Description | `description` | Plain text under the heading. |
| Testimonials | `items` | Each: Quote, Author Name, Role, Organisation, Avatar (photo), Rating (1–5), Logo. |

Each testimonial also has its own settings: Title Style (the name), Text Style (the quote), Background, Design and Width. A quote with its own colours or panel becomes the card itself.

## Markup (0.84)

```html
<li class="umbfy-testimonial [umbfy-testimonial--photo]">
  <figure class="umbfy-testimonial__figure">
    <div class="umbfy-testimonial__photo"><img alt=""></div>                 <!-- Photo Spotlight only -->
    <div class="umbfy-testimonial__body">
      <img class="umbfy-testimonial__logo" alt="">                            <!-- the company logo leads the card -->
      <p class="umbfy-testimonial__rating" role="img" aria-label="Rated 4 out of 5">★★★★<span aria-hidden="true">★</span></p>
      <blockquote class="umbfy-testimonial__quote"><p>The quote</p></blockquote>
      <figcaption class="umbfy-testimonial__author">
        <img class="umbfy-testimonial__avatar" alt="">
        <div class="umbfy-testimonial__who"><cite class="umbfy-testimonial__name">Name</cite><span class="umbfy-testimonial__role">Role, Organisation</span></div>
      </figcaption>
    </div>
  </figure>
</li>
```

- **Semantics.** The `blockquote` holds only the quoted words. The rating and the attribution sit outside it, in the `figure`, with the attribution in its `figcaption` (HTML's pattern for a quote with a source). Before 0.84 the attribution was a `footer` inside the `blockquote`.
- **Images.** The avatar and logo are decorative (`alt=""`), because the name and organisation are in the text.
- **Name element.** The name wrapper is a `div`, so a Title Style element such as `p` or `h4` is valid inside it.
- **List class.** The list carries `umbfy-testimonials__list--{style}`, so the layout follows the resolved style even when the setting holds a display name.

## Styles (0.84)

| Style | Layout |
| --- | --- |
| Grid | Quotes in cards, side by side. |
| Single Quote | One large centred quote without a card. Further quotes follow one under another. |
| Highlighted Quote | The first quote leads, full width on the brand colour; the rest in cards below. |
| Featured Card | Raised cards with an accent top edge and a large quote mark. |
| Carousel | One row that scrolls sideways (swipe, trackpad, keyboard). Previous / Next buttons appear with JavaScript, are disabled at the ends, and hide when everything fits. Smooth scrolling respects reduced motion. |
| Wall of Quotes | Cards of different heights packed in columns (CSS columns), for many short quotes. |
| Photo Spotlight | The person's photo (the Avatar), large, beside each quote, alternating sides on desktops and stacked on phones. Without a photo, a large quote. |
| Minimal List | No cards: an accent line beside each quote, in columns. |

- **Dark, brand and image sections.** Cards become translucent, so the section's light text stays readable.
- **Title and Text Styles.** An editor's Title Style (name) and Text Style (quote) win in every style.

## Upgrading to 0.84

- No schema or content changes.
- Testimonial markup changed (see above). Sites that override `Testimonials/Default.cshtml` keep their markup. Custom CSS that targeted `.umbfy-testimonial blockquote` or `footer` should move to `.umbfy-testimonial__figure`, `__quote` and `__author`.
- Every page now loads `umbfy-carousel.js` (about 1 KB; it does nothing on pages without a carousel).
