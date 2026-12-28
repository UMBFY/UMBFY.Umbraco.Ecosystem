import { html, css, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";
import {
  dropdownFlexibleValue,
  readConfigItems,
  readDropdownLabel,
} from "../shared/dropdown-flexible.js";

/**
 * Visual checkbox/chip picker for Umbraco DropDown.Flexible (string[] of labels).
 * Used for Button Size / Shape / Icon Position and other single-select dropdowns.
 * Click again to clear (empty → undefined so Umbraco clears the property).
 */
@customElement("umbfy-sk-dropdown-chip-picker")
export class UmbfySkDropdownChipPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = readDropdownLabel(raw);
  }

  public get value(): string[] | undefined {
    return dropdownFlexibleValue(this._selected);
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._items = readConfigItems(config);
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _items: string[] = [];
  @state() private _selected?: string;

  #toggle(label: string): void {
    if (this.readonly) return;
    this._selected = this._selected === label ? undefined : label;
    this.value = dropdownFlexibleValue(this._selected);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #isVerticalAlign(): boolean {
    return this._items.includes("stretch") && this._items.includes("center");
  }

  #title(label: string): string {
    if (this.#isVerticalAlign()) {
      const vertical: Record<string, string> = {
        start: "Top",
        center: "Centre",
        end: "Bottom",
        stretch: "Stretch",
      };
      return vertical[label] ?? label.charAt(0).toUpperCase() + label.slice(1);
    }
    const map: Record<string, string> = {
      sm: "Small",
      md: "Medium",
      lg: "Large",
      small: "Small",
      medium: "Medium",
      large: "Large",
      viewport: "Fit to viewport",
      rounded: "Rounded",
      pill: "Pill",
      square: "Square",
      none: "None",
      start: "Start",
      end: "End",
    };
    return map[label] ?? label.charAt(0).toUpperCase() + label.slice(1);
  }

  #help(label: string): string {
    if (this.#isVerticalAlign()) {
      const vertical: Record<string, string> = {
        start: "Align to the top",
        center: "Centre vertically",
        end: "Align to the bottom",
        stretch: "Stretch to fill the row height",
      };
      return vertical[label] ?? "";
    }
    const map: Record<string, string> = {
      sm: "Compact control",
      md: "Default size",
      lg: "Prominent CTA",
      small: "Compact hero band / floating panel",
      medium: "Default hero height",
      large: "Tall hero (up to ~70vh)",
      viewport: "Fill the browser viewport",
      rounded: "Soft corners",
      pill: "Fully rounded",
      square: "Sharp corners",
      none: "No icon",
      start: "Icon before label",
      end: "Icon after label",
    };
    return map[label] ?? "";
  }

  override render() {
    if (this._items.length === 0) {
      return html`<p class="sk-help">No options are configured.</p>`;
    }
    return html`
      <div class="sk-editor">
        <div class="grid" role="group" aria-label="Options">
          ${this._items.map((label) => {
            const checked = label === this._selected;
            const help = this.#help(label);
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
                  <span class="glyph glyph--${label}" aria-hidden="true"></span>
                  <span class="tick" aria-hidden="true">${checked ? "✓" : nothing}</span>
                </span>
                <strong>${this.#title(label)}</strong>
                ${help ? html`<span class="meta">${help}</span>` : nothing}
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
        grid-template-columns: repeat(auto-fill, minmax(7.5rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 0.3rem;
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
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .card-top {
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
        min-height: 1.6rem;
      }
      .tick {
        color: var(--uui-color-selected);
        font-weight: 700;
        font-size: 0.85rem;
      }
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        line-height: 1.3;
      }
      .glyph {
        display: inline-block;
        width: 2.4rem;
        height: 0.85rem;
        border-radius: 0.35rem;
        background: color-mix(in srgb, var(--uui-color-selected) 35%, var(--uui-color-surface-alt, #e2e8f0));
      }
      .glyph--sm {
        width: 1.5rem;
        height: 0.65rem;
      }
      .glyph--md {
        width: 2.2rem;
        height: 0.85rem;
      }
      .glyph--lg {
        width: 3rem;
        height: 1.05rem;
      }
      .glyph--rounded {
        border-radius: 0.4rem;
      }
      .glyph--pill {
        border-radius: 999px;
        width: 2.6rem;
      }
      .glyph--square {
        border-radius: 2px;
      }
      .glyph--none {
        background: transparent;
        border: 1px dashed var(--uui-color-border);
      }
      .glyph--start,
      .glyph--end {
        position: relative;
        width: 2.8rem;
      }
      .glyph--start::before,
      .glyph--end::after {
        content: "";
        position: absolute;
        top: 50%;
        width: 0.45rem;
        height: 0.45rem;
        border-radius: 50%;
        background: var(--uui-color-selected);
        transform: translateY(-50%);
      }
      .glyph--start::before {
        left: 0.2rem;
      }
      .glyph--end::after {
        right: 0.2rem;
      }
    `,
  ];
}

export default UmbfySkDropdownChipPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-dropdown-chip-picker": UmbfySkDropdownChipPickerElement;
  }
}
