# Pricing Table

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.pricing-table` |
| Content alias | `umbfyPricing` (plans: `umbfyPricingPlan`, plan settings: per-plan Design) |
| Settings alias | `umbfyPricingSettings` |
| Variants | three-plans (default), two-plans, comparison, compact, single, minimal |
| Rendering | `IMarketingMarkupRenderer.RenderPricing` + Razor partial (`Views/Partials/Umbfy/Components/PricingTable/Default.cshtml`) |
| Layout rule | `PricingLayout` (styles, columns), `PricingComparison` (table rows) |
| Theme | Active theme CSS + appearance tokens |
| Button Group | Per plan, and the section's own buttons under the plans |

See [MARKETING-COMPONENTS.md](./MARKETING-COMPONENTS.md) for catalogue, validation, a11y and schema notes.

## Content

| Field | Alias | Notes |
| --- | --- | --- |
| Heading | `heading` | Heading editor. |
| Description | `description` | Plain text under the heading. |
| Plans | `plans` | Up to six. Each has its own Design settings (background, type styles, width). |
| Monthly Label | `monthlyLabel` | Switch option for the regular prices. Empty: "Monthly". (0.85) |
| Yearly Label | `yearlyLabel` | Switch option for the yearly prices. Empty: "Yearly". (0.85) |
| Yearly Note | `yearlyNote` | Optional highlight beside the yearly option, e.g. "Save 20%". (0.85) |
| Start on Yearly | `startOnYearly` | Show the yearly prices first. (0.85) |
| Buttons | `buttons` | Under the plans, e.g. "Compare all plans". |

### Plan

| Field | Alias | Notes |
| --- | --- | --- |
| Plan Name | `name` | Required. |
| Description | `description` | Short pitch for who the plan suits. |
| Price | `price` | Number. Ignored when Price Text is set. |
| Currency | `currencyCode` | ISO code; unknown codes fall back to USD. |
| Billing Period | `billingPeriod` | e.g. "per user / month". Shown small beside the amount. |
| Price Text | `displayPriceText` | Shown instead of the price, e.g. "Free" or "Custom". |
| Highlight This Plan | `highlighted` | Primary ring and filled badge; on the brand colour in Spotlight. |
| Badge | `badge` | Small pill above the name, e.g. "Most popular". |
| Features | `features` | One per line. A line starting with "-" (or "x ", "✗") is not included. "Storage: 10 GB" shows a value in the Comparison Table. |
| Yearly Price | `yearlyPrice` | Optional. On any plan, it shows the Monthly / Yearly switch. Ignored under Price Text. (0.85) |
| Yearly Billing Period | `yearlyBillingPeriod` | e.g. "per month, billed yearly". Empty uses the Billing Period. (0.85) |
| Buttons | `buttons` | Under the plan details. |

## Styles (0.85)

The stored ids are unchanged. The display names say what each style is now.

| Style (id) | Layout |
| --- | --- |
| Cards (`three-plans`, default) | Equal cards side by side, one column per plan, up to four per row. One or two plans are centred; two per row on tablets; stacked on phones. |
| Spotlight (`two-plans`) | Cards, with the highlighted plan raised on the brand colour. A plan with its own colours keeps them. |
| Comparison Table (`comparison`) | Plans as columns, every feature as a row (see below). On phones it scrolls sideways with the feature names pinned. |
| List (`compact`) | One plan per row: name and pitch, features inline, price, button. Stacked on phones. |
| Single Plan (`single`) | One plan at full width: features in two columns beside a price box. More plans follow, one under another. |
| Minimal (`minimal`) | No cards: columns divided by lines; the highlighted plan carries an accent line. |

- **Highlighted plan.** A primary ring and a filled badge in every card style.
- **Dark, brand and image sections.** Cards and the table become translucent, so the section's light text stays readable.
- **Alignment.** The section's Alignment places the heading and the billing switch. Plan content always reads from the start edge.

## Prices

- **Format.** The amount uses the currency symbol in the page language's number format: "$29", "€29" (English), "29 €" (German). Whole amounts show no decimals.
- **Symbols.** Dollar currencies other than USD say which ("CA$", "A$"). Currencies without a common symbol show the ISO code ("AED 99"). Word-like symbols keep a space ("CHF 49").
- **Price Text** ("Free", "Custom") replaces the amount.

```html
<p class="umbfy-pricing__price"><span class="umbfy-pricing__amount">€29</span><span class="umbfy-pricing__period">per user / month</span></p>
```

## Monthly / yearly switch

Appears only when at least one plan has a Yearly Price.

```html
<fieldset class="umbfy-pricing__billing"><legend class="umbfy-visually-hidden">Billing period</legend>
  <label class="umbfy-pricing__billing-option"><input class="umbfy-pricing__billing-input" type="radio" name="umbfy-billing-{block}" value="monthly" checked><span>Monthly</span></label>
  <label class="umbfy-pricing__billing-option"><input … value="yearly"><span>Yearly</span><span class="umbfy-pricing__save">Save 20%</span></label>
</fieldset>
…
<p class="umbfy-pricing__price">
  <span data-billing="monthly"><span class="umbfy-pricing__amount">€29</span>…</span>
  <span data-billing="yearly"><span class="umbfy-pricing__amount">€23</span>…</span>
</p>
```

- **No script.** The radios are native (keyboard, screen readers). The stylesheet shows the prices of the checked option with `:has()`.
- **Fallback.** Browsers without `:has()` keep the monthly prices.
- **Plans without a yearly price** show the same price in both modes.

## Comparison Table

- **Rows come from the plans' own Features**, in the order plans first list them. The same line in two plans (any case) is one row.
- **Cells.**
  - A plan that lists the feature: ✓ (screen readers: "Included").
  - A plan that lists it as not included, or does not list it: — ("Not included").
  - A line written `Label: value` (label up to 40 characters) shows the value in that plan's cell, e.g. `Storage: 10 GB`, `Users: Up to 3`.
- **Tip.** Write features as `Users: Up to 3` / `Users: Unlimited` rather than "Up to 3 users" / "Unlimited users", so they share one row.
- **Markup.**
  - A `<table>` inside a focusable, labelled scroll region.
  - Plan names are paragraphs in the column headers (headings are not allowed in table headers).
  - Each plan's price and buttons sit in its header.

## Upgrading to 0.85

- **Schema:** additive. The six new fields are added to existing installs; no content changes.
- **Markup:**
  - Plans are `<ul>` / `<li>` (was `div role="list"` / `article role="listitem"`).
  - The name carries `umbfy-pricing__name`, and the badge `umbfy-pricing__badge`.
  - The price is split into amount and period.
- **Styles:** Two Plans becomes Spotlight, Three Plans becomes Cards (which also centres two plans), Compact becomes List, and Comparison becomes a table.
- **Overrides:** sites that override `PricingTable/Default.cshtml` keep their markup. Custom CSS that targeted `.umbfy-pricing__plan h3`, `.umbfy-component--variant-two-plans` and the like should move to the classes above.
