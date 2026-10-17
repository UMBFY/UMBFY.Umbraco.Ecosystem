import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type ContentStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignPalette, DesignTextPreset } from "../api/design.api.js";
import { stylePickerSummary, type StylePickerOption } from "../shared/style-picker.js";
import { CONTENT_DEFAULT_ID } from "../shared/theme-designer.js";

const DEFAULT: ContentStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

/**
 * UMBFY Content Style Picker (THEME-R05): picks a Content Style id from the page theme
 * (`umbfy-content-default`, `umbfy-cN`, or legacy slug). Stores a stable style id only.
 */
@customElement("umbfy-sk-content-style-picker")
export class UmbfySkContentStylePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<ContentStyleValue>(raw, DEFAULT));
  }

  public get value(): ContentStyleValue {
    return this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: ContentStyleValue = { ...DEFAULT };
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
    const presets = this._palette?.textPresets?.filter((p) => p.builtIn === false) ?? [];
    const fromPalette: StylePickerOption[] = presets.map((p) => ({
      id: p.id,
      name: p.name,
      isDefault: p.id === CONTENT_DEFAULT_ID,
      description: p.group,
    }));
    if (!fromPalette.some((o) => o.id === CONTENT_DEFAULT_ID)) {
      fromPalette.unshift({
        id: CONTENT_DEFAULT_ID,
        name: "Default Content",
        isDefault: true,
        description: "Theme default body look",
      });
    }
    return fromPalette;
  }

  #preview(preset: DesignTextPreset | undefined): string {
    const scheme = this._palette?.schemes.find((s) => s.id === (preset?.schemeId ?? "page"));
    const bg = scheme?.background ?? "#f8fafc";
    const fg = scheme?.foreground ?? "#0f172a";
    return [
      `background:${preset?.schemeId || preset?.gradientFrom ? bg : "transparent"}`,
      `color:${fg}`,
      `font-family:${this._palette?.headingFont ?? "inherit"}`,
      `font-size:${preset?.size ?? "1.1rem"}`,
      `font-weight:${preset?.weight ?? "600"}`,
      "padding:0.5rem 0.65rem",
      "border-radius:6px",
      "line-height:1.3",
    ].join(";");
  }

  override render() {
    const v = this._value;
    const options = this.#options();
    const current = v.mode === "inherit" ? undefined : v.styleId;
    const unknown = current && !options.some((o) => o.id === current);
    const presets = this._palette?.textPresets ?? [];

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${stylePickerSummary(v.mode, current, options)}</span>
          ${current
            ? html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#commit(undefined)}>Reset to theme</button>`
            : nothing}
        </div>
        <p class="sk-help">Choose a Content Style from this page's theme. Colours and type come from the Theme Designer.</p>
        <div class="grid" role="listbox" aria-label="Content styles">
          <button
            type="button"
            role="option"
            class="card ${!current ? "is-selected" : ""}"
            aria-selected=${!current ? "true" : "false"}
            ?disabled=${this.readonly}
            @click=${() => this.#commit(undefined)}
          >
            <span class="sketch" style=${this.#preview(undefined)} aria-hidden="true">Aa</span>
            <strong>Theme default</strong>
            <span class="meta">Inherit the theme Default Content style</span>
          </button>
          ${options.map((opt) => {
            const preset = presets.find((p) => p.id === opt.id);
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
                <span class="sketch" style=${this.#preview(preset)} aria-hidden="true">Aa</span>
                <strong>${opt.name}</strong>
                <span class="meta">${opt.isDefault ? "Default · " : ""}${opt.description ?? opt.id}</span>
              </button>
            `;
          })}
        </div>
        ${unknown
          ? html`<p class="sk-warning" role="status">"${current}" is not in this theme, so the page falls back to Default Content.</p>`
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
      .sketch {
        display: flex;
        align-items: center;
        justify-content: center;
        min-height: 2.75rem;
        border: 1px dashed var(--uui-color-border);
      }
      .meta { font-size: 0.8rem; opacity: 0.75; }
    `,
  ];
}

export default UmbfySkContentStylePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-content-style-picker": UmbfySkContentStylePickerElement;
  }
}
