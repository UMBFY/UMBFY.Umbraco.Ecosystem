import { html, css, svg, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";
import {
  dropdownFlexibleValue,
  readConfigItems,
  readDropdownLabel,
} from "../shared/dropdown-flexible.js";

const DEFAULT_STYLE = "Plain";

type BannerKind = "plain" | "muted" | "brand" | "dark" | "centred";

/**
 * Look of the page title band, drawn as it will appear: a band of the chosen colour with the title and the
 * breadcrumb trail above it. Click the chosen card again to go back to Plain.
 */
@customElement("umbfy-sk-page-banner-style-picker")
export class UmbfySkPageBannerStylePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = readDropdownLabel(raw);
  }

  public get value(): string[] | undefined {
    return dropdownFlexibleValue(this.#effective());
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._items = readConfigItems(config);
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _items: string[] = [];
  @state() private _selected?: string;

  #defaultLabel(): string {
    return this._items.find((i) => bannerKind(i) === "plain") ?? this._items[0] ?? DEFAULT_STYLE;
  }

  #effective(): string | undefined {
    if (this._items.length === 0) return this._selected;
    if (this._selected && this._items.includes(this._selected)) return this._selected;
    return this.#defaultLabel();
  }

  #toggle(label: string): void {
    if (this.readonly) return;
    this._selected = this.#effective() === label ? this.#defaultLabel() : label;
    this.value = dropdownFlexibleValue(this._selected);
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._items.length === 0) {
      return html`<p class="sk-help">No page banner looks are configured.</p>`;
    }
    const active = this.#effective();
    return html`
      <div class="sk-editor">
        <p class="sk-help">
          The band carrying a page's title, on pages that do not open with a Hero. Click the chosen look again to
          reset to Plain.
        </p>
        <div class="grid" role="group" aria-label="Page banner look">
          ${this._items.map((label) => {
            const kind = bannerKind(label);
            const checked = label === active;
            return html`
              <button
                type="button"
                role="checkbox"
                aria-checked=${checked ? "true" : "false"}
                class="card ${checked ? "is-selected" : ""}"
                ?disabled=${this.readonly}
                @click=${() => this.#toggle(label)}
              >
                <span class="card-top">
                  <span class="sketch sketch--${kind}" aria-hidden="true">
                    <span class="crumbs"><i></i><i></i><i></i></span>
                    <span class="title"></span>
                  </span>
                  <span class="tick" aria-hidden="true">${checked ? checkSvg() : nothing}</span>
                </span>
                <strong>${BANNER_TITLES[kind]}</strong>
                <span class="meta">${BANNER_HELP[kind]}</span>
              </button>
            `;
          })}
        </div>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 0.35rem;
        text-align: left;
        border: 1px solid var(--uui-color-border);
        border-radius: 10px;
        background: var(--uui-color-surface);
        padding: var(--uui-size-space-3);
        cursor: pointer;
        font: inherit;
        color: inherit;
      }
      .card:hover {
        border-color: var(--uui-color-border-emphasis);
      }
      .card:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .card-top {
        display: flex;
        align-items: flex-start;
        justify-content: space-between;
        gap: 0.5rem;
      }
      .sketch {
        flex: 1;
        display: flex;
        flex-direction: column;
        justify-content: center;
        gap: 0.3rem;
        min-height: 2.6rem;
        padding: 0.4rem 0.45rem;
        border-radius: 6px;
        background: var(--uui-color-surface-alt);
      }
      .crumbs {
        display: flex;
        gap: 0.2rem;
      }
      .crumbs i {
        display: block;
        height: 0.2rem;
        width: 0.7rem;
        border-radius: 1px;
        background: var(--uui-color-text-alt);
        opacity: 0.55;
      }
      .title {
        display: block;
        height: 0.5rem;
        width: 3.2rem;
        border-radius: 1px;
        background: var(--uui-color-text-alt);
        opacity: 0.85;
      }
      .sketch--muted {
        background: color-mix(in srgb, var(--uui-color-text-alt) 12%, var(--uui-color-surface));
      }
      .sketch--brand {
        background: var(--uui-color-selected);
      }
      .sketch--brand .title,
      .sketch--dark .title {
        background: var(--uui-color-surface);
        opacity: 1;
      }
      .sketch--brand .crumbs i,
      .sketch--dark .crumbs i {
        background: var(--uui-color-surface);
        opacity: 0.75;
      }
      .sketch--dark {
        background: #1f2937;
      }
      .sketch--centred {
        align-items: center;
        background: var(--uui-color-surface);
        border-bottom: 1px solid var(--uui-color-border);
        border-radius: 6px 6px 0 0;
      }
      .tick svg {
        width: 1rem;
        height: 1rem;
        fill: var(--uui-color-selected);
      }
      .meta {
        font-size: 0.8rem;
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

function bannerKind(label: string): BannerKind {
  const lower = label.toLowerCase();
  if (lower.includes("muted")) return "muted";
  if (lower.includes("brand")) return "brand";
  if (lower.includes("dark")) return "dark";
  if (lower.includes("centred") || lower.includes("centered")) return "centred";
  return "plain";
}

const BANNER_TITLES: Record<BannerKind, string> = {
  plain: "Plain",
  muted: "Muted band",
  brand: "Brand band",
  dark: "Dark band",
  centred: "Centred",
};

const BANNER_HELP: Record<BannerKind, string> = {
  plain: "Title on the page background",
  muted: "A quiet full-width band",
  brand: "The brand colour, light text",
  dark: "The theme's dark surface",
  centred: "Centred, with a rule beneath",
};

function checkSvg() {
  return svg`<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M6.2 11.4 2.8 8l1.1-1.1 2.3 2.3 5-5L12.3 5.3 6.2 11.4Z"/></svg>`;
}

export default UmbfySkPageBannerStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-page-banner-style-picker": UmbfySkPageBannerStylePickerElement;
  }
}
