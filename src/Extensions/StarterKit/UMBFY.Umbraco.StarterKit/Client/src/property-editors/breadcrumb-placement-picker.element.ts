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

const DEFAULT_PLACEMENT = "After header";

type PlacementKind = "after-header" | "in-banner" | "after-banner" | "before-footer" | "other";

/**
 * Toggleable Breadcrumb Placement cards. Click again to clear; empty falls back to After header.
 */
@customElement("umbfy-sk-breadcrumb-placement-picker")
export class UmbfySkBreadcrumbPlacementPickerElement extends UmbLitElement {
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
    return (
      this._items.find((i) => placementKind(i) === "after-header") ??
      this._items[0] ??
      DEFAULT_PLACEMENT
    );
  }

  #effective(): string | undefined {
    if (this._items.length === 0) return this._selected;
    if (this._selected && this._items.includes(this._selected)) return this._selected;
    return this.#defaultLabel();
  }

  #toggle(label: string): void {
    if (this.readonly) return;
    const current = this.#effective();
    this._selected = current === label ? this.#defaultLabel() : label;
    this.value = dropdownFlexibleValue(this._selected);
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._items.length === 0) {
      return html`<p class="sk-help">No breadcrumb placements are configured.</p>`;
    }
    const active = this.#effective();
    return html`
      <div class="sk-editor">
        <p class="sk-help">
          Where the trail appears on the page. Click again to reset to After header.
        </p>
        <div class="grid" role="group" aria-label="Breadcrumb placement">
          ${this._items.map((label) => {
            const kind = placementKind(label);
            const meta = describePlacement(kind, label);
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
                    <div class="chrome"></div>
                    <div class="hero"></div>
                    <div class="crumbs"></div>
                    <div class="body"></div>
                    <div class="foot"></div>
                  </div>
                  <span class="tick" aria-hidden="true">${checked ? checkSvg() : nothing}</span>
                </span>
                <strong>${meta.title}</strong>
                <span class="meta">${meta.help}</span>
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
        grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr));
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
        display: grid;
        grid-template-rows: 0.35rem 1.1rem auto 1fr 0.35rem;
        gap: 0.2rem;
        flex: 1;
        min-height: 4.25rem;
        padding: 0.35rem;
        border-radius: 6px;
        background: var(--uui-color-surface-alt);
      }
      .chrome,
      .hero,
      .crumbs,
      .body,
      .foot {
        border-radius: 2px;
      }
      .chrome {
        background: var(--uui-color-border);
      }
      .hero {
        background: color-mix(in srgb, var(--uui-color-selected) 35%, var(--uui-color-surface));
      }
      .crumbs {
        height: 0.28rem;
        width: 55%;
        background: var(--uui-color-selected);
        opacity: 0.85;
        justify-self: start;
      }
      .body {
        background: var(--uui-color-border);
        opacity: 0.45;
        min-height: 0.7rem;
      }
      .foot {
        background: var(--uui-color-border);
        opacity: 0.7;
      }
      /* Default: crumbs between header and hero (After header). */
      .sketch--after-header {
        grid-template-rows: 0.35rem auto 1.1rem 1fr 0.35rem;
      }
      .sketch--after-header .chrome {
        grid-row: 1;
      }
      .sketch--after-header .crumbs {
        grid-row: 2;
      }
      .sketch--after-header .hero {
        grid-row: 3;
      }
      .sketch--after-header .body {
        grid-row: 4;
      }
      .sketch--after-header .foot {
        grid-row: 5;
      }
      /* Over the hero. */
      .sketch--in-banner {
        grid-template-rows: 0.35rem 1.4rem 1fr 0.35rem;
      }
      .sketch--in-banner .chrome {
        grid-row: 1;
      }
      .sketch--in-banner .hero {
        grid-row: 2;
        position: relative;
      }
      .sketch--in-banner .crumbs {
        grid-row: 2;
        align-self: start;
        margin: 0.2rem 0 0 0.15rem;
        z-index: 1;
        box-shadow: 0 0 0 2px color-mix(in srgb, var(--uui-color-surface) 70%, transparent);
      }
      .sketch--in-banner .body {
        grid-row: 3;
      }
      .sketch--in-banner .foot {
        grid-row: 4;
      }
      /* After the hero. */
      .sketch--after-banner {
        grid-template-rows: 0.35rem 1.1rem auto 1fr 0.35rem;
      }
      .sketch--after-banner .chrome {
        grid-row: 1;
      }
      .sketch--after-banner .hero {
        grid-row: 2;
      }
      .sketch--after-banner .crumbs {
        grid-row: 3;
      }
      .sketch--after-banner .body {
        grid-row: 4;
      }
      .sketch--after-banner .foot {
        grid-row: 5;
      }
      /* Before the footer. */
      .sketch--before-footer {
        grid-template-rows: 0.35rem 1.1rem 1fr auto 0.35rem;
      }
      .sketch--before-footer .chrome {
        grid-row: 1;
      }
      .sketch--before-footer .hero {
        grid-row: 2;
      }
      .sketch--before-footer .body {
        grid-row: 3;
      }
      .sketch--before-footer .crumbs {
        grid-row: 4;
      }
      .sketch--before-footer .foot {
        grid-row: 5;
      }
      .sketch--other .crumbs {
        opacity: 0.5;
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
        line-height: 1.35;
      }
    `,
  ];
}

function placementKind(label: string): PlacementKind {
  const lower = label.toLowerCase();
  if (lower.includes("in banner") || lower.includes("over hero") || lower.includes("in-banner")) {
    return "in-banner";
  }
  if (lower.includes("after banner") || lower.includes("after-banner")) return "after-banner";
  if (lower.includes("before footer") || lower.includes("before-footer")) return "before-footer";
  if (lower.includes("after header") || lower.includes("after-header")) return "after-header";
  return "other";
}

function describePlacement(kind: PlacementKind, label: string): { title: string; help: string } {
  switch (kind) {
    case "after-header":
      return { title: "After header", help: "Below the site header" };
    case "in-banner":
      return { title: "In banner", help: "Over the hero" };
    case "after-banner":
      return { title: "After banner", help: "Under the hero" };
    case "before-footer":
      return { title: "Before footer", help: "Above the footer" };
    default:
      return { title: label, help: "Custom placement" };
  }
}

function checkSvg() {
  return svg`<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M6.2 11.4 2.8 8l1.1-1.1 2.3 2.3 5-5L12.3 5.3 6.2 11.4Z"/></svg>`;
}

export default UmbfySkBreadcrumbPlacementPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-breadcrumb-placement-picker": UmbfySkBreadcrumbPlacementPickerElement;
  }
}
