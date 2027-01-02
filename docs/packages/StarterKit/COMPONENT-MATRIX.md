# Component matrix

Generated from the component registry and the schema installer's composition targets.
Do not edit by hand: `UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter ComponentMatrix`.

**Intro/Outro** is the shared `umbfyBlockIntro` / `umbfyBlockOutro` pair (#435): a switch that
hides the section header, and an optional closing block. **Heading** is the shared heading
composition. Capabilities come from `ComponentCapability` on the descriptor.

## navigation

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Header (`umbfy.component.header`) | `umbfyHeader` | `standard`, `floating`, `centered`, `split`, `minimal`, `overlay`, `landing`, `navbar` | `standard` | — | — | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive |
| Navigation (`umbfy.component.navigation`) | `umbfyMenu` | `horizontal`, `dropdown`, `vertical`, `mobile`, `mega` | `horizontal` | — | — | Variants, Previewable, Responsive |
| Footer (`umbfy.component.footer`) | `umbfyFooter` | `simple`, `multi-column`, `centered`, `compact`, `corporate`, `agency`, `minimal`, `product`, `campaign` | `multi-column` | — | — | Variants, AppearanceTokens, Previewable, Responsive |
| Branding (`umbfy.component.branding`) | not a block | `default` | `default` | — | — | Previewable, Responsive |
| Social Links (`umbfy.component.social-links`) | `umbfySocialLink` | `default` | `default` | — | — | Previewable, Tracking |
| Breadcrumbs (`umbfy.component.breadcrumbs`) | not a block | `default` | `default` | — | — | Previewable |

## heroes

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Hero (`umbfy.component.hero`) | `umbfyHero` | `centered`, `split-left`, `split-right`, `background`, `minimal`, `video`, `app-mock`, `showcase`, `split-form` | `centered` | yes | — | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Hero Slider (`umbfy.component.hero-slider`) | `umbfyHeroSlider` | `slide`, `fade`, `thumbnails`, `thumbnails-side`, `preview` | `slide` | — | — | Variants, Nesting, Previewable, Responsive |

## content

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Text Section (`umbfy.component.text-section`) | `umbfyTextSection` | `default`, `centered`, `narrow`, `split`, `columns`, `highlight` | `default` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive |
| Content + Media (`umbfy.component.content-media`) | `umbfyContentMedia` | `image-right`, `image-left`, `image-top`, `image-bottom`, `overlapping`, `contained`, `split-screen-right`, `split-screen-left`, `background` | `image-right` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Statistics (`umbfy.component.statistics`) | `umbfyStatistics` | `grid`, `inline`, `cards`, `highlighted`, `divided`, `split` | `grid` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |
| Accordion / FAQ (`umbfy.component.faq-accordion`) | `umbfyFaq` | `single-column`, `two-column`, `bordered`, `minimal`, `split`, `numbered` | `single-column` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |
| Tabs (`umbfy.component.tabs`) | `umbfyTabs` | `horizontal`, `vertical`, `pills`, `boxed`, `segmented` | `horizontal` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |
| Schedule (`umbfy.component.schedule`) | `umbfySchedule` | `list`, `days`, `cards`, `compact`, `timeline` | `list` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Code Block (`umbfy.component.code`) | `umbfyCodeBlock` | `dark`, `light`, `split` | `dark` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |

## layout

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Section Container (`umbfy.component.section-container`) | `umbfySection` | `default` | `default` | — | — | AppearanceTokens, Nesting, Previewable, Responsive |
| Columns (`umbfy.component.columns`) | `umbfyTwoColumns` | `two-equal`, `thirty-seventy`, `seventy-thirty`, `twenty-five-seventy-five`, `seventy-five-twenty-five`, `three-equal` | `two-equal` | — | — | Variants, Nesting, Previewable, Responsive |

## cta

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Button Group (`umbfy.component.button-group`) | not a block | `default`, `stacked` | `default` | — | — | Previewable, ButtonGroup, Responsive, Tracking |
| CTA Banner (`umbfy.component.cta-banner`) | `umbfyCtaBanner` | `centered`, `horizontal`, `split`, `full-background`, `compact` | `centered` | yes | — | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Pricing Table (`umbfy.component.pricing-table`) | `umbfyPricing` | `three-plans`, `two-plans`, `comparison`, `compact`, `single`, `minimal` | `three-plans` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Countdown (`umbfy.component.countdown`) | `umbfyCountdown` | `stacked`, `inline`, `cards`, `minimal`, `banner`, `split` | `stacked` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |

## features

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Feature Grid (`umbfy.component.feature-grid`) | `umbfyFeatureGrid` | `icon-top`, `icon-left`, `bordered`, `minimal`, `featured-first` | `icon-top` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Icon List (`umbfy.component.icon-list`) | `umbfyIconList` | `vertical`, `two-column`, `inline`, `checklist`, `grid`, `divided`, `split` | `vertical` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Process (`umbfy.component.process`) | `umbfyProcess` | `numbered`, `horizontal`, `vertical`, `cards`, `icons`, `alternating`, `split` | `numbered` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |

## cards

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Card Grid (`umbfy.component.card-grid`) | `umbfyCardGrid` | `standard`, `image-top`, `image-side`, `horizontal`, `featured`, `minimal`, `bento` | `standard` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Testimonials (`umbfy.component.testimonials`) | `umbfyTestimonials` | `grid`, `single`, `highlighted`, `featured-card`, `carousel`, `masonry`, `split`, `minimal` | `grid` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |
| Logo Cloud (`umbfy.component.logo-cloud`) | `umbfyLogoCloud` | `static-grid`, `inline-row`, `bordered`, `muted`, `marquee`, `cards`, `split` | `static-grid` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |
| Page Listing (`umbfy.component.related-content`) | `umbfyRelatedContent` | `standard`, `compact`, `list`, `featured`, `minimal` | `standard` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Site Map (`umbfy.component.site-map`) | `umbfySiteMap` | `tree`, `sections`, `inline` | `tree` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Team (`umbfy.component.team`) | `umbfyTeam` | `grid`, `cards`, `featured`, `compact`, `circle`, `list`, `split` | `grid` | yes | yes | Variants, AppearanceTokens, Previewable, Responsive |
| Case Studies (`umbfy.component.case-study`) | `umbfyCaseStudy` | `grid`, `featured`, `alternating`, `compact`, `overlay`, `carousel` | `grid` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |

## media

| Component | Content element | Styles | Default | Heading | Intro/Outro | Capabilities |
| --- | --- | --- | --- | --- | --- | --- |
| Image Gallery (`umbfy.component.image-gallery`) | `umbfyImageGallery` | `grid`, `masonry`, `featured`, `carousel`, `mosaic` | `grid` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Video Embed (`umbfy.component.video-embed`) | `umbfyVideoEmbed` | `responsive`, `contained`, `split`, `split-reverse` | `responsive` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Map & Location (`umbfy.component.map`) | `umbfyMap` | `split`, `split-reverse`, `banner`, `overlay`, `stacked`, `map-only` | `split` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Safe Embed (`umbfy.component.embed`) | `umbfyEmbed` | `contained`, `wide`, `split` | `contained` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| HTML Embed (`umbfy.component.html-embed`) | `umbfyHtmlEmbed` | `contained`, `wide`, `split` | `contained` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |
| Instagram Feed (`umbfy.component.instagram-feed`) | `umbfyInstagramFeed` | `grid`, `carousel`, `masonry` | `grid` | yes | yes | Variants, AppearanceTokens, Previewable, ButtonGroup, Responsive, Tracking |

