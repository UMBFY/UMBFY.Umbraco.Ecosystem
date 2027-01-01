# Hero Slider

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.hero-slider` |
| Content alias | `umbfyHeroSlider` |
| Settings alias | `umbfyHeroSliderSettings` |
| Styles | `slide` (default), `fade` |

Several heroes in one place, shown one at a time. **A slide is an ordinary Hero block** (`umbfyHero` with
`umbfyHeroSettings`) in a Block List, rendered by the Hero's own mapper, so every Hero option works in a slide: all
Styles, image / video file / YouTube / Vimeo, Background image or video, Section style, panel looks, height and the
form of Split with Form. See [HERO.md](HERO.md).

## Fields

| Where | Field | Notes |
| --- | --- | --- |
| Content | Slides | Up to 6 heroes |
| Content | Name | `aria-label` of the slider; not visible |
| Settings › Design | Style | Slide or Fade |
| Settings › Design | Change Slides Automatically | Off (default), 5, 7 or 10 seconds |
| Settings › Design | Controls | Arrows and dots, Arrows, Dots |
| Settings › Responsive / Advanced | Visibility, Hide, Anchor Id, CSS Class | As on other blocks |

The slider has no background, spacing or Section style: each slide has its own, and two would compete.

## Behaviour

- All slides are as high as the tallest. Slides get room at the bottom for the controls.
- Only the first slide keeps an `h1`; later ones render `h2` at the same size. Only the first slide's image is
  loaded with priority.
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
