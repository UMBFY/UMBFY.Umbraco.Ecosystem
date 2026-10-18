import {
  html,
  css,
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

const TEXT_ALIGN = [
  { value: "start", label: "Left", icon: "start" },
  { value: "center", label: "Centre", icon: "center" },
  { value: "end", label: "Right", icon: "end" },
] as const;

const VERTICAL_ALIGN = [
  { value: "start", label: "Top", icon: "start" },
  { value: "center", label: "Centre", icon: "center" },
  { value: "end", label: "Bottom", icon: "end" },
  { value: "stretch", label: "Stretch", icon: "stretch" },
] as const;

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

  #ensurePreset(partial: Partial<LayoutStyleValue>): LayoutStyleValue {
    return {
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      containerWidth: this._value.containerWidth ?? "standard",
      textAlignment: this._value.textAlignment,
      contentAlignment: this._value.contentAlignment,
      ...partial,
    };
  }

  #selectWidth(containerWidth: string): void {
    this.#commit(this.#ensurePreset({ containerWidth }));
  }

  #selectTextAlign(textAlignment: string): void {
    const next = textAlignment === (this._value.textAlignment ?? "") ? undefined : textAlignment;
    this.#commit(this.#ensurePreset({ textAlignment: next }));
  }

  #selectVertical(contentAlignment: string): void {
    const next = contentAlignment === (this._value.contentAlignment ?? "") ? undefined : contentAlignment;
    this.#commit(this.#ensurePreset({ contentAlignment: next }));
  }

  override render() {
    const textAlign = this._value.textAlignment ?? "";
    const vertical = this._value.contentAlignment ?? "";
    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Width &amp; alignment</span>
          <span class="sk-help"
            >How wide this section is, and how its content lines up.</span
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

        <div class="sk-field">
          <span class="sk-label" id="sk-layout-text-align">Text alignment</span>
          <div class="sk-align" role="radiogroup" aria-labelledby="sk-layout-text-align">
            ${TEXT_ALIGN.map(
              (chip) => html`<button
                type="button"
                class="sk-align-btn"
                role="radio"
                aria-checked=${textAlign === chip.value ? "true" : "false"}
                title=${chip.label}
                @click=${() => this.#selectTextAlign(chip.value)}
              >
                <span class="sk-align-icon sk-align-icon--${chip.icon}" aria-hidden="true"></span>
                <span>${chip.label}</span>
              </button>`,
            )}
          </div>
          <span class="sk-help">Left, centre or right for headings and body text in this section.</span>
        </div>

        <div class="sk-field">
          <span class="sk-label" id="sk-layout-valign">Vertical alignment</span>
          <div class="sk-align" role="radiogroup" aria-labelledby="sk-layout-valign">
            ${VERTICAL_ALIGN.map(
              (chip) => html`<button
                type="button"
                class="sk-align-btn"
                role="radio"
                aria-checked=${vertical === chip.value ? "true" : "false"}
                title=${chip.label}
                @click=${() => this.#selectVertical(chip.value)}
              >
                <span class="sk-valign-icon sk-valign-icon--${chip.icon}" aria-hidden="true"></span>
                <span>${chip.label}</span>
              </button>`,
            )}
          </div>
          <span class="sk-help"
            >Top, centre or bottom inside the section (useful with a tall section or columns of different heights).</span
          >
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">
            ${this._value.mode === "inherit"
              ? "Inheriting width & alignment"
              : [
                  `Width: ${this._value.containerWidth ?? "—"}`,
                  textAlign ? `Text: ${textAlign}` : null,
                  vertical ? `Vertical: ${vertical}` : null,
                ]
                  .filter(Boolean)
                  .join(" · ")}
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

  static override styles = [
    editorStyles,
    css`
      .sk-valign-icon {
        display: block;
        width: 1.25rem;
        height: 1.35rem;
        border: 1.5px solid currentColor;
        border-radius: 2px;
        opacity: 0.85;
        box-sizing: border-box;
        position: relative;
      }
      .sk-valign-icon::after {
        content: "";
        position: absolute;
        left: 2px;
        right: 2px;
        height: 3px;
        background: currentColor;
        border-radius: 1px;
      }
      .sk-valign-icon--start::after { top: 2px; }
      .sk-valign-icon--center::after { top: 50%; transform: translateY(-50%); }
      .sk-valign-icon--end::after { bottom: 2px; }
      .sk-valign-icon--stretch::after {
        top: 2px;
        bottom: 2px;
        height: auto;
        opacity: 0.35;
      }
    `,
  ];
}

export default UmbfySkLayoutPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-layout-picker": UmbfySkLayoutPickerElement;
  }
}
