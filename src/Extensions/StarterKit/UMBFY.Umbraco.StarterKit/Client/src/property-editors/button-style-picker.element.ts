import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type ButtonStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignButtonStyle, DesignPalette } from "../api/design.api.js";
import {
  BUILT_IN_BUTTON_STYLES,
  buttonHoverPreviewStyle,
  buttonPreviewStyle,
} from "../shared/buttons.js";
import { BUTTON_DEFAULT_ID } from "../shared/theme-designer.js";

const DEFAULT: ButtonStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

/**
 * The look a stored value picks, or undefined for "Theme default" (the theme's Base Button). Starter sites and
 * older content saved `{"variant":"primary"}` with no mode, which has always shown as Theme default; any other
 * look is the editor's own, with or without a mode. ButtonGroupResolver.IsThemeDefault reads it the same way, so
 * the card selected here is the button the page draws.
 */
export function currentLook(v: ButtonStyleValue): string | undefined {
  if (!v.variant) return undefined;
  return v.mode === "inherit" && v.variant === "primary" ? undefined : v.variant;
}

/**
 * UMBFY Button Style Picker (SK-08.12 / Phase B): Theme Default + named looks with Normal/Hover twins.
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
    // Picking a look makes it a preset. Anything else (On phones) keeps the button on its current look, so a
    // "Theme default" button stays on the theme's Base Button instead of turning into Primary.
    const variant = patch.variant ?? currentLook(this._value);
    const next: ButtonStyleValue = { ...this._value, ...patch, schemaVersion: SCHEMA_VERSION, mode: variant ? "preset" : "inherit" };
    if (variant) next.variant = variant;
    else delete next.variant;
    if (!next.fullWidthMobile) delete next.fullWidthMobile;
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #reset(): void {
    if (this.readonly) return;
    this._value = {
      schemaVersion: SCHEMA_VERSION,
      mode: "inherit",
      ...(this._value.fullWidthMobile ? { fullWidthMobile: true } : {}),
    };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #styles(): DesignButtonStyle[] {
    return this._palette?.buttonStyles?.length ? this._palette.buttonStyles : BUILT_IN_BUTTON_STYLES;
  }

  #card(s: DesignButtonStyle, current: string | undefined, schemes: DesignPalette["schemes"]) {
    const selected = current === s.id;
    return html`<button type="button" role="option" class="card ${selected ? "is-selected" : ""}"
      aria-selected=${selected ? "true" : "false"} ?disabled=${this.readonly}
      title=${s.builtIn ? "Built-in style" : "Defined in this theme"}
      @click=${() => this.#commit({ variant: s.id })}>
      <span class="twin" aria-hidden="true">
        <span style=${buttonPreviewStyle(s, schemes, "small")}>Aa</span>
        <span style=${buttonHoverPreviewStyle(s, schemes, "small")}>Aa</span>
      </span>
      <strong>${s.name}</strong>
      <span class="meta">${s.builtIn ? "Built-in" : "This theme"}</span>
    </button>`;
  }

  override render() {
    const v = this._value;
    const styles = this.#styles();
    const current = currentLook(v);
    const unknown = current && !styles.some((s) => s.id === current);
    const schemes = this._palette?.schemes ?? [];
    const size = v.size ?? "medium";
    // 0.105: the theme's own styles sit beside Theme default; the package's built-in looks wait in a group
    // that opens by itself when nothing else is defined or one of them is the current value.
    const own = styles.filter((s) => !s.builtIn);
    const builtIns = styles.filter((s) => s.builtIn);
    const active = styles.find((s) => s.id === (current ?? BUTTON_DEFAULT_ID)) ?? styles[0];

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${current ? styles.find((s) => s.id === current)?.name ?? current : "Theme default"}</span>
          ${current ? html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#reset()}>Reset to theme</button>` : nothing}
        </div>

        <p class="sk-help">Choose a button look from this theme. Hover preview shows the pressed/hover colour.</p>

        <div class="grid" role="listbox" aria-label="Button looks">
          <button type="button" role="option" class="card ${!current ? "is-selected" : ""}"
            aria-selected=${!current ? "true" : "false"} ?disabled=${this.readonly} @click=${() => this.#reset()}>
            <span class="twin" aria-hidden="true">
              <span style=${buttonPreviewStyle(styles.find((s) => s.id === BUTTON_DEFAULT_ID) ?? styles[0], schemes, "small")}>Aa</span>
              <span style=${buttonHoverPreviewStyle(styles.find((s) => s.id === BUTTON_DEFAULT_ID) ?? styles[0], schemes, "small")}>Aa</span>
            </span>
            <strong>Theme default</strong>
            <span class="meta">Inherit the theme Default button</span>
          </button>
          ${own.map((s) => this.#card(s, current, schemes))}
        </div>
        ${builtIns.length
          ? html`<details class="more" ?open=${!own.length || builtIns.some((s) => s.id === current)}>
              <summary>Built-in looks (${builtIns.length})</summary>
              <div class="grid" role="listbox" aria-label="Built-in button looks">
                ${builtIns.map((s) => this.#card(s, current, schemes))}
              </div>
            </details>`
          : nothing}
        ${unknown
          ? html`<p class="sk-warning" role="status">"${current}" is not a style of this page's theme, so it shows as Primary. Pick one of the looks above.</p>`
          : nothing}

        <div class="sk-row">
          <label class="sk-field">
            <span class="sk-label">On phones</span>
            <span><input type="checkbox" ?disabled=${this.readonly} .checked=${v.fullWidthMobile === true}
              @change=${(e: Event) => this.#commit({ fullWidthMobile: (e.target as HTMLInputElement).checked })} /> Full width</span>
          </label>
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview${this._palette ? ` · ${this._palette.themeName}` : ""}</div>
          <div class="twin large">
            <span class="twin-item"><small>Normal</small><span style=${buttonPreviewStyle(active, schemes, size)}>Get started</span></span>
            <span class="twin-item"><small>Hover</small><span style=${buttonHoverPreviewStyle(active, schemes, size)}>Get started</span></span>
          </div>
        </div>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .more {
        margin-top: var(--uui-size-space-3);
      }
      .more > summary {
        cursor: pointer;
        font-weight: 600;
        margin-bottom: var(--uui-size-space-3);
      }
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(8.5rem, 1fr));
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-4);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 6px;
        align-items: stretch;
        text-align: left;
        padding: 10px;
        border: 1px solid var(--uui-color-border);
        border-radius: 10px;
        background: var(--uui-color-surface);
        color: inherit;
        cursor: pointer;
        font: inherit;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: inset 0 0 0 1px var(--uui-color-selected);
      }
      .card strong { font-size: 13px; }
      .meta { font-size: 11px; color: var(--uui-color-text-alt); }
      .twin { display: flex; gap: 6px; align-items: center; }
      .twin.large { gap: 18px; }
      .twin-item { display: grid; gap: 4px; }
      .twin-item small { font-size: 10px; text-transform: uppercase; letter-spacing: .05em; color: var(--uui-color-text-alt); }
    `,
  ];
}

export default UmbfySkButtonStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-button-style-picker": UmbfySkButtonStylePickerElement;
  }
}
