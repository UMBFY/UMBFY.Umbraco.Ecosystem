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
  type LayoutStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { CONTAINER_WIDTHS } from "../shared/tokens.js";

const DEFAULT: LayoutStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

@customElement("umbfy-sk-layout-picker")
export class UmbfySkLayoutPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<LayoutStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): LayoutStyleValue {
    return this._value;
  }

  @state()
  private _value: LayoutStyleValue = { ...DEFAULT };

  #commit(next: LayoutStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #selectWidth(containerWidth: string): void {
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      containerWidth,
      contentAlignment: this._value.contentAlignment,
    });
  }

  override render() {
    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Layout</span>
          <span class="sk-help"
            >Configure container width for this section.</span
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

        <fieldset style="border:0;padding:0;margin:0">
          <legend class="sk-label">Container width</legend>
          <div class="sk-radio-row" role="radiogroup" aria-label="Container width">
            ${CONTAINER_WIDTHS.map(
              (w) => html`
                <label class="sk-radio">
                  <input
                    type="radio"
                    name="sk-container-width"
                    .checked=${this._value.mode === "preset" &&
                    this._value.containerWidth === w.id}
                    @change=${() => this.#selectWidth(w.id)}
                  />
                  ${w.label}
                </label>
              `,
            )}
          </div>
        </fieldset>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">
            ${this._value.mode === "inherit"
              ? "Inheriting container"
              : `Width: ${this._value.containerWidth ?? "—"}`}
          </div>
          <div class="sk-layout-blocks" aria-hidden="true">
            ${CONTAINER_WIDTHS.map(
              (w) => html`
                <div
                  class="sk-layout-block ${this._value.containerWidth === w.id
                    ? "is-active"
                    : ""}"
                  style="width:${w.width * 0.4}%"
                  title=${w.label}
                ></div>
              `,
            )}
          </div>
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkLayoutPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-layout-picker": UmbfySkLayoutPickerElement;
  }
}
