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
  type ResponsiveStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { RESPONSIVE_BREAKPOINTS } from "../shared/tokens.js";

const DEFAULT: ResponsiveStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  base: {},
  responsive: {},
};

const KEYS = ["padding", "columns", "visibility"] as const;

@customElement("umbfy-sk-responsive-editor")
export class UmbfySkResponsiveEditorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<ResponsiveStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): ResponsiveStyleValue {
    return this._value;
  }

  @state()
  private _value: ResponsiveStyleValue = {
    schemaVersion: SCHEMA_VERSION,
    base: {},
    responsive: {},
  };

  @state()
  private _tab: (typeof RESPONSIVE_BREAKPOINTS)[number] = "mobile";

  #commit(next: ResponsiveStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #resetBreakpoint(): void {
    const responsive = { ...(this._value.responsive ?? {}) };
    delete responsive[this._tab];
    this.#commit({
      ...this._value,
      schemaVersion: SCHEMA_VERSION,
      responsive,
    });
  }

  #setField(key: string, value: string): void {
    const bag = {
      ...(this._value.responsive?.[this._tab] ?? {}),
    };
    if (value) {
      bag[key] = value;
    } else {
      delete bag[key];
    }
    const responsive = {
      ...(this._value.responsive ?? {}),
      [this._tab]: bag,
    };
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      base: this._value.base ?? {},
      responsive,
    });
  }

  #current(key: string): string {
    return this._value.responsive?.[this._tab]?.[key] ?? "";
  }

  override render() {
    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Responsive</span>
          <span class="sk-help"
            >Override values per breakpoint. Use Inherit reset to clear the
            active breakpoint.</span
          >
        </div>

        <div class="sk-tabs" role="tablist" aria-label="Breakpoints">
          ${RESPONSIVE_BREAKPOINTS.map(
            (bp) => html`
              <button
                type="button"
                class="sk-btn ${this._tab === bp ? "is-active" : ""}"
                role="tab"
                aria-selected=${this._tab === bp ? "true" : "false"}
                @click=${() => {
                  this._tab = bp;
                }}
              >
                ${bp}
              </button>
            `,
          )}
          <button type="button" class="sk-btn" @click=${() => this.#resetBreakpoint()}>
            Inherit reset
          </button>
        </div>

        <div role="tabpanel" aria-label=${`${this._tab} overrides`}>
          ${KEYS.map(
            (key) => html`
              <div class="sk-field">
                <label for="sk-resp-${key}">${key}</label>
                <input
                  id="sk-resp-${key}"
                  class="sk-input"
                  type="text"
                  .value=${this.#current(key)}
                  placeholder="inherit"
                  @change=${(e: Event) =>
                    this.#setField(key, (e.target as HTMLInputElement).value)}
                />
              </div>
            `,
          )}
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Active · ${this._tab}</div>
          <pre style="margin:0;font-size:0.8rem;white-space:pre-wrap">
${JSON.stringify(this._value.responsive?.[this._tab] ?? {}, null, 2)}</pre
          >
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkResponsiveEditorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-responsive-editor": UmbfySkResponsiveEditorElement;
  }
}
