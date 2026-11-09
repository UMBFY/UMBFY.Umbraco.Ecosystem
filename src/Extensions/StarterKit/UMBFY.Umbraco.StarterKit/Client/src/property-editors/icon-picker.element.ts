import {
  html,
  css,
  customElement,
  property,
  state,
  unsafeSVG,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { editorStyles } from "../shared/styles.js";
import { UMBFY_ICONS, type UmbfyIconDefinition } from "../shared/icons.generated.js";

/**
 * Searchable icon picker for the UMBFY icon set (the same icons the website renders).
 * Runs on the "Umbraco.Plain.String" schema and stores the icon id, e.g. "check".
 */
@customElement("umbfy-sk-icon-picker")
export class UmbfySkIconPickerElement extends UmbLitElement {
  @property()
  public value?: string;

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state()
  private _query = "";

  @state()
  private _open = false;

  #select(id: string | undefined): void {
    if (this.readonly) return;
    this.value = id;
    this._open = false;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #filtered(): readonly UmbfyIconDefinition[] {
    const q = this._query.trim().toLowerCase();
    if (!q) return UMBFY_ICONS;
    return UMBFY_ICONS.filter(
      (i) => i.id.includes(q) || i.label.toLowerCase().includes(q) || i.tags.includes(q),
    );
  }

  override render() {
    const current = UMBFY_ICONS.find((i) => i.id === this.value);
    return html`
      <div class="sk-editor">
        <div class="current">
          <span class="preview" aria-hidden="true">${current ? unsafeSVG(current.svg) : null}</span>
          <span class="current__label">
            ${current ? current.label : this.value ? `Unknown icon “${this.value}”` : "No icon"}
          </span>
          ${this.readonly
            ? null
            : html`
                <uui-button look="secondary" compact @click=${() => (this._open = !this._open)}>
                  ${this._open ? "Close" : current ? "Change" : "Choose icon"}
                </uui-button>
                ${this.value
                  ? html`<uui-button look="outline" compact @click=${() => this.#select(undefined)}>Remove</uui-button>`
                  : null}
              `}
        </div>

        ${this._open
          ? html`
              <uui-input
                label="Search icons"
                placeholder="Search, e.g. phone, fast, secure…"
                .value=${this._query}
                @input=${(e: Event) => (this._query = (e.target as HTMLInputElement).value)}
              ></uui-input>
              <div class="grid" role="listbox" aria-label="Icons">
                ${this.#filtered().map(
                  (icon) => html`
                    <button
                      type="button"
                      role="option"
                      aria-selected=${icon.id === this.value ? "true" : "false"}
                      class="icon ${icon.id === this.value ? "is-selected" : ""}"
                      title=${icon.label}
                      @click=${() => this.#select(icon.id)}
                    >
                      <span aria-hidden="true">${unsafeSVG(icon.svg)}</span>
                      <span class="icon__label">${icon.label}</span>
                    </button>
                  `,
                )}
              </div>
              ${this.#filtered().length === 0 ? html`<p class="sk-help">No icons match “${this._query}”.</p>` : null}
            `
          : null}
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .current {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
      }
      .preview {
        display: inline-grid;
        place-items: center;
        width: 2.5rem;
        height: 2.5rem;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        color: var(--uui-color-interactive);
      }
      .preview svg,
      .icon svg {
        width: 1.5rem;
        height: 1.5rem;
      }
      .current__label {
        font-weight: 600;
      }
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(5.5rem, 1fr));
        gap: var(--uui-size-space-2);
        max-height: 20rem;
        overflow-y: auto;
        padding: 2px;
      }
      .icon {
        appearance: none;
        display: grid;
        justify-items: center;
        gap: var(--uui-size-space-1);
        padding: var(--uui-size-space-3) var(--uui-size-space-1);
        font: inherit;
        color: var(--uui-color-text);
        background: var(--uui-color-surface);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        cursor: pointer;
      }
      .icon:hover {
        border-color: var(--uui-color-border-emphasis);
      }
      .icon.is-selected {
        border: 2px solid var(--uui-color-selected);
      }
      .icon:focus-visible {
        outline: 2px solid var(--uui-color-focus);
      }
      .icon__label {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        text-align: center;
      }
    `,
  ];
}

export default UmbfySkIconPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-icon-picker": UmbfySkIconPickerElement;
  }
}
