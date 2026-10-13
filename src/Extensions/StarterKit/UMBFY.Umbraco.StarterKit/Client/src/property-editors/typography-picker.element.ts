import { html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { SCHEMA_VERSION, type TypographyStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignPalette, DesignTextPreset } from "../api/design.api.js";
import {
  TEXT_PRESETS,
  TEXT_COLORS,
  TYPE_OPTIONS,
  elementsFromConfig,
  presetForRole,
  typographySummary,
} from "../shared/typography.js";

const DEFAULT: TypographyStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

/**
 * UMBFY Typography Picker (SK-08.12): the HTML element (meaning) and the look (a theme text preset plus optional
 * weight, line height, tracking, family, colour, alignment and per-device presets) are chosen separately.
 * Data type configuration: `elements` (allowed elements, e.g. "h2,h3,h4,p"), `defaultElement`, `allowH1`.
 */
@customElement("umbfy-sk-typography-picker")
export class UmbfySkTypographyPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<TypographyStyleValue>(raw, DEFAULT));
  }

  public get value(): TypographyStyleValue {
    return this._value;
  }

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._elements = elementsFromConfig(config?.getValueByAlias<unknown>("elements"));
    this._defaultElement = config?.getValueByAlias<string>("defaultElement") || (this._elements.length ? this._elements[0] : "");
    this._allowH1 = config?.getValueByAlias<boolean>("allowH1") === true;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: TypographyStyleValue = { ...DEFAULT };
  @state() private _elements: string[] = [];
  @state() private _defaultElement = "";
  @state() private _allowH1 = false;
  @state() private _palette?: DesignPalette;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  #commit(patch: Partial<TypographyStyleValue>): void {
    if (this.readonly) return;
    const next: TypographyStyleValue = { ...this._value, ...patch, mode: "preset" };
    // Drop empty choices so the stored value stays minimal and deterministic.
    for (const key of Object.keys(next) as (keyof TypographyStyleValue)[]) {
      if (next[key] === "" || next[key] === undefined) delete next[key];
    }
    if (next.responsive && !next.responsive.tablet && !next.responsive.mobile) delete next.responsive;
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #reset(): void {
    if (this.readonly) return;
    this._value = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #select(label: string, id: string, current: string | undefined, options: readonly { value: string; label: string }[], onChange: (v: string) => void, placeholder = "Theme default") {
    return html`<div class="sk-field">
      <label for=${id}>${label}</label>
      <select id=${id} class="sk-select" ?disabled=${this.readonly} .value=${current ?? ""} @change=${(e: Event) => onChange((e.target as HTMLSelectElement).value)}>
        <option value="">${placeholder}</option>
        ${options.map((o) => html`<option value=${o.value} ?selected=${o.value === current}>${o.label}</option>`)}
      </select>
    </div>`;
  }

  #presets(): DesignTextPreset[] {
    return this._palette?.textPresets?.length ? this._palette.textPresets : TEXT_PRESETS;
  }

  override render() {
    const v = this._value;
    const inherited = v.mode === "inherit";
    const presets = this.#presets();
    const preset = presetForRole(presets, v.roleId);
    const element = v.element || this._defaultElement;
    const groups = [...new Set(presets.map((p) => p.group))];
    const showH1Warning = element === "h1" && !this._allowH1;

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${inherited ? "Follows the theme" : typographySummary(v, presets, this._defaultElement)}</span>
          ${inherited ? nothing : html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#reset()}>Reset to theme</button>`}
        </div>

        <div class="sk-row">
          ${this._elements.length > 1
            ? this.#select(
                "HTML element (meaning)",
                "sk-type-element",
                v.element,
                this._elements.map((e) => ({ value: e, label: e === "p" ? "Paragraph (p)" : e === "div" ? "Block (div)" : e === "span" ? "Inline (span)" : `Heading ${e.slice(1)} (${e})` })),
                (value) => this.#commit({ element: value }),
                `Default (${this._defaultElement})`,
              )
            : nothing}
          <div class="sk-field">
            <label for="sk-type-preset">Look (text preset)</label>
            <select id="sk-type-preset" class="sk-select" ?disabled=${this.readonly} .value=${v.roleId ?? ""} @change=${(e: Event) => this.#commit({ roleId: (e.target as HTMLSelectElement).value })}>
              <option value="">Theme default</option>
              ${groups.map((g) => html`<optgroup label=${g}>${presets.filter((p) => p.group === g).map((p) => html`<option value=${p.roleId} ?selected=${p.roleId === v.roleId}>${p.name}</option>`)}</optgroup>`)}
            </select>
          </div>
        </div>

        ${showH1Warning
          ? html`<p class="sk-warning" role="status">Use one H1 per page, normally the page's main (hero) heading. Pick H2 here and use the look to make it large.</p>`
          : nothing}

        <details class="sk-details">
          <summary>More text options</summary>
          <div class="sk-row">
            ${this.#select("Weight", "sk-type-weight", v.weight, TYPE_OPTIONS.weight, (value) => this.#commit({ weight: value }))}
            ${this.#select("Line height", "sk-type-lh", v.lineHeight, TYPE_OPTIONS.lineHeight, (value) => this.#commit({ lineHeight: value }))}
            ${this.#select("Letter spacing", "sk-type-ls", v.letterSpacing, TYPE_OPTIONS.letterSpacing, (value) => this.#commit({ letterSpacing: value }))}
            ${this.#select("Font", "sk-type-family", v.family, TYPE_OPTIONS.family, (value) => this.#commit({ family: value }))}
            ${this.#select("Capitals", "sk-type-transform", v.textTransform, TYPE_OPTIONS.transform, (value) => this.#commit({ textTransform: value }))}
            ${this.#select("Alignment", "sk-type-align", v.alignment, TYPE_OPTIONS.alignment, (value) => this.#commit({ alignment: value }))}
            ${this.#select("Colour", "sk-type-color", v.colorTokenId, TEXT_COLORS, (value) => this.#commit({ colorTokenId: value }), "Follows the background")}
          </div>
          <div class="sk-row">
            ${this.#select("Tablet look", "sk-type-tablet", v.responsive?.tablet, presets.map((p) => ({ value: p.roleId, label: p.name })), (value) => this.#commit({ responsive: { ...v.responsive, tablet: value || undefined } }), "Same as desktop")}
            ${this.#select("Phone look", "sk-type-mobile", v.responsive?.mobile, presets.map((p) => ({ value: p.roleId, label: p.name })), (value) => this.#commit({ responsive: { ...v.responsive, mobile: value || undefined } }), "Same as tablet")}
          </div>
        </details>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">
            Preview · &lt;${element || "text"}&gt; · ${preset?.name ?? "theme default"}${this._palette ? html` · ${this._palette.themeName}` : nothing}
          </div>
          <div
            style=${[
              `font-family:${(preset?.group === "Body" || preset?.group === "Small" || v.family === "body") && v.family !== "heading" ? this._palette?.bodyFont ?? "inherit" : this._palette?.headingFont ?? "inherit"}`,
              `font-size:${preset?.size ?? (element.startsWith("h") ? "1.5rem" : "1rem")}`,
              `font-weight:${TYPE_OPTIONS.weightValue(v.weight) ?? preset?.weight ?? (element.startsWith("h") ? "700" : "400")}`,
              `line-height:${TYPE_OPTIONS.lineHeightValue(v.lineHeight) ?? preset?.lineHeight ?? "1.3"}`,
              `letter-spacing:${TYPE_OPTIONS.letterSpacingValue(v.letterSpacing) ?? preset?.letterSpacing ?? "normal"}`,
              `text-transform:${v.textTransform ?? preset?.textTransform ?? "none"}`,
              `text-align:${v.alignment ?? "start"}`,
              "margin:0",
            ].join(";")}
          >
            The quick brown fox jumps over the lazy dog
          </div>
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkTypographyPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-typography-picker": UmbfySkTypographyPickerElement;
  }
}
