# Hero Slider

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.hero-slider` |
| Content alias | `umbfyHeroSlider` |
| Settings alias | `umbfyHeroSliderSettings` |
| Styles | `slide` (default), `fade`, `thumbnails`, `thumbnails-side`, `preview` |

Several heroes in one place, shown one at a time. **A slide is an ordinary Hero block** (`umbfyHero` with
`umbfyHeroSettings`) in a Block List, rendered by the Hero's own mapper, so every Hero option works in a slide: all
Styles, image / video file / YouTube / Vimeo, Background image or video, Section style, panel looks, height and the
form of Split with Form. See [HERO.md](HERO.md).

## Fields

| Where | Field | Notes |
| --- | --- | --- |
| Content | Slides | Up to 6 heroes |
| Content | Name | `aria-label` of the slider; not visible |
| Settings › Design | Style | See below |
| Settings › Design | Change Slides Automatically | Off (default), 5, 7 or 10 seconds |
| Settings › Design | Controls | Arrows and dots, Arrows, Dots |
| Settings › Responsive / Advanced | Visibility, Hide, Anchor Id, CSS Class | As on other blocks |

The slider has no background, spacing or Section style: each slide has its own, and two would compete.

## Styles

| Style | What it does |
| --- | --- |
| Slide | Slides move sideways |
| Fade | Slides fade in place |
| Thumbnails | A strip of preview pictures under the slide. A click opens that slide |
| Thumbnails at the Side | The same in a column beside the slide from 64rem; a strip under it below that |
| Preview | The previous and next slide show at the sides. A click opens one |

A thumbnail shows the slide's own picture or video poster, else its Background picture, else the slide's number, with
the slide's heading. Thumbnails take the place of the dots: Controls then only decides about the arrows. With automatic
change on, the active thumbnail fills up until the next slide. Every style can be swiped. Under a transparent header a
Preview slider starts below the header, because the page shows between its slides.

## Behaviour

- All slides are as high as the tallest. Slides get room at the bottom for the controls.
- Only the first slide keeps an `h1`, and only when the slider opens the page; later slides, and every slide of a
  slider further down, render `h2` at the same size. Only the first slide's image is loaded with priority.
- A slide that is hidden (Hide This Block) is left out. One remaining slide renders as a plain hero.
- Videos play only on the slide that shows (`umbfy:slide` event on the hero).
- Under a transparent header the header's colours follow the slide that shows.
- A Hero Slider that opens the page counts as its banner, like a Hero: no separate page title, and "After banner"
  breadcrumbs sit under it.
- It is not offered inside Sections or columns (like the Hero).

## Accessibility

Carousel pattern (`aria-roledescription`), hidden slides are `inert`, and automatic change waits on hover, focus and in
a hidden tab. With automatic change on, a pause button always shows; visitors who ask for reduced motion get no
automatic change. Without JavaScript the slides scroll sideways.

## Front end

`umbfy-hero-slider.js`, loaded by `umbfy-enhance.js` only on pages with a slider. View:
`Views/Partials/Umbfy/Components/HeroSlider/Default.cshtml`.
