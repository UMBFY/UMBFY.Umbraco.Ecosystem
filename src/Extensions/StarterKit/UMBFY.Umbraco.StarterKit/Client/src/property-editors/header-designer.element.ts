import { css, html, nothing, customElement, property, state, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import {
  HEADER_CHOICES,
  isEmptyDesign,
  presetDefault,
  setHeaderOption,
  toHeaderDesign,
  type HeaderDesign,
  type HeaderOption,
} from "../shared/header-design.js";

interface Group {
  title: string;
  help?: string;
  options: Array<[HeaderOption | "hideOnScroll", string, string?]>;
}

const GROUPS: Group[] = [
  {
    title: "Layout",
    options: [
      ["logoPosition", "Logo", "Centre splits the menu around the logo."],
      ["menuAlign", "Menu"],
      ["ctaPosition", "Buttons"],
      ["width", "Width"],
    ],
  },
  {
    title: "Size & spacing",
    options: [
      ["height", "Height"],
      ["paddingX", "Side padding"],
      ["paddingY", "Top & bottom padding"],
      ["menuGap", "Space between menu items"],
    ],
  },
  {
    title: "Look",
    options: [
      ["background", "Background", "Transparent applies over an opening Hero; elsewhere the header stays solid. Brand colour and Dark suit a light (white) logo."],
      ["borderPosition", "Border"],
      ["borderWidth", "Border width"],
      ["radius", "Corners", "Most visible on the Floating style."],
      ["shadow", "Shadow"],
      ["offset", "Distance from the top", "Floating style only."],
    ],
  },
  {
    title: "Scrolling",
    help: "Applies to sticky headers.",
    options: [
      ["scrollBackground", "After scrolling"],
      ["hideOnScroll", "Hide while scrolling down", "It comes back as soon as the visitor scrolls up."],
    ],
  },
  {
    title: "Phones",
    options: [["mobileLayout", "Menu on phones"]],
  },
];

/**
 * Header Design (SK-08.4.3): fine-tunes the chosen Header Style with fixed, validated choices. Every
 * option starts on "Default", which keeps the style exactly as designed.
 */
@customElement("umbfy-sk-header-designer")
export class UmbfySkHeaderDesignerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._design = toHeaderDesign(raw);
  }

  public get value(): HeaderDesign | undefined {
    return isEmptyDesign(this._design) ? undefined : this._design;
  }

  @state() private _design: HeaderDesign = {};
  @state() private _variant?: string;

  constructor() {
    super();
    // Show what "Default" means for the Header Style picked on the same node.
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, async (dataset) => {
      if (!dataset) return;
      this.observe(await dataset.propertyValueByAlias<unknown>("headerVariant"), (v) => {
        const id = Array.isArray(v) ? v[0] : v;
        this._variant = typeof id === "string" && id ? id : "standard";
      });
    });
  }

  #set<K extends keyof HeaderDesign>(key: K, value: HeaderDesign[K] | null): void {
    this._design = setHeaderOption(this._design, key, value);
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    return html`
      <div class="hd-head">
        <p class="hd-help">Choices refine the <strong>Header Style</strong>. <em>Default</em> keeps the style as designed.</p>
        ${isEmptyDesign(this._design)
          ? nothing
          : html`<button type="button" class="hd-link" @click=${() => { this._design = {}; this.dispatchEvent(new UmbChangeEvent()); }}>Reset all to default</button>`}
      </div>
      ${GROUPS.map((group) => html`
        <details class="hd-group" ?open=${group.title === "Layout" || group.options.some(([o]) => this._design[o] != null)}>
          <summary>${group.title}${group.help ? html` <span class="hd-help">${group.help}</span>` : nothing}</summary>
          ${group.options.map(([option, label, help]) => (option === "hideOnScroll" ? this.#toggle(label, help) : this.#choice(option, label, help)))}
        </details>`)}
    `;
  }

  #choice(option: HeaderOption, label: string, help?: string): TemplateResult {
    const value = this._design[option] ?? null;
    return html`<div class="hd-field">
      <span class="hd-label" id=${`hd-${option}`}>${label}</span>
      ${help ? html`<span class="hd-help">${help}</span>` : nothing}
      <div class="hd-tiles" role="group" aria-labelledby=${`hd-${option}`}>
        <button type="button" class="hd-tile hd-tile--default" aria-pressed=${value == null}
          aria-label=${`Default: ${presetDefault(this._variant, option)}`} @click=${() => this.#set(option, null)}>
          Default <span class="hd-help" aria-hidden="true">${presetDefault(this._variant, option)}</span>
        </button>
        ${HEADER_CHOICES[option].map(([id, name]) => html`<button type="button" class="hd-tile" aria-pressed=${value === id}
          @click=${() => this.#set(option, id as never)}>${name}</button>`)}
      </div>
    </div>`;
  }

  #toggle(label: string, help?: string): TemplateResult {
    const on = this._design.hideOnScroll === true;
    return html`<label class="hd-check">
      <input type="checkbox" .checked=${on} @change=${(e: Event) => this.#set("hideOnScroll", (e.target as HTMLInputElement).checked ? true : null)} />
      <span><span class="hd-label">${label}</span>${help ? html`<span class="hd-help">${help}</span>` : nothing}</span>
    </label>`;
  }

  static override styles = css`
    :host { display: block; font-family: var(--uui-font-family), sans-serif; }
    .hd-head { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; margin-bottom: 8px; }
    .hd-help { display: block; color: var(--uui-color-text-alt); font-size: 12px; font-weight: 400; }
    summary .hd-help { display: inline; }
    .hd-link { background: none; border: 0; padding: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; font: inherit; }
    .hd-group { border: 1px solid var(--uui-color-border); border-radius: 8px; padding: 8px 12px; margin-bottom: 8px; }
    summary { cursor: pointer; font-weight: 700; padding: 4px 0; }
    .hd-field { display: grid; gap: 4px; margin: 10px 0; }
    .hd-label { font-weight: 600; }
    .hd-tiles { display: flex; flex-wrap: wrap; gap: 6px; }
    .hd-tile {
      font: inherit; font-size: 13px; padding: 6px 12px; border: 1px solid var(--uui-color-border); border-radius: 999px;
      background: var(--uui-color-surface); color: inherit; cursor: pointer; display: inline-flex; gap: 6px; align-items: baseline;
    }
    .hd-tile[aria-pressed="true"] { background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); border-color: var(--uui-color-selected); }
    .hd-tile[aria-pressed="true"] .hd-help { color: inherit; opacity: .85; }
    .hd-tile--default .hd-help { display: inline; font-size: 11px; }
    .hd-tile:focus-visible, .hd-link:focus-visible, summary:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .hd-check { display: flex; gap: 8px; align-items: flex-start; margin: 10px 0; }
  `;
}

export default UmbfySkHeaderDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-header-designer": UmbfySkHeaderDesignerElement;
  }
}
