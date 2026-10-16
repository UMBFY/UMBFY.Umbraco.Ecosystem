import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { editorStyles } from "../shared/styles.js";

/**
 * Visual Breadcrumb Style picker (simple / pills / underline). Same DropDown.Flexible storage as the
 * previous dropdown, so values stay compatible.
 */
@customElement("umbfy-sk-breadcrumb-style-picker")
export class UmbfySkBreadcrumbStylePickerElement extends UmbLitElement {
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
      return html`<p class="sk-help">No breadcrumb styles are configured.</p>`;
    }
    const active = this._selected && this._items.includes(this._selected) ? this._selected : this._items[0];
    return html`
      <div class="grid" role="radiogroup" aria-label="Breadcrumb style">
        ${this._items.map((label) => {
          const kind = styleKind(label);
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
              <div class="sketch sketch--${kind}" aria-hidden="true">
                <span></span><span></span><span></span>
              </div>
              <strong>${titleFor(label)}</strong>
              <span class="meta">${helpFor(kind)}</span>
            </button>
          `;
        })}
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
      .card:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .sketch {
        display: flex;
        align-items: center;
        gap: 0.35rem;
        min-height: 2.25rem;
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
      .sketch--simple span + span::before {
        content: "";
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
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

function styleKind(label: string): "simple" | "pills" | "underline" {
  const lower = label.toLowerCase();
  if (lower.includes("pill")) return "pills";
  if (lower.includes("underline")) return "underline";
  return "simple";
}

function titleFor(label: string): string {
  const kind = styleKind(label);
  return kind === "pills" ? "Pills" : kind === "underline" ? "Underline" : "Simple";
}

function helpFor(kind: "simple" | "pills" | "underline"): string {
  return kind === "pills" ? "Rounded crumbs" : kind === "underline" ? "Active link underlined" : "Text with separators";
}

function safeFirst(json: string): string | undefined {
  try {
    const parsed = JSON.parse(json) as unknown;
    return Array.isArray(parsed) && typeof parsed[0] === "string" ? parsed[0] : undefined;
  } catch {
    return undefined;
  }
}

export default UmbfySkBreadcrumbStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-breadcrumb-style-picker": UmbfySkBreadcrumbStylePickerElement;
  }
}
