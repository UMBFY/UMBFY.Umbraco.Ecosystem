import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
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
  TEXT_COLOR_ROLES,
  TYPE_OPTIONS,
  ALIGN_CHIPS,
  elementsFromConfig,
  presetForRole,
  typographySummary,
  headingOwnedSettings,
  headingLooks,
} from "../shared/typography.js";
import { controlStyles, optionGrid } from "../shared/visual-controls.js";

const DEFAULT: TypographyStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

/**
 * UMBFY Typography Picker (SK-08.12 / SK-08.14): the HTML element (meaning) and the look (a theme text preset
 * plus optional weight, line height, tracking, family, scheme-relative colour, visual alignment and per-device
 * presets) are chosen separately.
 * Data type configuration: `elements` (allowed elements, e.g. "h2,h3,h4,p"), `defaultElement`, `allowH1`, and
 * `headingEditor` (0.77): the block's Heading editor in Content owns tag, size, weight and alignment, so this picker
 * offers the look (as tiles), colour and fine-tuning only, and shows any of those four still stored here with a Clear.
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
    const owned = config?.getValueByAlias<unknown>("headingEditor");
    this._headingEditor = owned === true || owned === "true" || owned === "1";
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: TypographyStyleValue = { ...DEFAULT };
  @state() private _elements: string[] = [];
  @state() private _defaultElement = "";
  @state() private _allowH1 = false;
  @state() private _headingEditor = false;
  @state() private _palette?: DesignPalette;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  #commit(patch: Partial<TypographyStyleValue>): void {
    if (this.readonly) return;
    const next: TypographyStyleValue = { ...this._value, ...patch, mode: "preset" };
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

  #alignment(): unknown {
    const current = this._value.alignment ?? "";
    return html`<div class="sk-field">
      <span class="sk-label" id="sk-type-align-label">Alignment</span>
      <div class="sk-align" role="radiogroup" aria-labelledby="sk-type-align-label">
        <button
          type="button"
          class="sk-align-btn"
          role="radio"
          aria-checked=${!current || current === "start" ? "true" : "false"}
          ?disabled=${this.readonly}
          title="Left"
          @click=${() => this.#commit({ alignment: "start" })}
        >
          <span class="sk-align-icon sk-align-icon--start" aria-hidden="true"></span>
          <span>Left</span>
        </button>
        ${ALIGN_CHIPS.filter((c) => c.value !== "start").map(
          (chip) => html`<button
            type="button"
            class="sk-align-btn"
            role="radio"
            aria-checked=${current === chip.value ? "true" : "false"}
            ?disabled=${this.readonly}
            title=${chip.label}
            @click=${() => this.#commit({ alignment: chip.value })}
          >
            <span class="sk-align-icon sk-align-icon--${chip.value}" aria-hidden="true"></span>
            <span>${chip.label}</span>
          </button>`,
        )}
      </div>
    </div>`;
  }

  #colour(): unknown {
    const current = this._value.colorTokenId ?? "";
    const legacy = current.startsWith("color.") ? current : "";
    return html`<div class="sk-field">
      <span class="sk-label" id="sk-type-color-label">Text colour</span>
      <div class="sk-chips" role="radiogroup" aria-labelledby="sk-type-color-label">
        <button
          type="button"
          class="sk-btn"
          role="radio"
          aria-pressed=${!current ? "true" : "false"}
          ?disabled=${this.readonly}
          @click=${() => this.#commit({ colorTokenId: "" })}
        >Follows background</button>
        ${TEXT_COLOR_ROLES.map(
          (role) => html`<button
            type="button"
            class="sk-btn"
            role="radio"
            aria-pressed=${current === role.value ? "true" : "false"}
            title=${role.hint}
            ?disabled=${this.readonly}
            @click=${() => this.#commit({ colorTokenId: role.value })}
          >${role.label}</button>`,
        )}
      </div>
      ${legacy
        ? html`<p class="sk-help">This text still uses a legacy colour token (${legacy}). Pick one of the options above to replace it.</p>`
        : nothing}
    </div>`;
  }

  /** Heading looks as tiles: an "Aa" at each size (theme styles first), so the size is picked by sight. */
  #lookTiles(presets: DesignTextPreset[]): unknown {
    const v = this._value;
    const looks = headingLooks(presets, v.roleId);
    const sample = (p: DesignTextPreset) => html`<span class="tp-look" style=${`font-family:${this._palette?.headingFont ?? "inherit"};font-size:${p.size ? `max(13px, min(calc(${p.size} * 0.6), 40px))` : "22px"};font-weight:${p.weight ?? "700"}`}>Aa</span>`;
    return optionGrid({
      label: "Look",
      help: "Replaces the heading's size (Content › Heading › Typography).",
      value: v.roleId ?? null,
      inherit: { label: "Heading size", detail: "From Content", visual: html`<span class="tp-look tp-look--default">Aa</span>` },
      options: looks.map((p) => ({ value: p.roleId, label: p.name, visual: sample(p), help: p.builtIn === false ? "Theme style" : undefined })),
      layout: "tiles",
      onChange: (roleId) => this.#commit({ roleId: roleId ?? "" }),
    });
  }

  /** Older values of what the Heading editor now owns: still applied, shown so they can be cleared. */
  #ownedNotice(): unknown {
    const owned = headingOwnedSettings(this._value);
    if (!this._headingEditor || owned.length === 0) return nothing;
    return html`<div class="sk-warning tp-owned" role="status">
      <span>Also set here: ${owned.map((o) => o.label).join(", ")}. These override the heading's own settings in Content.</span>
      <button type="button" class="sk-btn" ?disabled=${this.readonly}
        @click=${() => this.#commit(Object.fromEntries(owned.map((o) => [o.key, undefined])) as Partial<TypographyStyleValue>)}>Use the heading's own</button>
    </div>`;
  }

  override render() {
    if (this._headingEditor) return this.#renderHeading();
    const v = this._value;
    const inherited = v.mode === "inherit";
    const presets = this.#presets();
    const preset = presetForRole(presets, v.roleId);
    const element = v.element || this._defaultElement;
    const themeStyles = presets.filter((p) => p.builtIn === false);
    const builtIns = presets.filter((p) => p.builtIn !== false);
    const groups = [...new Set(builtIns.map((p) => p.group))];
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
            <label for="sk-type-preset">Look (text style)</label>
            <select id="sk-type-preset" class="sk-select" ?disabled=${this.readonly} .value=${v.roleId ?? ""} @change=${(e: Event) => this.#commit({ roleId: (e.target as HTMLSelectElement).value })}>
              <option value="">Theme default</option>
              ${themeStyles.length
                ? html`<optgroup label="Theme styles">${themeStyles.map((p) => html`<option value=${p.roleId} ?selected=${p.roleId === v.roleId}>${p.name}</option>`)}</optgroup>`
                : nothing}
              ${groups.map((g) => html`<optgroup label=${g}>${builtIns.filter((p) => p.group === g).map((p) => html`<option value=${p.roleId} ?selected=${p.roleId === v.roleId}>${p.name}</option>`)}</optgroup>`)}
            </select>
          </div>
        </div>

        ${this.#alignment()}
        ${this.#colour()}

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
            ${this.#select("Justify", "sk-type-justify", v.alignment === "justify" ? "justify" : "", [{ value: "justify", label: "Justify" }], (value) => this.#commit({ alignment: value || "start" }), "Off")}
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

  #renderHeading() {
    const v = this._value;
    const inherited = v.mode === "inherit";
    const presets = this.#presets();
    const preset = presetForRole(presets, v.roleId);
    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${inherited ? "Follows the theme" : typographySummary(v, presets, this._defaultElement)}</span>
          ${inherited ? nothing : html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#reset()}>Reset to theme</button>`}
        </div>
        ${this.#ownedNotice()}
        ${this.#lookTiles(presets)}
        ${this.#colour()}
        <details class="sk-details">
          <summary>More text options</summary>
          <div class="sk-row">
            ${this.#select("Font", "sk-type-family", v.family, TYPE_OPTIONS.family, (value) => this.#commit({ family: value }))}
            ${this.#select("Capitals", "sk-type-transform", v.textTransform, TYPE_OPTIONS.transform, (value) => this.#commit({ textTransform: value }))}
            ${this.#select("Letter spacing", "sk-type-ls", v.letterSpacing, TYPE_OPTIONS.letterSpacing, (value) => this.#commit({ letterSpacing: value }))}
            ${this.#select("Line height", "sk-type-lh", v.lineHeight, TYPE_OPTIONS.lineHeight, (value) => this.#commit({ lineHeight: value }))}
          </div>
          <div class="sk-row">
            ${this.#select("Tablet look", "sk-type-tablet", v.responsive?.tablet, presets.map((p) => ({ value: p.roleId, label: p.name })), (value) => this.#commit({ responsive: { ...v.responsive, tablet: value || undefined } }), "Same as desktop")}
            ${this.#select("Phone look", "sk-type-mobile", v.responsive?.mobile, presets.map((p) => ({ value: p.roleId, label: p.name })), (value) => this.#commit({ responsive: { ...v.responsive, mobile: value || undefined } }), "Same as tablet")}
          </div>
        </details>
        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview · ${preset?.name ?? "heading size from Content"}${this._palette ? html` · ${this._palette.themeName}` : nothing}</div>
          <div style=${[
            `font-family:${v.family === "body" ? this._palette?.bodyFont ?? "inherit" : v.family === "mono" ? "monospace" : this._palette?.headingFont ?? "inherit"}`,
            `font-size:${preset?.size ?? "1.75rem"}`,
            `font-weight:${preset?.weight ?? "700"}`,
            `line-height:${TYPE_OPTIONS.lineHeightValue(v.lineHeight) ?? preset?.lineHeight ?? "1.2"}`,
            `letter-spacing:${TYPE_OPTIONS.letterSpacingValue(v.letterSpacing) ?? preset?.letterSpacing ?? "normal"}`,
            `text-transform:${v.textTransform ?? preset?.textTransform ?? "none"}`,
            "margin:0",
          ].join(";")}>The quick brown fox jumps over the lazy dog</div>
        </div>
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    controlStyles,
    css`
      .vc-options--tiles { grid-template-columns: repeat(auto-fill, minmax(92px, 1fr)); gap: 8px; }
      .tp-look { display: grid; place-items: center; height: 40px; line-height: 1; color: var(--uui-color-text); }
      .tp-look--default { font-size: 22px; font-weight: 700; opacity: .55; }
      .tp-owned { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; justify-content: space-between; }
    `,
  ];
}

export default UmbfySkTypographyPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-typography-picker": UmbfySkTypographyPickerElement;
  }
}
