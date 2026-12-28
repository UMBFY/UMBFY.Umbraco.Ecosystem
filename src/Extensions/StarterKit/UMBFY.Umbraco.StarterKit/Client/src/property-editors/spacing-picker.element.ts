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
  type SpacingStyleValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { SPACING_PRESETS } from "../shared/tokens.js";

const DEFAULT: SpacingStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

@customElement("umbfy-sk-spacing-picker")
export class UmbfySkSpacingPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<SpacingStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): SpacingStyleValue {
    return this._value;
  }

  @state()
  private _value: SpacingStyleValue = { ...DEFAULT };

  #commit(next: SpacingStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #selectPreset(preset: string): void {
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      preset,
    });
  }

  override render() {
    const active =
      SPACING_PRESETS.find((p) => p.id === this._value.preset) ??
      (this._value.mode === "inherit" ? undefined : SPACING_PRESETS[2]);

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Spacing</span>
          <span class="sk-help"
            >Choose a spacing preset for padding and gaps.</span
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

        <div
          class="sk-chips"
          role="group"
          aria-label="Spacing presets"
        >
          ${SPACING_PRESETS.map(
            (preset) => html`
              <button
                type="button"
                class="sk-btn ${this._value.mode === "preset" &&
                this._value.preset === preset.id
                  ? "is-active"
                  : ""}"
                aria-pressed=${this._value.mode === "preset" &&
                this._value.preset === preset.id
                  ? "true"
                  : "false"}
                @click=${() => this.#selectPreset(preset.id)}
              >
                ${preset.label}
              </button>
            `,
          )}
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">
            ${this._value.mode === "inherit"
              ? "Inheriting spacing"
              : `Preset: ${active?.label ?? this._value.preset}`}
          </div>
          <div class="sk-spacing-bar" aria-hidden="true">
            <span style="width:${active?.bar ?? 0}%"></span>
          </div>
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkSpacingPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-spacing-picker": UmbfySkSpacingPickerElement;
  }
}
