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
  type ButtonStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { BUTTON_SIZES, BUTTON_VARIANTS } from "../shared/tokens.js";

const DEFAULT: ButtonStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

@customElement("umbfy-sk-button-style-picker")
export class UmbfySkButtonStylePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<ButtonStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): ButtonStyleValue {
    return this._value;
  }

  @state()
  private _value: ButtonStyleValue = { ...DEFAULT };

  #commit(next: ButtonStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #selectVariant(variant: string): void {
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      variant,
      size: this._value.size ?? "medium",
    });
  }

  #selectSize(size: string): void {
    this.#commit({
      ...this._value,
      schemaVersion: SCHEMA_VERSION,
      mode: this._value.mode === "inherit" ? "preset" : this._value.mode,
      size,
      variant: this._value.variant ?? "primary",
    });
  }

  override render() {
    const variant = this._value.variant ?? "primary";
    const size = this._value.size ?? "medium";

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Button style</span>
          <span class="sk-help"
            >Choose a button variant and size with a live preview.</span
          >
        </div>

        <div class="sk-toolbar">
          <button
            type="button"
            class="sk-btn"
            aria-pressed=${this._value.mode === "inherit" ? "true" : "false"}
            @click=${() => this.#inherit()}
          >
            Inherit
          </button>
        </div>

        <div class="sk-field">
          <span class="sk-label" id="sk-btn-variant">Variant</span>
          <div class="sk-chips" role="group" aria-labelledby="sk-btn-variant">
            ${BUTTON_VARIANTS.map(
              (v) => html`
                <button
                  type="button"
                  class="sk-btn ${this._value.mode === "preset" &&
                  this._value.variant === v
                    ? "is-active"
                    : ""}"
                  aria-pressed=${this._value.mode === "preset" &&
                  this._value.variant === v
                    ? "true"
                    : "false"}
                  @click=${() => this.#selectVariant(v)}
                >
                  ${v}
                </button>
              `,
            )}
          </div>
        </div>

        <div class="sk-field">
          <span class="sk-label" id="sk-btn-size">Size</span>
          <div class="sk-chips" role="group" aria-labelledby="sk-btn-size">
            ${BUTTON_SIZES.map(
              (s) => html`
                <button
                  type="button"
                  class="sk-btn ${this._value.size === s ? "is-active" : ""}"
                  aria-pressed=${this._value.size === s ? "true" : "false"}
                  @click=${() => this.#selectSize(s)}
                >
                  ${s}
                </button>
              `,
            )}
          </div>
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">
            ${this._value.mode === "inherit"
              ? "Inheriting button style"
              : `${variant} · ${size}`}
          </div>
          <button
            type="button"
            class="sk-button-preview ${variant} ${size}"
            tabindex="-1"
            aria-hidden="true"
          >
            Button
          </button>
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkButtonStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-button-style-picker": UmbfySkButtonStylePickerElement;
  }
}
