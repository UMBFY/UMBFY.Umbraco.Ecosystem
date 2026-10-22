# CTA Banner

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.cta-banner` |
| Content alias | `umbfyCtaBanner` |
| Settings alias | `umbfyCtaBannerSettings` |
| Variants | centered, horizontal, split, full-background, compact |
| Rendering | `IMarketingMarkupRenderer.RenderCtaBanner` + Razor partial (`Views/Partials/Umbfy/Components/CtaBanner/Default.cshtml`) |
| Layout rule | `CtaBannerLayout.For(variant, mediaUrl, sectionAlign)` |
| Theme | Active theme CSS + appearance tokens |
| Button Group | `ButtonGroupAppearance.CtaDefaults` (1–3 buttons), aligned with the copy |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor: text, tag, eyebrow, weight, line. |
| Description | `description` | Plain text under the heading. |
| Image | `media` | Shown by Centered, Split and Full Background (see below). |
| Image Alt Text | `mediaAlt` | Since 0.81. Overrides the media item's alt text. With neither, the image is decorative (`alt=""`). |
| Buttons | `buttons` | Button Group; up to 3. |

A CTA renders when it has a heading, a description or at least one button.

## Styles (0.81)

| Style | Layout | Image | Default alignment |
| --- | --- | --- | --- |
| Centered | Copy, then buttons, then the image at up to 56rem. | Content image with its alt text. | Centre |
| Horizontal | One row: copy on the left, buttons on the right; wraps on narrow screens. | Not shown (kept in the field). | Start |
| Split | Copy and buttons beside the image once the band is at least 48rem wide (container query); stacked below that. | Content image with its alt text. Without an image it renders as Centered. | Start |
| Full Background | Copy over the image, which covers the band under a dark overlay (`--umbfy-overlay-color` / `--umbfy-overlay-opacity`, default 55% black). Text switches to the inverse colours. | Decorative: `alt=""`, `aria-hidden`. Without an image it is a taller plain band. | Centre |
| Compact | Like Horizontal with tighter section spacing. | Not shown (kept in the field). | Start |

### Markup

```html
<section class="… umbfy-component--cta-banner umbfy-cta-banner--{style} umbfy-cta-banner--has-media|--no-media [umbfy-cta-banner--backdrop umbfy-on-dark]">
  <div class="umbfy-cta-banner__backdrop" aria-hidden="true"><img alt="" …></div>   <!-- Full Background only -->
  <div class="umbfy-container">
    <div class="umbfy-cta-banner__inner umbfy-text-{start|center|end}">
      <div class="umbfy-cta-banner__content">
        <header class="umbfy-section-header">…</header>
        <div class="umbfy-cta-banner__actions umbfy-btn-group umbfy-btn-group--align-{…}">…</div>
      </div>
      <div class="umbfy-cta-banner__media"><img …></div>                          <!-- Centered / Split -->
    </div>
  </div>
</section>
```

- The style class comes from the resolved style, so a setting that holds a display name ("Full Background") still lays out correctly; an unknown style renders as Centered.
- **Alignment.** Style › Alignment sets `umbfy-text-*` on `__inner`, which moves the heading, description, buttons and (Centered) image together. Without it, each style's default above applies.
- **Spacing.** Compact and Full Background change `--umbfy-section-space`, not `--umbfy-block-pad`, so the Spacing presets (and the phone factor) still apply.
- **Default band.** Without a Background the banner uses the brand colour with the brand foreground for all text. A Primary button takes the foreground colour and an Outline button becomes a light outline, so the pair stays distinct. A button with its own Button Style keeps it.
- **Inside a Section / Columns** the band keeps its colour and gets card padding and radius.

## Style picker

The picker identifies the component from the data type's style list (`componentFor` in `Client/src/shared/variants.ts`), so shared ids such as `compact` show the CTA's own description. Horizontal has its own "strip" thumbnail. Descriptions come from `CtaBannerComponent.SupportedVariants` through `variants.generated.ts`. Regenerate it with `UMBFY_UPDATE_GENERATED=1 dotnet test --filter VariantCatalog`.

## Upgrading to 0.81

- Image Alt Text is added to existing CTA Banners on upgrade. Existing content is unchanged.
- Markup changed (content column, actions class, layout classes). A site that overrides `CtaBanner/Default.cshtml` keeps its own markup, but should check custom CSS that targeted `.umbfy-component--variant-*` on the CTA or `.umbfy-cta-banner__media` as a direct child of the container.
