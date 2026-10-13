import { html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type ButtonStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { BUTTON_SIZES } from "../shared/tokens.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignButtonStyle, DesignPalette } from "../api/design.api.js";
import { BUILT_IN_BUTTON_STYLES, buttonPreviewStyle } from "../shared/buttons.js";

const DEFAULT: ButtonStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
const SIZE_LABELS: Record<string, string> = { small: "Small", medium: "Medium", large: "Large" };

/**
 * UMBFY Button Style Picker (SK-08.12): the theme's button styles (built-in and the theme's own), a size and
 * "full width on phones". Colours, corners and states come from the theme, so a theme change restyles every button.
 */
@customElement("umbfy-sk-button-style-picker")
export class UmbfySkButtonStylePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<ButtonStyleValue>(raw, DEFAULT));
  }

  public get value(): ButtonStyleValue {
    return this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: ButtonStyleValue = { ...DEFAULT };
  @state() private _palette?: DesignPalette;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  #commit(patch: Partial<ButtonStyleValue>): void {
    if (this.readonly) return;
    const next: ButtonStyleValue = { ...this._value, ...patch, schemaVersion: SCHEMA_VERSION, mode: "preset" };
    next.variant ??= "primary";
    if (!next.fullWidthMobile) delete next.fullWidthMobile;
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #reset(): void {
    if (this.readonly) return;
    this._value = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #styles(): DesignButtonStyle[] {
    return this._palette?.buttonStyles?.length ? this._palette.buttonStyles : BUILT_IN_BUTTON_STYLES;
  }

  override render() {
    const v = this._value;
    const styles = this.#styles();
    const current = v.mode === "inherit" ? undefined : v.variant ?? "primary";
    const unknown = current && !styles.some((s) => s.id === current);
    const schemes = this._palette?.schemes ?? [];

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${current ? `${styles.find((s) => s.id === current)?.name ?? current} · ${SIZE_LABELS[v.size ?? "medium"] ?? v.size}` : "Primary (theme default)"}</span>
          ${current ? html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#reset()}>Reset to theme</button>` : nothing}
        </div>

        <div class="sk-field">
          <span class="sk-label" id="sk-btn-style">Style</span>
          <div class="sk-chips" role="group" aria-labelledby="sk-btn-style">
            ${styles.map(
              (s) => html`<button type="button" class="sk-btn" ?disabled=${this.readonly} aria-pressed=${current === s.id ? "true" : "false"}
                  title=${s.builtIn ? "Built-in style" : "Defined in this theme"} @click=${() => this.#commit({ variant: s.id })}>
                  <span style=${buttonPreviewStyle(s, schemes, "small")}>${s.name}</span>
                </button>`,
            )}
          </div>
          ${unknown
            ? html`<p class="sk-warning" role="status">"${current}" is not a style of this page's theme, so it shows as Primary. Pick one of the styles above.</p>`
            : nothing}
        </div>

        <div class="sk-row">
          <div class="sk-field">
            <span class="sk-label" id="sk-btn-size">Size</span>
            <div class="sk-chips" role="group" aria-labelledby="sk-btn-size">
              ${BUTTON_SIZES.map(
                (size) => html`<button type="button" class="sk-btn" ?disabled=${this.readonly}
                    aria-pressed=${(v.size ?? "medium") === size && current ? "true" : "false"} @click=${() => this.#commit({ size })}>
                    ${SIZE_LABELS[size] ?? size}
                  </button>`,
              )}
            </div>
          </div>
          <label class="sk-field">
            <span class="sk-label">On phones</span>
            <span><input type="checkbox" ?disabled=${this.readonly} .checked=${v.fullWidthMobile === true}
              @change=${(e: Event) => this.#commit({ fullWidthMobile: (e.target as HTMLInputElement).checked })} /> Full width</span>
          </label>
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview${this._palette ? ` · ${this._palette.themeName}` : ""} (hover, focus and disabled states come from the theme)</div>
          <span style=${buttonPreviewStyle(styles.find((s) => s.id === (current ?? "primary")) ?? styles[0], schemes, v.size ?? "medium")}>Get started</span>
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
