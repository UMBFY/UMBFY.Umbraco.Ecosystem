import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";

/**
 * Visual Page Layout picker (SK-08.14). Same storage as DropDown.Flexible (string array of labels),
 * so switching back to the standard dropdown never loses data.
 */
@customElement("umbfy-sk-page-layout-picker")
export class UmbfySkPageLayoutPickerElement extends UmbLitElement {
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
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _items: string[] = [];
  @state() private _selected?: string;

  #select(label: string): void {
    if (this.readonly) return;
    this._selected = label;
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._items.length === 0) {
      return html`<p class="sk-help">No page layouts are configured.</p>`;
    }

    const active = this._selected && this._items.includes(this._selected) ? this._selected : this._items[0];
    return html`
      <div class="sk-editor">
        <p class="sk-help">How wide this page's sections run. Landing page is full width and hides breadcrumbs.</p>
        <div class="grid" role="radiogroup" aria-label="Page layout">
          ${this._items.map((label) => {
            const meta = describe(label);
            const checked = label === active;
            return html`
              <button
                type="button"
                role="radio"
                aria-checked=${checked ? "true" : "false"}
                class="card ${checked ? "is-selected" : ""}"
                ?disabled=${this.readonly}
                @click=${() => this.#select(label)}
              >
                <div class="sketch" aria-hidden="true">
                  <div class="sketch-chrome"></div>
                  <div class="sketch-body">
                    <div class="sketch-band" style="width:${meta.width}%"></div>
                    ${meta.crumbs
                      ? html`<div class="sketch-crumbs"></div>`
                      : html`<div class="sketch-crumbs sketch-crumbs--off"></div>`}
                  </div>
                </div>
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
        align-items: stretch;
        text-align: left;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        padding: var(--uui-size-space-3);
        cursor: pointer;
        font: inherit;
        color: inherit;
      }
      .card:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .sketch {
        border: 1px solid var(--uui-color-border);
        border-radius: 4px;
        background: var(--uui-color-background, #f4f4f5);
        padding: 0.35rem;
        min-height: 4.5rem;
      }
      .sketch-chrome {
        height: 0.35rem;
        border-radius: 2px;
        background: var(--uui-color-border);
        margin-bottom: 0.35rem;
      }
      .sketch-body {
        display: flex;
        flex-direction: column;
        align-items: center;
        gap: 0.3rem;
        min-height: 2.75rem;
        justify-content: center;
      }
      .sketch-band {
        height: 1.75rem;
        border-radius: 2px;
        background: var(--uui-color-selected);
        opacity: 0.75;
      }
      .sketch-crumbs {
        width: 40%;
        height: 0.25rem;
        border-radius: 1px;
        background: var(--uui-color-text-alt, #64748b);
        opacity: 0.55;
      }
      .sketch-crumbs--off {
        opacity: 0.15;
        background: repeating-linear-gradient(
          90deg,
          var(--uui-color-border) 0 3px,
          transparent 3px 6px
        );
      }
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

function describe(label: string): { title: string; help: string; width: number; crumbs: boolean } {
  const lower = label.toLowerCase();
  if (lower.includes("narrow")) return { title: "Narrow", help: "Reading width", width: 55, crumbs: true };
  if (lower.includes("wide") && !lower.includes("full")) return { title: "Wide", help: "Broader sections", width: 85, crumbs: true };
  if (lower.includes("landing")) return { title: "Landing", help: "Full width, no crumbs", width: 100, crumbs: false };
  if (lower.includes("full")) return { title: "Full width", help: "Edge to edge", width: 100, crumbs: true };
  return { title: "Default", help: "Theme section width", width: 72, crumbs: true };
}

function safeFirst(json: string): string | undefined {
  try {
    const parsed = JSON.parse(json) as unknown;
    return Array.isArray(parsed) && typeof parsed[0] === "string" ? parsed[0] : undefined;
  } catch {
    return undefined;
  }
}

export default UmbfySkPageLayoutPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-page-layout-picker": UmbfySkPageLayoutPickerElement;
  }
}
