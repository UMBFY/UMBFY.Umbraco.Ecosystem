import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type SectionStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignPalette, DesignSectionStyle } from "../api/design.api.js";
import { stylePickerSummary, type StylePickerOption } from "../shared/style-picker.js";
import { SECTION_DEFAULT_ID } from "../shared/theme-designer.js";

const DEFAULT: SectionStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

/**
 * UMBFY Section Style Picker (THEME-R07): picks a Section Style id from the page theme
 * (`umbfy-section-default`, `umbfy-sN`). Background / motion overrides stay on Background Editor.
 */
@customElement("umbfy-sk-section-style-picker")
export class UmbfySkSectionStylePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<SectionStyleValue>(raw, DEFAULT));
  }

  public get value(): SectionStyleValue {
    return this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: SectionStyleValue = { ...DEFAULT };
  @state() private _palette?: DesignPalette;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  #commit(styleId: string | undefined): void {
    if (this.readonly) return;
    if (!styleId) {
      this._value = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
    } else {
      this._value = withSchemaVersion({ schemaVersion: SCHEMA_VERSION, mode: "preset", styleId });
    }
    this.dispatchEvent(new UmbChangeEvent());
  }

  #options(): StylePickerOption[] {
    const styles = this._palette?.sectionStyles ?? [];
    const list: StylePickerOption[] = styles.map((s) => ({
      id: s.id,
      name: s.name,
      isDefault: s.id === SECTION_DEFAULT_ID || s.isDefault,
      description: s.scheme ?? s.padding ?? s.id,
    }));
    if (!list.some((o) => o.id === SECTION_DEFAULT_ID)) {
      list.unshift({
        id: SECTION_DEFAULT_ID,
        name: "Default Section",
        isDefault: true,
        description: "Theme default section padding",
      });
    }
    return list;
  }

  #preview(style: DesignSectionStyle | undefined): string {
    const scheme = this._palette?.schemes.find((s) => s.id === (style?.scheme ?? "surface"));
    const bg = scheme?.background ?? "#f1f5f9";
    const fg = scheme?.foreground ?? "#0f172a";
    const radius =
      style?.radius === "large" ? "12px" : style?.radius === "medium" ? "8px" : style?.radius === "small" ? "4px" : "0";
    const shadow =
      style?.shadow === "elevated"
        ? "0 8px 20px rgba(15,23,42,.16)"
        : style?.shadow === "soft"
          ? "0 4px 12px rgba(15,23,42,.1)"
          : style?.shadow === "subtle"
            ? "0 1px 3px rgba(15,23,42,.1)"
            : "none";
    return `background:${style?.scheme || style?.gradientFrom ? bg : "#f8fafc"};color:${fg};border-radius:${radius};box-shadow:${shadow};padding:0.65rem;min-height:2.75rem;display:flex;align-items:center;justify-content:center;`;
  }

  override render() {
    const v = this._value;
    const options = this.#options();
    const current = v.mode === "inherit" ? undefined : v.styleId;
    const unknown = current && !options.some((o) => o.id === current);
    const styles = this._palette?.sectionStyles ?? [];

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${stylePickerSummary(v.mode, current, options)}</span>
          ${current
            ? html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#commit(undefined)}>Reset to theme</button>`
            : nothing}
        </div>
        <p class="sk-help">Section Styles set background, padding and shadow. Use Background Editor for per-block media overlays.</p>
        <div class="grid" role="listbox" aria-label="Section styles">
          <button
            type="button"
            role="option"
            class="card ${!current ? "is-selected" : ""}"
            aria-selected=${!current ? "true" : "false"}
            ?disabled=${this.readonly}
            @click=${() => this.#commit(undefined)}
          >
            <span class="sketch" style=${this.#preview(undefined)} aria-hidden="true">Section</span>
            <strong>Theme default</strong>
            <span class="meta">Inherit Default Section</span>
          </button>
          ${options.map((opt) => {
            const style = styles.find((s) => s.id === opt.id);
            const selected = current === opt.id;
            return html`
              <button
                type="button"
                role="option"
                class="card ${selected ? "is-selected" : ""}"
                aria-selected=${selected ? "true" : "false"}
                ?disabled=${this.readonly}
                @click=${() => this.#commit(opt.id)}
              >
                <span class="sketch" style=${this.#preview(style)} aria-hidden="true">Section</span>
                <strong>${opt.name}</strong>
                <span class="meta">${opt.isDefault ? "Default · " : ""}${opt.description ?? opt.id}</span>
              </button>
            `;
          })}
        </div>
        ${unknown
          ? html`<p class="sk-warning" role="status">"${current}" is not in this theme, so the section falls back to Default.</p>`
          : nothing}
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
      .card:hover { border-color: var(--uui-color-border-emphasis); }
      .card:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
      .card.is-selected { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); }
      .meta { font-size: 0.8rem; opacity: 0.75; }
    `,
  ];
}

export default UmbfySkSectionStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-section-style-picker": UmbfySkSectionStylePickerElement;
  }
}
