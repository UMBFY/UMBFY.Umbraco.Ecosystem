import {
  html,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import {
  SCHEMA_VERSION,
  type TokenStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import {
  COLOR_TOKEN_CATALOG,
  COLOR_TOKEN_CATEGORIES,
  findColorToken,
  type ColorTokenCategory,
} from "../shared/tokens.js";

const DEFAULT: TokenStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

@customElement("umbfy-sk-color-token-picker")
export class UmbfySkColorTokenPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<TokenStyleValue>(raw, DEFAULT));
  }

  public get value(): TokenStyleValue {
    return this._value;
  }

  @state()
  private _value: TokenStyleValue = { ...DEFAULT };

  @state()
  private _search = "";

  #commit(next: TokenStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #selectToken(tokenId: string): void {
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      tokenId,
    });
  }

  #filtered(category: ColorTokenCategory) {
    const q = this._search.trim().toLowerCase();
    return COLOR_TOKEN_CATALOG.filter(
      (t) =>
        t.category === category &&
        (!q || t.id.toLowerCase().includes(q) || t.label.toLowerCase().includes(q)),
    );
  }

  override render() {
    const selected = this._value.tokenId
      ? findColorToken(this._value.tokenId)
      : undefined;

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label" id="sk-color-label">Color token</span>
          <span class="sk-help"
            >Choose a semantic color token, or inherit from the parent theme.</span
          >
        </div>

        <div class="sk-toolbar" role="group" aria-labelledby="sk-color-label">
          <button
            type="button"
            class="sk-btn"
            aria-pressed=${this._value.mode === "inherit" ? "true" : "false"}
            @click=${() => this.#inherit()}
          >
            Inherit
          </button>
          <label class="sk-field" style="flex:1;min-width:10rem">
            <span class="uui-sr-only">Search tokens</span>
            <input
              class="sk-input"
              type="search"
              placeholder="Search tokens…"
              .value=${this._search}
              aria-label="Search color tokens"
              @input=${(e: Event) => {
                this._search = (e.target as HTMLInputElement).value;
              }}
            />
          </label>
        </div>

        ${COLOR_TOKEN_CATEGORIES.map((category) => {
          const tokens = this.#filtered(category);
          if (tokens.length === 0) return null;
          return html`
            <div>
              <div class="sk-group-title">${category}</div>
              <div class="sk-swatch-grid" role="listbox" aria-label="${category} tokens">
                ${tokens.map(
                  (token) => html`
                    <button
                      type="button"
                      class="sk-swatch"
                      role="option"
                      aria-pressed=${this._value.tokenId === token.id &&
                      this._value.mode === "preset"
                        ? "true"
                        : "false"}
                      aria-label=${`${token.label} (${token.id})`}
                      @click=${() => this.#selectToken(token.id)}
                    >
                      <span
                        class="sk-swatch-color"
                        style="background:${token.preview}"
                      ></span>
                      <span class="sk-swatch-id">${token.label}</span>
                    </button>
                  `,
                )}
              </div>
            </div>
          `;
        })}

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview</div>
          ${this._value.mode === "inherit"
            ? html`<span>Inheriting parent color</span>`
            : selected
              ? html`
                  <div
                    style="display:flex;align-items:center;gap:0.75rem"
                  >
                    <span
                      class="sk-swatch-color"
                      style="width:2.5rem;background:${selected.preview}"
                    ></span>
                    <span>${selected.label} · ${selected.id}</span>
                  </div>
                `
              : html`<span>No token selected</span>`}
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkColorTokenPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-color-token-picker": UmbfySkColorTokenPickerElement;
  }
}
