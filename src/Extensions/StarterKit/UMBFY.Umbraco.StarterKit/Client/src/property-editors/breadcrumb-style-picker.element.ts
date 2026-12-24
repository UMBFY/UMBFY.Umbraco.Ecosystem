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

const DEFAULT_STYLE = "Simple";

/**
 * Toggleable Breadcrumb Style cards (simple / pills / underline).
 * Click again to clear; empty selection falls back to Simple.
 */
@customElement("umbfy-sk-breadcrumb-style-picker")
export class UmbfySkBreadcrumbStylePickerElement extends UmbLitElement {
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
    return this._items.find((i) => styleKind(i) === "simple") ?? this._items[0] ?? DEFAULT_STYLE;
  }

  #effective(): string | undefined {
    if (this._items.length === 0) return this._selected;
    if (this._selected && this._items.includes(this._selected)) return this._selected;
    return this.#defaultLabel();
  }

  #toggle(label: string): void {
    if (this.readonly) return;
    const current = this.#effective();
    // Uncheck → default. Selecting default when already default keeps it.
    this._selected = current === label ? this.#defaultLabel() : label;
    this.value = dropdownFlexibleValue(this._selected);
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._items.length === 0) {
      return html`<p class="sk-help">No breadcrumb styles are configured.</p>`;
    }
    const active = this.#effective();
    return html`
      <div class="sk-editor">
        <p class="sk-help">
          Look of the trail: plain text, pill chips, underlined links, the theme's buttons, or a raised card that
          stays legible over a banner. Click the chosen look again to reset to Simple.
        </p>
        <div class="grid" role="group" aria-label="Breadcrumb style">
          ${this._items.map((label) => {
            const kind = styleKind(label);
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
                  <div class="sketch sketch--${kind}" aria-hidden="true">
                    <span></span><span></span><span></span>
                  </div>
                  <span class="tick" aria-hidden="true">${checked ? checkSvg() : nothing}</span>
                </span>
                <strong>${titleFor(label)}</strong>
                <span class="meta">${helpFor(kind)}</span>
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
        grid-template-columns: repeat(auto-fill, minmax(8.5rem, 1fr));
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
        display: flex;
        align-items: center;
        gap: 0.35rem;
        min-height: 2.25rem;
        flex: 1;
        padding: 0.4rem;
        border-radius: 6px;
        background: var(--uui-color-surface-alt);
      }
      .sketch span {
        display: block;
        height: 0.45rem;
        width: 1.6rem;
        background: var(--uui-color-text-alt);
        opacity: 0.7;
      }
      .sketch--simple span {
        border-radius: 1px;
      }
      .sketch--pills span {
        border-radius: 999px;
        background: color-mix(in srgb, var(--uui-color-selected) 35%, var(--uui-color-surface));
        height: 0.85rem;
        width: 2rem;
      }
      .sketch--underline span {
        border-radius: 0;
        box-shadow: inset 0 -2px 0 var(--uui-color-selected);
        background: transparent;
        border-bottom: 2px solid var(--uui-color-selected);
        height: 0.9rem;
        width: 1.8rem;
      }
      .sketch--buttons span {
        border-radius: 4px;
        border: 1.5px solid var(--uui-color-selected);
        background: transparent;
        height: 0.85rem;
        width: 1.9rem;
      }
      .sketch--buttons span:last-child {
        background: var(--uui-color-selected);
        border-color: var(--uui-color-selected);
      }
      .sketch--card {
        background: color-mix(in srgb, var(--uui-color-text-alt) 22%, var(--uui-color-surface));
      }
      .sketch--card span {
        border-radius: 2px;
        background: var(--uui-color-surface);
        box-shadow: 0 1px 3px rgba(0, 0, 0, 0.25);
        height: 0.6rem;
      }
      .tick {
        width: 1.15rem;
        height: 1.15rem;
        border-radius: 4px;
        border: 1.5px solid var(--uui-color-border);
        display: grid;
        place-items: center;
        flex-shrink: 0;
        background: var(--uui-color-surface);
        color: var(--uui-color-selected);
      }
      .card.is-selected .tick {
        border-color: var(--uui-color-selected);
        background: var(--uui-color-selected);
        color: var(--uui-color-selected-contrast, #fff);
      }
      .tick svg {
        width: 0.75rem;
        height: 0.75rem;
        fill: currentColor;
      }
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

type StyleKind = "simple" | "pills" | "underline" | "buttons" | "card";

function styleKind(label: string): StyleKind {
  const lower = label.toLowerCase();
  if (lower.includes("pill")) return "pills";
  if (lower.includes("underline")) return "underline";
  if (lower.includes("button")) return "buttons";
  if (lower.includes("card") || lower.includes("float")) return "card";
  return "simple";
}

const STYLE_TITLES: Record<StyleKind, string> = {
  simple: "Simple",
  pills: "Pills",
  underline: "Underline",
  buttons: "Buttons",
  card: "Floating card",
};

const STYLE_HELP: Record<StyleKind, string> = {
  simple: "Text with separators",
  pills: "Rounded crumbs",
  underline: "Active link underlined",
  buttons: "The theme's button shape",
  card: "A raised bar; legible over a banner",
};

function titleFor(label: string): string {
  return STYLE_TITLES[styleKind(label)];
}

function helpFor(kind: StyleKind): string {
  return STYLE_HELP[kind];
}

function checkSvg() {
  return svg`<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M6.2 11.4 2.8 8l1.1-1.1 2.3 2.3 5-5L12.3 5.3 6.2 11.4Z"/></svg>`;
}

export default UmbfySkBreadcrumbStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-breadcrumb-style-picker": UmbfySkBreadcrumbStylePickerElement;
  }
}
