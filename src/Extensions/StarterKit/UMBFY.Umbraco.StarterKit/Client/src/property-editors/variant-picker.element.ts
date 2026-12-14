import {
  html,
  css,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";
import { componentFor, describeVariant, registeredVariants, type RegisteredVariant } from "../shared/variants.js";

/**
 * Visual variant picker for UMBFY components.
 *
 * Runs on the built-in "Umbraco.DropDown.Flexible" schema: the data type's `items` list holds
 * the variant ids, and the value is stored exactly like the standard dropdown (string array).
 * Swapping the data type back to the standard dropdown UI therefore never loses data.
 */
@customElement("umbfy-sk-variant-picker")
export class UmbfySkVariantPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    if (Array.isArray(raw)) {
      this._selected = typeof raw[0] === "string" ? raw[0] : undefined;
    } else if (typeof raw === "string" && raw.length > 0) {
      this._selected = raw.startsWith("[") ? safeFirst(raw) : raw;
    } else {
      this._selected = undefined;
    }
  }

  public get value(): string[] {
    return this._selected ? [this._selected] : [];
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    const items = config?.getValueByAlias<unknown>("items");
    this._items = Array.isArray(items)
      ? items
          .map((i) => (typeof i === "string" ? i : (i as { value?: string })?.value))
          .filter((i): i is string => typeof i === "string" && i.length > 0)
      : [];

    // #438: names and lines for the layouts a developer registered, written onto the data type by the installer.
    this._registered = registeredVariants(config?.getValueByAlias<unknown>("customVariants"));
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state()
  private _items: string[] = [];

  @state()
  private _selected?: string;

  @state()
  private _registered: RegisteredVariant[] = [];

  #select(id: string): void {
    if (this.readonly) return;
    this._selected = id;
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._items.length === 0) {
      return html`<p class="sk-help">No styles are configured for this component.</p>`;
    }

    // Unset value = the component's default (first item), shown as selected so editors never see "nothing".
    const active = this._selected && this._items.includes(this._selected) ? this._selected : this._items[0];
    const component = componentFor(this._items);
    return html`
      <div class="grid" role="radiogroup" aria-label="Style">
        ${this._items.map((id) => {
          const variant = describeVariant(id, component, this._registered);
          const checked = id === active;
          return html`
            <button
              type="button"
              role="radio"
              aria-checked=${checked ? "true" : "false"}
              class="card ${checked ? "is-selected" : ""}"
              ?disabled=${this.readonly}
              @click=${() => this.#select(id)}
            >
              <span class="thumb" data-layout=${variant.layout} aria-hidden="true">
                <i></i><i></i><i></i>
              </span>
              <span class="name">${variant.name}</span>
              ${variant.description ? html`<span class="desc">${variant.description}</span>` : null}
            </button>
          `;
        })}
      </div>
      ${this._selected && !this._items.includes(this._selected)
        ? html`<p class="sk-help">The saved style “${this._selected}” is no longer available; the default is used.</p>`
        : null}
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        appearance: none;
        display: grid;
        gap: var(--uui-size-space-1);
        align-content: start;
        text-align: start;
        padding: var(--uui-size-space-3);
        font: inherit;
        color: var(--uui-color-text);
        background: var(--uui-color-surface);
        border: 2px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        cursor: pointer;
      }
      .card:hover {
        border-color: var(--uui-color-border-emphasis);
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .card:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .name {
        font-weight: 600;
      }
      .desc {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
      /* Tiny schematic thumbnails so editors recognise layouts at a glance. */
      .thumb {
        display: grid;
        gap: 3px;
        height: 3.25rem;
        padding: 6px;
        margin-bottom: var(--uui-size-space-1);
        background: var(--uui-color-surface-alt);
        border-radius: 4px;
        grid-template-columns: 1fr;
        grid-template-rows: 6px 4px 4px;
        align-content: center;
      }
      .thumb i {
        display: block;
        background: var(--uui-color-border-emphasis);
        border-radius: 2px;
      }
      .thumb[data-layout="center"] {
        justify-items: center;
      }
      .thumb[data-layout="center"] i {
        width: 70%;
      }
      .thumb[data-layout="split-left"],
      .thumb[data-layout="split-right"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 1fr 1fr;
      }
      .thumb[data-layout="split-left"] i:first-child,
      .thumb[data-layout="split-right"] i:first-child {
        grid-row: 1 / span 2;
        grid-column: 2;
        background: var(--uui-color-selected);
        opacity: 0.4;
      }
      .thumb[data-layout="split-right"] i:first-child {
        grid-column: 1;
      }
      .thumb[data-layout="grid"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
      }
      .thumb[data-layout="background"] {
        background: var(--uui-color-selected);
        opacity: 0.6;
        justify-items: center;
      }
      .thumb[data-layout="background"] i {
        width: 60%;
        background: var(--uui-color-surface);
      }
      .thumb[data-layout="compact"] {
        grid-template-rows: 4px;
        height: 2rem;
      }
      .thumb[data-layout="compact"] i:not(:first-child) {
        display: none;
      }
      /* Short centred copy above a wide product shot (Hero › Product Showcase). */
      .thumb[data-layout="showcase"] {
        grid-template-rows: 4px 3px 1fr;
        justify-items: center;
        align-content: stretch;
      }
      .thumb[data-layout="showcase"] i:nth-child(1) {
        width: 60%;
      }
      .thumb[data-layout="showcase"] i:nth-child(2) {
        width: 40%;
      }
      .thumb[data-layout="showcase"] i:nth-child(3) {
        width: 100%;
        margin-top: 2px;
        background: var(--uui-color-selected);
        opacity: 0.4;
      }
      /* Copy beside a form card (Hero › Split with Form): the card is outlined like a form panel. */
      .thumb[data-layout="form"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 4px 3px 3px;
        column-gap: 6px;
      }
      .thumb[data-layout="form"] i:first-child {
        grid-column: 2;
        grid-row: 1 / span 3;
        background: var(--uui-color-surface);
        border: 2px solid var(--uui-color-selected);
        opacity: 0.6;
      }
      /* One row: copy on the left, a button on the right (CTA Banner › Horizontal). */
      .thumb[data-layout="strip"] {
        grid-template-columns: 1fr 1fr 28%;
        grid-template-rows: 5px 4px;
        column-gap: 4px;
        height: 2.5rem;
      }
      .thumb[data-layout="strip"] i:nth-child(1) {
        grid-column: 1 / span 2;
      }
      .thumb[data-layout="strip"] i:nth-child(2) {
        grid-column: 1;
      }
      .thumb[data-layout="strip"] i:nth-child(3) {
        grid-column: 3;
        grid-row: 1 / span 2;
        background: var(--uui-color-selected);
        opacity: 0.6;
      }
      /* Three outlined cells (Feature Grid › Bordered Cards). */
      .thumb[data-layout="outlined"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
      }
      .thumb[data-layout="outlined"] i {
        background: transparent;
        border: 2px solid var(--uui-color-border-emphasis);
      }
      /* Rows with a small mark beside each line (Feature Grid › Minimal List). */
      .thumb[data-layout="list"] {
        grid-template-rows: repeat(3, 4px);
        row-gap: 7px;
      }
      .thumb[data-layout="list"] i {
        width: 80%;
        border-left: 6px solid var(--uui-color-selected);
      }
      /* One large leading tile beside two small ones (Feature Grid › Featured First). */
      .thumb[data-layout="featured"] {
        grid-template-columns: 2fr 1fr;
        grid-template-rows: 1fr 1fr;
        align-content: stretch;
      }
      .thumb[data-layout="featured"] i:first-child {
        grid-row: 1 / span 2;
        background: var(--uui-color-selected);
        opacity: 0.5;
      }
      /* Copy above a wide media block (Content + Media › Image Bottom). */
      .thumb[data-layout="stack-bottom"] {
        grid-template-rows: 4px 3px 1fr;
        align-content: stretch;
      }
      .thumb[data-layout="stack-bottom"] i:nth-child(1) {
        width: 60%;
      }
      .thumb[data-layout="stack-bottom"] i:nth-child(2) {
        width: 40%;
      }
      .thumb[data-layout="stack-bottom"] i:nth-child(3) {
        margin-top: 2px;
        background: var(--uui-color-selected);
        opacity: 0.4;
      }
      /* A card overlapping a large media block (Content + Media › Overlapping). */
      .thumb[data-layout="overlap"] {
        grid-template-columns: repeat(6, 1fr);
        grid-template-rows: 1fr;
        align-items: center;
      }
      .thumb[data-layout="overlap"] i:nth-child(1) {
        grid-column: 1 / span 4;
        grid-row: 1;
        height: 100%;
        background: var(--uui-color-selected);
        opacity: 0.4;
      }
      .thumb[data-layout="overlap"] i:nth-child(2) {
        grid-column: 4 / -1;
        grid-row: 1;
        height: 60%;
        background: var(--uui-color-surface);
        border: 2px solid var(--uui-color-border-emphasis);
      }
      .thumb[data-layout="overlap"] i:nth-child(3) {
        display: none;
      }
      /* Media up to the edge of the thumbnail (Content + Media › Split Screen). */
      .thumb[data-layout="edge-right"],
      .thumb[data-layout="edge-left"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 4px 3px 3px;
        column-gap: 6px;
        padding-inline-end: 0;
      }
      .thumb[data-layout="edge-left"] {
        padding-inline: 0 6px;
      }
      .thumb[data-layout="edge-right"] i:first-child,
      .thumb[data-layout="edge-left"] i:first-child {
        grid-column: 2;
        grid-row: 1 / -1;
        align-self: stretch;
        margin-block: -6px;
        border-radius: 0;
        background: var(--uui-color-selected);
        opacity: 0.4;
      }
      .thumb[data-layout="edge-left"] i:first-child {
        grid-column: 1;
      }
      /* Copy beside media in a tinted frame (Content + Media › Contained Media). */
      .thumb[data-layout="contained"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 1fr 1fr;
      }
      .thumb[data-layout="contained"] i:first-child {
        grid-column: 2;
        grid-row: 1 / span 2;
        background: var(--uui-color-selected);
        opacity: 0.4;
        outline: 3px solid var(--uui-color-border);
        outline-offset: -1px;
        box-shadow: 0 0 0 4px var(--uui-color-border);
      }
      /* A full-width lead above two cells (Testimonials › Highlighted Quote). */
      .thumb[data-layout="lead-row"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 1fr 1fr;
        align-content: stretch;
      }
      .thumb[data-layout="lead-row"] i:first-child {
        grid-column: 1 / -1;
        background: var(--uui-color-selected);
        opacity: 0.5;
      }
      /* Cells running off the edge, with arrows (Testimonials › Carousel). */
      .thumb[data-layout="carousel"] {
        grid-template-columns: 1fr 1fr 0.5fr;
        grid-template-rows: 1fr;
        padding-inline-end: 0;
        align-content: stretch;
      }
      .thumb[data-layout="carousel"] i {
        border: 2px solid var(--uui-color-border-emphasis);
        background: transparent;
      }
      .thumb[data-layout="carousel"] i:last-child {
        border-right: 0;
        border-radius: 2px 0 0 2px;
      }
      /* Columns of cells with different heights (Testimonials › Wall of Quotes). */
      .thumb[data-layout="masonry"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
        align-items: start;
      }
      .thumb[data-layout="masonry"] i:nth-child(1) {
        height: 100%;
      }
      .thumb[data-layout="masonry"] i:nth-child(2) {
        height: 60%;
      }
      .thumb[data-layout="masonry"] i:nth-child(3) {
        height: 80%;
      }
      /* Three cells, the middle one filled and taller (Pricing › Spotlight). */
      .thumb[data-layout="spotlight"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
        align-items: center;
      }
      .thumb[data-layout="spotlight"] i {
        height: 70%;
        background: transparent;
        border: 2px solid var(--uui-color-border-emphasis);
      }
      .thumb[data-layout="spotlight"] i:nth-child(2) {
        height: 100%;
        border-color: var(--uui-color-selected);
        background: var(--uui-color-selected);
        opacity: 0.6;
      }
      /* Header row above ruled rows (Pricing › Comparison Table). */
      .thumb[data-layout="table"] {
        grid-template-rows: 8px repeat(2, 3px);
        row-gap: 6px;
        align-content: center;
      }
      .thumb[data-layout="table"] i {
        border-radius: 0;
        background: transparent;
        border-bottom: 2px solid var(--uui-color-border-emphasis);
      }
      .thumb[data-layout="table"] i:first-child {
        background: var(--uui-color-selected);
        opacity: 0.5;
        border-bottom: 0;
      }
      /* Full-width outlined rows (Pricing › List). */
      .thumb[data-layout="rows"] {
        grid-template-rows: repeat(3, 1fr);
        align-content: stretch;
        row-gap: 3px;
      }
      .thumb[data-layout="rows"] i {
        background: transparent;
        border: 2px solid var(--uui-color-border-emphasis);
        box-shadow: inset -14px 0 0 -10px var(--uui-color-selected);
      }
      /* Columns divided by lines, no cards (Pricing › Minimal). */
      .thumb[data-layout="columns"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
        column-gap: 0;
        align-content: stretch;
      }
      .thumb[data-layout="columns"] i {
        border-radius: 0;
        background: transparent;
        border-inline-start: 2px solid var(--uui-color-border-emphasis);
      }
      .thumb[data-layout="columns"] i:first-child {
        border-inline-start: 0;
        border-top: 3px solid var(--uui-color-selected);
      }
      /* Lines with a toggle at the end, the middle one open (Accordion › List). */
      .thumb[data-layout="accordion"],
      .thumb[data-layout="accordion-columns"],
      .thumb[data-layout="accordion-split"],
      .thumb[data-layout="numbered"] {
        grid-template-rows: 6px 14px 6px;
        row-gap: 4px;
        align-content: center;
      }
      .thumb[data-layout^="accordion"] i,
      .thumb[data-layout="numbered"] i {
        border-radius: 0;
        background: transparent;
        border-bottom: 2px solid var(--uui-color-border-emphasis);
        box-shadow: inset -6px 0 0 -3px var(--uui-color-selected);
      }
      .thumb[data-layout^="accordion"] i:nth-child(2),
      .thumb[data-layout="numbered"] i:nth-child(2) {
        background: var(--uui-color-selected);
        opacity: 0.35;
      }
      /* Two columns of lines (Accordion › Two Columns). */
      .thumb[data-layout="accordion-columns"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 6px 6px;
        column-gap: 6px;
      }
      .thumb[data-layout="accordion-columns"] i:nth-child(2) {
        background: transparent;
        opacity: 1;
      }
      /* A heading column beside the lines (Accordion › Side by Side). */
      .thumb[data-layout="accordion-split"] {
        padding-inline-start: 40%;
        background: linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) 6px 8px / calc(40% - 14px) 5px no-repeat,
          var(--uui-color-surface-alt);
      }
      /* A number before each line (Accordion › Numbered). */
      .thumb[data-layout="numbered"] i {
        border-left: 6px solid var(--uui-color-selected);
      }
      /* Tabs above a panel: a row of tab marks, then content lines. */
      .thumb[data-layout^="tabs-"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 7px 1fr;
        column-gap: 3px;
        row-gap: 5px;
        align-content: stretch;
      }
      .thumb[data-layout^="tabs-"] i {
        border-radius: 1px;
        height: 7px;
        opacity: 0.5;
      }
      .thumb[data-layout^="tabs-"] i:first-child {
        background: var(--uui-color-selected);
        opacity: 1;
      }
      .thumb[data-layout^="tabs-"]::after {
        content: "";
        grid-column: 1 / -1;
        border-radius: 2px;
        background: repeating-linear-gradient(var(--uui-color-border-emphasis) 0 3px, transparent 3px 7px);
        opacity: 0.6;
      }
      .thumb[data-layout="tabs-underline"] i {
        height: 5px;
        border-bottom: 2px solid var(--uui-color-border-emphasis);
        background: transparent;
      }
      .thumb[data-layout="tabs-underline"] i:first-child {
        border-bottom-color: var(--uui-color-selected);
        background: transparent;
      }
      .thumb[data-layout="tabs-pills"] i {
        border-radius: 99px;
      }
      .thumb[data-layout="tabs-boxed"] {
        row-gap: 0;
      }
      .thumb[data-layout="tabs-boxed"] i {
        background: transparent;
        border: 2px solid var(--uui-color-border-emphasis);
        border-bottom: 0;
        border-radius: 2px 2px 0 0;
      }
      .thumb[data-layout="tabs-boxed"]::after {
        border: 2px solid var(--uui-color-border-emphasis);
        border-top: 0;
      }
      .thumb[data-layout="tabs-segmented"] {
        padding-inline: 18%;
        column-gap: 1px;
      }
      .thumb[data-layout="tabs-segmented"] i {
        border-radius: 99px;
        background: var(--uui-color-border);
        opacity: 1;
      }
      .thumb[data-layout="tabs-segmented"]::after {
        margin-inline: -20%;
      }
      /* Side tabs: a column of tab marks beside the content. */
      .thumb[data-layout="tabs-side"] {
        grid-template-columns: 30% 1fr;
        grid-template-rows: repeat(3, 6px);
        row-gap: 4px;
        column-gap: 6px;
        align-content: center;
      }
      .thumb[data-layout="tabs-side"] i {
        grid-column: 1;
        height: 6px;
      }
      .thumb[data-layout="tabs-side"]::after {
        grid-column: 2;
        grid-row: 1 / -1;
      }
      /* Statistics (0.88): each mark is a big figure over a short label line. */
      .thumb[data-layout^="stats-"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
        column-gap: 5px;
        align-content: stretch;
      }
      .thumb[data-layout^="stats-"] i {
        border-radius: 3px;
        background:
          linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) center 34% / 62% 7px no-repeat,
          linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) center 72% / 42% 3px no-repeat;
        opacity: 1;
      }
      .thumb[data-layout="stats-row"] {
        grid-template-rows: 50%;
        align-content: center;
        column-gap: 2px;
      }
      .thumb[data-layout="stats-cards"] i {
        border: 2px solid var(--uui-color-border-emphasis);
      }
      .thumb[data-layout="stats-band"] {
        background: var(--uui-color-selected);
      }
      .thumb[data-layout="stats-band"] i {
        background:
          linear-gradient(#fff, #fff) center 34% / 62% 7px no-repeat,
          linear-gradient(rgba(255, 255, 255, 0.6), rgba(255, 255, 255, 0.6)) center 72% / 42% 3px no-repeat;
      }
      .thumb[data-layout="stats-divided"] {
        column-gap: 0;
      }
      .thumb[data-layout="stats-divided"] i {
        border-radius: 0;
        border-inline-start: 2px solid var(--uui-color-border-emphasis);
      }
      .thumb[data-layout="stats-divided"] i:first-child {
        border-inline-start: 0;
      }
      .thumb[data-layout="stats-split"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 1fr 1fr;
        row-gap: 4px;
        padding-inline-start: 42%;
        background: linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) 6px 40% / calc(42% - 14px) 5px no-repeat,
          linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) 6px 58% / calc(30% - 14px) 3px no-repeat,
          var(--uui-color-surface-alt);
      }
      /* Logo Cloud (0.89): each mark is a logo shape. */
      .thumb[data-layout^="logos-"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr 1fr;
        gap: 6px 8px;
        align-content: center;
      }
      .thumb[data-layout^="logos-"] i {
        height: 10px;
        align-self: center;
        border-radius: 99px 3px 3px 99px;
        background: var(--uui-color-border-emphasis);
        opacity: 0.8;
      }
      .thumb[data-layout^="logos-"]::before,
      .thumb[data-layout^="logos-"]::after {
        content: "";
        height: 10px;
        align-self: center;
        border-radius: 99px 3px 3px 99px;
        background: var(--uui-color-border-emphasis);
        opacity: 0.8;
      }
      .thumb[data-layout="logos-row"],
      .thumb[data-layout="logos-marquee"] {
        grid-template-columns: repeat(5, 1fr);
        grid-template-rows: 1fr;
        gap: 5px;
      }
      .thumb[data-layout="logos-marquee"] {
        mask-image: linear-gradient(90deg, transparent, #000 18%, #000 82%, transparent);
        grid-template-columns: repeat(5, 1fr);
        margin-inline: -6px;
      }
      .thumb[data-layout="logos-bordered"] {
        gap: 0;
        border: 1px solid var(--uui-color-border-emphasis);
        padding: 0;
        background: repeating-linear-gradient(90deg, transparent 0 calc(33.3% - 1px), var(--uui-color-border-emphasis) calc(33.3% - 1px) 33.3%),
          linear-gradient(transparent calc(50% - 0.5px), var(--uui-color-border-emphasis) calc(50% - 0.5px) calc(50% + 0.5px), transparent calc(50% + 0.5px));
      }
      .thumb[data-layout="logos-bordered"] :is(i),
      .thumb[data-layout="logos-bordered"]::before,
      .thumb[data-layout="logos-bordered"]::after {
        margin-inline: 22%;
      }
      .thumb[data-layout="logos-faded"] i,
      .thumb[data-layout="logos-faded"]::before,
      .thumb[data-layout="logos-faded"]::after {
        opacity: 0.35;
      }
      .thumb[data-layout="logos-tiles"] i,
      .thumb[data-layout="logos-tiles"]::before,
      .thumb[data-layout="logos-tiles"]::after {
        height: 16px;
        border-radius: 4px;
        background: linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) center / 55% 5px no-repeat,
          var(--uui-color-surface);
        border: 1.5px solid var(--uui-color-border-emphasis);
        opacity: 1;
      }
      .thumb[data-layout="logos-split"] {
        grid-template-columns: 1fr 1fr;
        padding-inline-start: 42%;
        background: linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) 6px 40% / calc(42% - 14px) 5px no-repeat,
          linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) 6px 58% / calc(30% - 14px) 3px no-repeat,
          var(--uui-color-surface-alt);
      }
      /* 0.91 Team, Process, Case Studies, Page Listing: each mark is a person, a step, a project or a page. */
      .thumb:is([data-layout^="team-"], [data-layout^="steps-"], [data-layout^="work-"], [data-layout^="pages-"]) {
        --e: var(--uui-color-border-emphasis);
        --s: var(--uui-color-selected);
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
        gap: 6px;
      }
      .thumb:is([data-layout^="team-"], [data-layout^="steps-"], [data-layout^="work-"], [data-layout^="pages-"]) i {
        border-radius: 2px;
        background-color: transparent;
      }
      /* A person: photo, name, role. */
      .thumb[data-layout^="team-"] i {
        background: linear-gradient(var(--e), var(--e)) 50% 0 / 100% 58% no-repeat,
          linear-gradient(var(--s), var(--s)) 50% 80% / 70% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 50% 100% / 46% 2px no-repeat;
      }
      .thumb:is([data-layout="team-round"], [data-layout="team-compact"]) i {
        background: radial-gradient(circle at 50% 27%, var(--e) 0 28%, transparent 29%),
          linear-gradient(var(--s), var(--s)) 50% 80% / 70% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 50% 100% / 46% 2px no-repeat;
      }
      .thumb[data-layout="team-compact"] {
        grid-template-columns: repeat(5, 1fr);
        gap: 4px;
      }
      .thumb[data-layout="team-compact"]::before,
      .thumb[data-layout="team-compact"]::after {
        content: "";
        background: radial-gradient(circle at 50% 27%, var(--e) 0 28%, transparent 29%),
          linear-gradient(var(--s), var(--s)) 50% 80% / 70% 3px no-repeat;
      }
      .thumb[data-layout="team-cards"] i {
        border: 1.5px solid var(--e);
        border-radius: 3px;
        background-color: var(--uui-color-surface);
        background-size: 76% 46%, 56% 3px, 36% 2px;
        background-position: 50% 4px, 50% 78%, 50% 92%;
      }
      .thumb[data-layout="team-featured"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 1fr 1fr;
        gap: 4px 6px;
      }
      .thumb[data-layout="team-featured"] i:first-child {
        grid-column: 1 / -1;
        background: linear-gradient(var(--e), var(--e)) 0 0 / 30% 100% no-repeat,
          linear-gradient(var(--s), var(--s)) 40% 25% / 40% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 40% 70% / 50% 2px no-repeat;
      }
      .thumb[data-layout="team-featured"] i:not(:first-child) {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 34% 100% no-repeat,
          linear-gradient(var(--s), var(--s)) 90% 40% / 50% 3px no-repeat;
      }
      .thumb:is([data-layout="team-list"], [data-layout="steps-list"], [data-layout="pages-list"], [data-layout="pages-titles"]) {
        grid-template-columns: 1fr;
        grid-template-rows: repeat(3, 1fr);
        gap: 4px;
      }
      .thumb[data-layout="team-list"] i,
      .thumb[data-layout="pages-list"] i {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 14% 100% no-repeat,
          linear-gradient(var(--s), var(--s)) 20% 20% / 36% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 21% 85% / 62% 2px no-repeat;
      }
      .thumb[data-layout="team-list"] i {
        background-image: radial-gradient(circle at 7% 50%, var(--e) 0 5px, transparent 5.5px),
          linear-gradient(var(--s), var(--s)), linear-gradient(var(--e), var(--e));
        background-size: 100% 100%, 36% 3px, 62% 2px;
      }
      .thumb:is([data-layout="team-split"], [data-layout="steps-split"]) {
        grid-template-columns: 1fr 1fr;
        padding-inline-start: 42%;
        background: linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) 6px 40% / calc(42% - 14px) 5px no-repeat,
          linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) 6px 58% / calc(30% - 14px) 3px no-repeat,
          var(--uui-color-surface-alt);
      }
      .thumb[data-layout="team-split"] i:nth-child(3) {
        display: none;
      }
      /* A step: a numbered marker and its text. */
      .thumb[data-layout^="steps-"] i {
        background: radial-gradient(circle at 5px 5px, var(--s) 0 4px, transparent 4.5px),
          linear-gradient(var(--e), var(--e)) 0 70% / 80% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 0 95% / 60% 2px no-repeat;
      }
      .thumb[data-layout="steps-list"] i,
      .thumb[data-layout="steps-split"] i {
        background: radial-gradient(circle at 5px 50%, var(--s) 0 4px, transparent 4.5px),
          linear-gradient(var(--e), var(--e)) 14px 30% / 50% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 14px 85% / 70% 2px no-repeat;
      }
      .thumb[data-layout="steps-split"] {
        grid-template-columns: 1fr;
        grid-template-rows: repeat(3, 1fr);
        gap: 3px;
      }
      .thumb[data-layout="steps-row"] {
        background: linear-gradient(var(--e), var(--e)) 12px 11px / calc(100% - 24px) 1.5px no-repeat, var(--uui-color-surface-alt);
      }
      .thumb[data-layout="steps-timeline"] {
        grid-template-columns: 1fr;
        grid-template-rows: repeat(3, 1fr);
        gap: 3px;
        padding-inline-start: 10px;
        background: linear-gradient(var(--e), var(--e)) 14px 6px / 1.5px calc(100% - 12px) no-repeat, var(--uui-color-surface-alt);
      }
      .thumb[data-layout="steps-timeline"] i {
        background: radial-gradient(circle at 4px 50%, var(--s) 0 3.5px, transparent 4px),
          linear-gradient(var(--e), var(--e)) 14px 30% / 46% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 14px 85% / 66% 2px no-repeat;
      }
      .thumb[data-layout="steps-cards"] i {
        border: 1.5px solid var(--e);
        border-radius: 3px;
        background-color: var(--uui-color-surface);
        background-position: 4px 4px, 4px 70%, 4px 92%;
        background-size: 100% 100%, 70% 3px, 50% 2px;
      }
      .thumb[data-layout="steps-icons"] i {
        background: linear-gradient(var(--s), var(--s)) 0 0 / 11px 11px no-repeat,
          linear-gradient(var(--e), var(--e)) 0 70% / 80% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 0 95% / 60% 2px no-repeat;
      }
      .thumb[data-layout="steps-zigzag"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: repeat(3, 1fr);
        gap: 2px 12px;
        background: linear-gradient(var(--e), var(--e)) 50% 6px / 1.5px calc(100% - 12px) no-repeat, var(--uui-color-surface-alt);
      }
      .thumb[data-layout="steps-zigzag"] i {
        background: linear-gradient(var(--e), var(--e)) 100% 30% / 70% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 85% / 90% 2px no-repeat;
      }
      .thumb[data-layout="steps-zigzag"] i:nth-child(2) {
        grid-column: 2;
        grid-row: 2;
        background-position: 0 30%, 0 85%;
      }
      .thumb[data-layout="steps-zigzag"] i:nth-child(3) {
        grid-column: 1;
        grid-row: 3;
      }
      /* A project: image, title and its result. */
      .thumb[data-layout^="work-"] i {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 100% 60% no-repeat,
          linear-gradient(var(--e), var(--e)) 0 80% / 80% 3px no-repeat,
          linear-gradient(var(--s), var(--s)) 0 100% / 50% 2.5px no-repeat;
      }
      .thumb[data-layout="work-compact"] {
        grid-template-columns: repeat(4, 1fr);
        gap: 4px;
      }
      .thumb[data-layout="work-compact"]::before {
        content: "";
        background: linear-gradient(var(--e), var(--e)) 0 0 / 100% 60% no-repeat,
          linear-gradient(var(--e), var(--e)) 0 80% / 80% 3px no-repeat;
      }
      .thumb[data-layout="work-overlay"] i {
        background: linear-gradient(var(--uui-color-surface), var(--uui-color-surface)) 4px calc(100% - 9px) / 60% 3px no-repeat,
          linear-gradient(var(--s), var(--s)) 4px calc(100% - 4px) / 40% 2px no-repeat,
          var(--e);
      }
      .thumb[data-layout="work-featured"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 1.4fr 1fr;
        gap: 4px 6px;
      }
      .thumb[data-layout="work-featured"] i:first-child {
        grid-column: 1 / -1;
        background: linear-gradient(var(--e), var(--e)) 0 0 / 48% 100% no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 30% / 44% 3px no-repeat,
          linear-gradient(var(--s), var(--s)) 90% 70% / 30% 2.5px no-repeat;
      }
      .thumb[data-layout="work-featured"] i:not(:first-child) {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 40% 100% no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 50% / 50% 3px no-repeat;
      }
      .thumb[data-layout="work-rows"] {
        grid-template-columns: 1fr;
        grid-template-rows: 1fr 1fr;
        gap: 4px;
      }
      .thumb[data-layout="work-rows"] i {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 46% 100% no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 30% / 44% 3px no-repeat,
          linear-gradient(var(--s), var(--s)) 90% 75% / 30% 2.5px no-repeat;
      }
      .thumb[data-layout="work-rows"] i:nth-child(2) {
        background-position: 100% 0, 0 30%, 10% 75%;
      }
      .thumb[data-layout="work-rows"] i:nth-child(3) {
        display: none;
      }
      .thumb[data-layout="work-carousel"] {
        grid-template-columns: repeat(4, 1fr);
        margin-inline: -4px;
        mask-image: linear-gradient(90deg, #000 70%, transparent);
      }
      .thumb[data-layout="work-carousel"]::after {
        content: "";
        background: linear-gradient(var(--e), var(--e)) 0 0 / 100% 60% no-repeat;
      }
      /* A page: image, date, title. */
      .thumb[data-layout^="pages-"] i {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 100% 52% no-repeat,
          linear-gradient(var(--s), var(--s)) 0 68% / 40% 2px no-repeat,
          linear-gradient(var(--e), var(--e)) 0 88% / 85% 3px no-repeat;
      }
      .thumb[data-layout="pages-cards"] i {
        border: 1px solid var(--e);
        border-radius: 3px;
      }
      .thumb[data-layout="pages-compact"] {
        grid-template-columns: repeat(4, 1fr);
        gap: 4px;
      }
      .thumb[data-layout="pages-compact"]::before {
        content: "";
        background: linear-gradient(var(--e), var(--e)) 0 0 / 100% 40% no-repeat,
          linear-gradient(var(--e), var(--e)) 0 70% / 85% 3px no-repeat;
      }
      .thumb[data-layout="pages-compact"] i {
        background-size: 100% 40%, 40% 2px, 85% 3px;
        background-position: 0 0, 0 55%, 0 75%;
      }
      .thumb[data-layout="pages-featured"] {
        grid-template-columns: 1.6fr 1fr;
        grid-template-rows: 1fr 1fr;
        gap: 4px 6px;
      }
      .thumb[data-layout="pages-featured"] i:first-child {
        grid-row: 1 / -1;
        background-size: 100% 62%, 40% 2px, 85% 3px;
        background-position: 0 0, 0 78%, 0 96%;
      }
      .thumb[data-layout="pages-featured"] i:not(:first-child) {
        background: linear-gradient(var(--e), var(--e)) 0 0 / 40% 100% no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 50% / 50% 3px no-repeat;
      }
      .thumb[data-layout="pages-featured"] i:nth-child(3) {
        grid-column: 2;
      }
      .thumb[data-layout="pages-titles"] i {
        border-bottom: 1px solid var(--e);
        border-radius: 0;
        background: linear-gradient(var(--s), var(--s)) 0 40% / 58% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 40% / 20% 2px no-repeat;
      }
      /* 0.92 Gallery: each mark is an image. Video: the player (with its play button) and the text beside it. */
      .thumb:is([data-layout^="gallery-"], [data-layout^="video-"]) {
        --e: var(--uui-color-border-emphasis);
        --s: var(--uui-color-selected);
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
        gap: 4px;
      }
      .thumb:is([data-layout^="gallery-"], [data-layout^="video-"]) i,
      .thumb[data-layout^="gallery-"]::after {
        border-radius: 2px;
        background: var(--e);
      }
      .thumb[data-layout="gallery-grid"] i {
        align-self: center;
        aspect-ratio: 4 / 3;
      }
      .thumb[data-layout="gallery-masonry"] i {
        align-self: start;
        height: 100%;
      }
      .thumb[data-layout="gallery-masonry"] i:nth-child(2) {
        height: 62%;
      }
      .thumb[data-layout="gallery-masonry"] i:nth-child(3) {
        height: 82%;
      }
      .thumb[data-layout="gallery-featured"] {
        grid-template-columns: 2fr 1fr;
        grid-template-rows: 1fr 1fr;
      }
      .thumb[data-layout="gallery-featured"] i:first-child {
        grid-row: 1 / -1;
      }
      .thumb[data-layout="gallery-carousel"] {
        grid-template-columns: repeat(4, 1fr);
        margin-inline: -4px;
        mask-image: linear-gradient(90deg, #000 70%, transparent);
      }
      .thumb[data-layout="gallery-carousel"] i {
        align-self: center;
        aspect-ratio: 3 / 4;
      }
      .thumb:is([data-layout="gallery-carousel"], [data-layout="gallery-mosaic"])::after {
        content: "";
      }
      .thumb[data-layout="gallery-carousel"]::after {
        align-self: center;
        aspect-ratio: 3 / 4;
      }
      .thumb[data-layout="gallery-mosaic"] {
        grid-template-columns: repeat(4, 1fr);
        grid-template-rows: 1fr 1fr;
      }
      .thumb[data-layout="gallery-mosaic"] i:first-child {
        grid-column: span 2;
        grid-row: span 2;
      }
      .thumb[data-layout="gallery-mosaic"]::before {
        content: "";
        order: 1;
        border-radius: 2px;
        background: var(--e);
      }
      .thumb[data-layout="gallery-mosaic"]::after {
        order: 1;
      }
      .thumb[data-layout^="video-"] i:first-child {
        grid-column: 1 / -1;
        align-self: center;
        aspect-ratio: 16 / 9;
        background: radial-gradient(circle, var(--s) 0 5px, transparent 5.5px), var(--e);
      }
      .thumb[data-layout^="video-"] i:not(:first-child) {
        display: none;
      }
      .thumb[data-layout="video-centred"] i:first-child {
        justify-self: center;
        width: 66%;
      }
      .thumb:is([data-layout="video-text"], [data-layout="video-first"]) {
        background: linear-gradient(var(--s), var(--s)) 6px 40% / calc(36% - 12px) 5px no-repeat,
          linear-gradient(var(--e), var(--e)) 6px 58% / calc(28% - 12px) 3px no-repeat,
          var(--uui-color-surface-alt);
        padding-inline-start: 40%;
      }
      .thumb[data-layout="video-first"] {
        background-position: calc(100% - 6px) 40%, calc(100% - 6px) 58%, 0 0;
        padding-inline: 6px 40%;
      }
      /* 0.93 Icon List: each mark an icon beside a line. Countdown: the units as numbers. Schedule: time + session. */
      .thumb:is([data-layout^="icons-"], [data-layout^="timer-"], [data-layout^="agenda-"]) {
        --e: var(--uui-color-border-emphasis);
        --s: var(--uui-color-selected);
        grid-template-columns: 1fr;
        grid-template-rows: repeat(3, 1fr);
        gap: 4px;
      }
      .thumb:is([data-layout^="icons-"], [data-layout^="timer-"], [data-layout^="agenda-"]) i {
        border-radius: 2px;
        background-color: transparent;
      }
      .thumb[data-layout^="icons-"] i {
        background: radial-gradient(circle at 5px 50%, var(--s) 0 3px, transparent 3.5px),
          linear-gradient(var(--e), var(--e)) 14px 50% / 60% 3px no-repeat;
      }
      .thumb:is([data-layout="icons-columns"], [data-layout="icons-grid"]) {
        grid-template-columns: repeat(2, 1fr);
        grid-template-rows: repeat(2, 1fr);
      }
      .thumb[data-layout="icons-grid"] {
        grid-template-columns: repeat(3, 1fr);
        grid-template-rows: 1fr;
      }
      .thumb[data-layout="icons-grid"] i {
        background: radial-gradient(circle at 50% 30%, var(--s) 0 4px, transparent 4.5px),
          linear-gradient(var(--e), var(--e)) 50% 70% / 70% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 50% 88% / 50% 2px no-repeat;
      }
      .thumb[data-layout="icons-chips"] {
        grid-template-columns: repeat(3, auto);
        grid-template-rows: 1fr;
        align-content: center;
      }
      .thumb[data-layout="icons-chips"] i {
        height: 12px;
        width: 26px;
        border-radius: 6px;
        background: radial-gradient(circle at 6px 50%, var(--s) 0 2.5px, transparent 3px), color-mix(in srgb, var(--e) 45%, transparent);
      }
      .thumb[data-layout="icons-check"] i {
        background: radial-gradient(circle at 5px 50%, #15803d 0 4px, transparent 4.5px),
          linear-gradient(var(--e), var(--e)) 14px 50% / 60% 3px no-repeat;
      }
      .thumb[data-layout="icons-divided"] i {
        border-bottom: 1px solid var(--e);
        border-radius: 0;
      }
      .thumb[data-layout="icons-split"] {
        padding-inline-start: 42%;
        background: linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) 6px 40% / calc(42% - 14px) 5px no-repeat,
          linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) 6px 58% / calc(30% - 14px) 3px no-repeat,
          var(--uui-color-surface-alt);
      }
      .thumb[data-layout^="timer-"] {
        grid-template-columns: repeat(4, 1fr);
        grid-template-rows: 1fr;
        align-content: center;
      }
      .thumb[data-layout^="timer-"]::after {
        content: "";
      }
      .thumb[data-layout^="timer-"] i,
      .thumb[data-layout^="timer-"]::after {
        height: 22px;
        background: linear-gradient(var(--s), var(--s)) 50% 30% / 60% 8px no-repeat,
          linear-gradient(var(--e), var(--e)) 50% 90% / 70% 2px no-repeat;
      }
      .thumb:is([data-layout="timer-cards"], [data-layout="timer-split"], [data-layout="timer-banner"]) i,
      .thumb:is([data-layout="timer-cards"], [data-layout="timer-split"], [data-layout="timer-banner"])::after {
        border: 1px solid var(--e);
        border-radius: 3px;
      }
      .thumb[data-layout="timer-inline"] i,
      .thumb[data-layout="timer-inline"]::after {
        height: 10px;
        background: linear-gradient(var(--s), var(--s)) 0 50% / 45% 6px no-repeat,
          linear-gradient(var(--e), var(--e)) 100% 60% / 40% 2px no-repeat;
      }
      .thumb[data-layout="timer-minimal"] i,
      .thumb[data-layout="timer-minimal"]::after {
        background: linear-gradient(var(--s), var(--s)) 50% 50% / 60% 8px no-repeat;
      }
      .thumb:is([data-layout="timer-banner"], [data-layout="timer-split"]) {
        grid-template-columns: repeat(3, 1fr);
        padding-inline-start: 46%;
        background: linear-gradient(var(--uui-color-selected), var(--uui-color-selected)) 6px 40% / calc(46% - 14px) 5px no-repeat,
          linear-gradient(var(--uui-color-border-emphasis), var(--uui-color-border-emphasis)) 6px 58% / calc(32% - 14px) 3px no-repeat,
          var(--uui-color-surface-alt);
      }
      .thumb[data-layout="timer-banner"] {
        background-color: color-mix(in srgb, var(--uui-color-selected) 14%, var(--uui-color-surface-alt));
      }
      .thumb[data-layout="timer-split"]::after {
        display: none;
      }
      .thumb[data-layout^="agenda-"] i {
        border-bottom: 1px solid var(--e);
        border-radius: 0;
        background: linear-gradient(var(--s), var(--s)) 0 40% / 18% 3px no-repeat,
          linear-gradient(var(--e), var(--e)) 30% 40% / 50% 3px no-repeat;
      }
      .thumb[data-layout="agenda-tabs"] {
        grid-template-rows: 6px repeat(2, 1fr);
      }
      .thumb[data-layout="agenda-tabs"] i:first-child {
        border: 0;
        background: linear-gradient(var(--s), var(--s)) 0 0 / 22% 100% no-repeat,
          linear-gradient(var(--e), var(--e)) 30% 0 / 22% 100% no-repeat;
      }
      .thumb:is([data-layout="agenda-cards"]) i {
        border: 1px solid var(--e);
        border-radius: 3px;
        background-position: 4px 50%, 30% 50%;
      }
      .thumb[data-layout="agenda-compact"] {
        gap: 1px;
      }
      .thumb[data-layout="agenda-timeline"] i {
        border: 0;
        background: radial-gradient(circle at 4px 50%, var(--s) 0 3px, transparent 3.5px),
          linear-gradient(var(--e), var(--e)) 3px 0 / 2px 100% no-repeat,
          linear-gradient(var(--e), var(--e)) 14px 50% / 60% 3px no-repeat;
      }
      /* 0.94 Text Section: a heading bar above lines of text, laid out like each style. */
      .thumb[data-layout^="text-"] {
        --e: var(--uui-color-border-emphasis);
        --s: var(--uui-color-selected);
        grid-template-columns: 1fr;
        grid-template-rows: 6px 1fr;
        gap: 5px;
      }
      .thumb[data-layout^="text-"] i:first-child {
        width: 55%;
        border-radius: 2px;
        background: var(--s);
      }
      .thumb[data-layout^="text-"] i:nth-child(2) {
        border-radius: 0;
        background: repeating-linear-gradient(var(--e) 0 2px, transparent 2px 6px);
      }
      .thumb[data-layout^="text-"] i:nth-child(3) {
        display: none;
      }
      .thumb[data-layout="text-centred"] i {
        justify-self: center;
      }
      .thumb[data-layout="text-centred"] i:nth-child(2) {
        width: 80%;
      }
      .thumb[data-layout="text-narrow"] i:nth-child(2) {
        width: 60%;
      }
      .thumb[data-layout="text-beside"] {
        grid-template-columns: 1fr 2fr;
        grid-template-rows: 1fr;
        column-gap: 8px;
      }
      .thumb[data-layout="text-beside"] i:first-child {
        width: 100%;
        height: 6px;
      }
      .thumb[data-layout="text-columns"] i:nth-child(2) {
        background: repeating-linear-gradient(var(--e) 0 2px, transparent 2px 6px) 0 0 / 46% 100% no-repeat,
          repeating-linear-gradient(var(--e) 0 2px, transparent 2px 6px) 100% 0 / 46% 100% no-repeat;
      }
      .thumb[data-layout="text-highlight"] {
        padding: 8px 8px 8px 10px;
        border-inline-start: 3px solid var(--s);
        background-color: color-mix(in srgb, var(--uui-color-selected) 12%, var(--uui-color-surface-alt));
      }
      /* 0.96 Map & Location: a map tile (grid lines and a pin) and the details card, placed like each style. */
      .thumb[data-layout^="map-"] {
        --e: var(--uui-color-border-emphasis);
        --s: var(--uui-color-selected);
        --m: radial-gradient(circle at 50% 45%, var(--s) 0 2.5px, transparent 3px),
          repeating-linear-gradient(0deg, transparent 0 7px, color-mix(in srgb, var(--e) 45%, transparent) 7px 8px),
          repeating-linear-gradient(90deg, transparent 0 9px, color-mix(in srgb, var(--e) 45%, transparent) 9px 10px),
          color-mix(in srgb, #22c55e 16%, var(--uui-color-surface-alt));
        grid-template-columns: 2fr 3fr;
        grid-template-rows: 1fr;
        gap: 5px;
      }
      .thumb[data-layout^="map-"] i:first-child {
        border-radius: 2px;
        background: linear-gradient(var(--s), var(--s)) 0 0 / 70% 4px no-repeat,
          repeating-linear-gradient(transparent 0 7px, var(--e) 7px 9px, transparent 9px 11px) 0 8px / 90% 60% no-repeat,
          var(--uui-color-surface);
        box-shadow: inset 0 0 0 1px var(--e);
      }
      .thumb[data-layout^="map-"] i:nth-child(2) {
        border-radius: 2px;
        background: var(--m);
      }
      .thumb[data-layout^="map-"] i:nth-child(3) {
        display: none;
      }
      .thumb[data-layout="map-first"] i:nth-child(2) {
        order: -1;
      }
      .thumb[data-layout="map-first"] {
        grid-template-columns: 3fr 2fr;
      }
      .thumb[data-layout="map-banner"],
      .thumb[data-layout="map-card"] {
        grid-template-columns: 1fr;
        position: relative;
      }
      .thumb[data-layout="map-banner"] {
        padding-inline: 0;
      }
      .thumb[data-layout="map-banner"] i:nth-child(2),
      .thumb[data-layout="map-card"] i:nth-child(2) {
        grid-area: 1 / 1;
      }
      .thumb[data-layout="map-banner"] i:first-child,
      .thumb[data-layout="map-card"] i:first-child {
        grid-area: 1 / 1;
        z-index: 1;
        width: 40%;
        height: 60%;
        align-self: center;
        margin-inline-start: 10%;
      }
      .thumb[data-layout="map-card"] i:first-child {
        align-self: end;
        margin: 0 0 4px 4px;
        height: 50%;
      }
      .thumb[data-layout="map-stacked"] {
        grid-template-columns: 1fr;
        grid-template-rows: 3fr 2fr;
      }
      .thumb[data-layout="map-stacked"] i:nth-child(2) {
        order: -1;
      }
      .thumb[data-layout="map-only"] {
        grid-template-columns: 1fr;
      }
      .thumb[data-layout="map-only"] i:first-child {
        display: none;
      }
      /* 0.97 Safe Embed: a framed page with a play-like button; Code Block: code lines on a panel. */
      .thumb[data-layout^="embed-"],
      .thumb[data-layout^="code-"] {
        --e: var(--uui-color-border-emphasis);
        --s: var(--uui-color-selected);
        grid-template-columns: 1fr;
        grid-template-rows: 1fr;
      }
      .thumb[data-layout^="embed-"] i:first-child {
        border-radius: 3px;
        box-shadow: inset 0 0 0 1px var(--e);
        background: radial-gradient(circle at 50% 50%, var(--s) 0 5px, transparent 5.5px), var(--uui-color-surface-alt);
      }
      .thumb[data-layout^="embed-"] i:not(:first-child),
      .thumb[data-layout^="code-"] i:not(:first-child) {
        display: none;
      }
      .thumb[data-layout="embed-centred"] i:first-child {
        width: 70%;
        justify-self: center;
      }
      .thumb[data-layout="embed-beside"],
      .thumb[data-layout="code-beside"] {
        grid-template-columns: 2fr 3fr;
        gap: 6px;
      }
      .thumb[data-layout="embed-beside"] i:nth-child(2),
      .thumb[data-layout="code-beside"] i:nth-child(2) {
        display: block;
        order: -1;
        border-radius: 0;
        background: linear-gradient(var(--s), var(--s)) 0 20% / 80% 4px no-repeat,
          repeating-linear-gradient(transparent 0 5px, var(--e) 5px 7px) 0 60% / 90% 40% no-repeat;
      }
      .thumb[data-layout^="code-"] i:first-child {
        border-radius: 3px;
        background: linear-gradient(#94a3b8, #94a3b8) 8px 8px / 30% 3px no-repeat,
          linear-gradient(#38bdf8, #38bdf8) 14px 15px / 45% 3px no-repeat,
          linear-gradient(#94a3b8, #94a3b8) 14px 22px / 35% 3px no-repeat,
          linear-gradient(#a3e635, #a3e635) 8px 29px / 25% 3px no-repeat,
          #0f172a;
      }
      .thumb[data-layout="code-light"] i:first-child {
        background: linear-gradient(#475569, #475569) 8px 8px / 30% 3px no-repeat,
          linear-gradient(var(--s), var(--s)) 14px 15px / 45% 3px no-repeat,
          linear-gradient(#475569, #475569) 14px 22px / 35% 3px no-repeat,
          linear-gradient(#16a34a, #16a34a) 8px 29px / 25% 3px no-repeat,
          color-mix(in srgb, var(--uui-color-selected) 8%, var(--uui-color-surface-alt));
        box-shadow: inset 0 0 0 1px var(--e);
      }
      /* A large statement above the columns (Agency footer). */
      .thumb[data-layout="statement"] {
        grid-template-columns: 1fr 1fr;
        grid-template-rows: 14px 1fr;
      }
      .thumb[data-layout="statement"] i:first-child {
        grid-column: 1 / -1;
        width: 75%;
        background: var(--uui-color-selected);
        opacity: 0.5;
      }
    `,
  ];
}

function safeFirst(json: string): string | undefined {
  try {
    const parsed: unknown = JSON.parse(json);
    return Array.isArray(parsed) && typeof parsed[0] === "string" ? parsed[0] : undefined;
  } catch {
    return undefined;
  }
}

export default UmbfySkVariantPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-variant-picker": UmbfySkVariantPickerElement;
  }
}
