# Tabs

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.tabs` |
| Content alias | `umbfyTabs` (items: `umbfyTabItem`) |
| Settings alias | `umbfyTabsSettings` |
| Variants | horizontal (default), vertical, pills, boxed, segmented |
| Rendering | `IMarketingMarkupRenderer.RenderTabs` + Razor partial (`Views/Partials/Umbfy/Components/Tabs/Default.cshtml`) |
| Layout rule | `TabsLayout` |
| Script | `umbfy-tabs.js` (WAI-ARIA tabs; loaded with the other page scripts) |
| Theme | Active theme CSS + appearance tokens |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor; also the tab list's accessible name. |
| Description | `description` | Short paragraph under the heading. (0.86) |
| Open Tab | `defaultActiveIndex` | Number of the tab open first (1 = first). A link to a tab's Anchor Id opens that tab instead. |
| Items | `items` | Up to 12 tabs. |

### Tab

| Field | Alias | Notes |
| --- | --- | --- |
| Tab Label | `label` | Required. |
| Icon | `iconKey` | Optional icon before the label. (0.86) |
| Panel Content | `content` | Rich text. |
| Image | `media` | Optional image beside the content (under it on phones). (0.86) |
| Image Alt Text | `mediaAlt` | Empty uses the media item's alt text. (0.86) |
| Buttons | `buttons` | Under the content. (0.86) |
| Anchor Id | `anchorId` | A link to `#this-id` opens this tab. (0.86) |

## Styles (0.86)

The stored ids are unchanged; the display names say what each style is.

| Style (id) | Layout |
| --- | --- |
| Underline (`horizontal`, default) | Tabs in a row above the content, the active one underlined. |
| Side Tabs (`vertical`) | Tabs in a column beside the content from tablets up; the active tab is tinted. On phones, a row. |
| Pills (`pills`) | Rounded tabs; the active one filled with the primary colour. |
| Boxed (`boxed`) | Folder tabs joined to a framed content panel. |
| Segmented (`segmented`) | A centred switch of equal options in a track. Best for two to four tabs. |

- **Phones.** A tab row that does not fit scrolls sideways instead of wrapping into a ragged block.
- **Centred sections.** Alignment centres the tab row (`justify-content: safe center`, so a scrolling row still starts at its first tab).
- **Images.** A tab with an image shows the content and the image side by side from tablets up.
- **Dark, brand and image sections.** Tabs and frames follow the section's light text.

## Markup and behaviour (0.86)

```html
<div class="umbfy-tabs umbfy-tabs--{style}" data-umbfy-tabs>
  <div role="tablist" class="umbfy-tabs__list" aria-label="{heading}" [aria-orientation="vertical"]>
    <button type="button" role="tab" id="umbfy-{block}-tab-0" class="umbfy-tabs__tab" aria-controls="{panel id}" aria-selected="true" tabindex="0" data-umbfy-tab>
      <span class="umbfy-tabs__icon" data-icon="code" aria-hidden="true"></span><span>Engineering</span>
    </button>
  </div>
  <div role="tabpanel" class="umbfy-tabs__panel [umbfy-tabs__panel--media]" id="{anchor id or umbfy-{block}-panel-0}" aria-labelledby="…" tabindex="0" [hidden="until-found"]>
    <div class="umbfy-tabs__body umbfy-richtext">… buttons</div>
    <div class="umbfy-tabs__media"><img …></div>
  </div>
</div>
```

`umbfy-tabs.js` provides:

- **Keyboard.** Arrow keys move between tabs and wrap around; they are reversed on right-to-left pages. Home / End go to the first / last tab. Tab moves into the panel.
- **Deep links.** A link to a panel's id (its Anchor Id, e.g. `#billing`) opens that tab, on load and when the hash changes.
- **Find-in-page.** Inactive panels are `hidden="until-found"`, so the browser's find-in-page searches them and opens their tab (`beforematch`). Browsers without it hide them as before.
- **Without JavaScript.** The first (or Open Tab) panel shows; the others stay hidden.

## Upgrading to 0.86

- **Schema:** additive. Description and the tab Icon, Image, Image Alt Text, Buttons and Anchor Id are added to existing installs.
- **Markup:**
  - Tabs carry `umbfy-tabs__tab`, and panels `umbfy-tabs__panel` with `tabindex="0"`.
  - Inactive panels are `hidden="until-found"` (was `hidden`).
  - The wrapper carries `umbfy-tabs--{style}`.
- **Overrides:** overridden `Tabs/Default.cshtml` views keep their markup. Custom CSS on `.umbfy-component--variant-vertical .umbfy-tabs` should move to `.umbfy-tabs--vertical`.
