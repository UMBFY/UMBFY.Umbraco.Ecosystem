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
 * UMBFY Typography Picker (SK-08.12 / SK-08.14; visual choices in 0.87): the HTML element (meaning) and the look (a theme text preset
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
  /** Kept open once the editor opens it, so an unrelated re-render does not collapse it again (0.104). */
  @state() private _open = false;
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

  /** A row of pills for one fine-tuning choice; Default clears it (the look's own value applies). */
  #pills(label: string, current: string | undefined, options: readonly { value: string; label: string }[], onChange: (v: string) => void, inherit = { label: "Default", detail: "from the look" }) {
    return optionGrid({
      label,
      value: current ?? null,
      inherit,
      options: options.map((o) => ({ value: o.value, label: o.label })),
      layout: "pills",
      onChange: (value) => onChange(value ?? ""),
    });
  }

  /** Look per device: the same pills, Default following the larger device. */
  #deviceLooks(presets: DesignTextPreset[]) {
    const v = this._value;
    const options = presets.map((p) => ({ value: p.roleId, label: p.name }));
    return html`
      ${this.#pills("Tablet look", v.responsive?.tablet, options, (value) => this.#commit({ responsive: { ...v.responsive, tablet: value || undefined } }), { label: "Same as desktop", detail: "default" })}
      ${this.#pills("Phone look", v.responsive?.mobile, options, (value) => this.#commit({ responsive: { ...v.responsive, mobile: value || undefined } }), { label: "Same as tablet", detail: "default" })}
    `;
  }

  #presets(): DesignTextPreset[] {
    return this._palette?.textPresets?.length ? this._palette.textPresets : TEXT_PRESETS;
  }

  /** Alignment as pictures; Default follows the section (Settings › Width & Alignment), Left is explicit. */
  #alignment(): unknown {
    const glyph = (value: string) => html`<span class="tp-align tp-align--${value}"><i></i><i></i><i></i></span>`;
    return optionGrid({
      label: "Alignment",
      value: this._value.alignment ?? null,
      inherit: { label: "Follow section", detail: "Width & Alignment", visual: glyph("auto") },
      options: [
        ...ALIGN_CHIPS.map((c) => ({ value: c.value as string, label: c.label as string, visual: glyph(c.value) })),
        { value: "justify", label: "Justify", visual: glyph("justify"), help: "Long text only" },
      ],
      layout: "tiles",
      onChange: (alignment) => this.#commit({ alignment: alignment ?? "" }),
    });
  }

  #colour(): unknown {
    const current = this._value.colorTokenId ?? "";
    const legacy = current.startsWith("color.") ? current : "";
    return html`${optionGrid({
      label: "Text colour",
      value: current || null,
      inherit: { label: "Automatic", detail: "readable on the background" },
      options: TEXT_COLOR_ROLES.map((role) => ({ value: role.value, label: role.label, help: role.hint })),
      layout: "pills",
      onChange: (colorTokenId) => this.#commit({ colorTokenId: colorTokenId ?? "" }),
    })}
    ${legacy
      ? html`<p class="sk-help">This text still uses a legacy colour token (${legacy}). Pick one of the options above to replace it.</p>`
      : nothing}`;
  }

  /** Every look as an "Aa" tile at its size (theme styles first), so the size is picked by sight. */
  #allLookTiles(presets: DesignTextPreset[]): unknown {
    const v = this._value;
    const ordered = [...presets.filter((p) => p.builtIn === false), ...presets.filter((p) => p.builtIn !== false)];
    const font = (p: DesignTextPreset) =>
      p.group === "Body" || p.group === "Small" ? this._palette?.bodyFont ?? "inherit" : this._palette?.headingFont ?? "inherit";
    return optionGrid({
      label: "Look (text style)",
      value: v.roleId ?? null,
      inherit: { label: "Theme default", detail: "for this text", visual: html`<span class="tp-look tp-look--default">Aa</span>` },
      options: ordered.map((p) => ({
        value: p.roleId,
        label: p.name,
        help: p.builtIn === false ? "Theme style" : p.group,
        visual: html`<span class="tp-look" style=${`font-family:${font(p)};font-size:${p.size ? `max(12px, min(calc(${p.size} * 0.6), 38px))` : "20px"};font-weight:${p.weight ?? (p.group === "Body" || p.group === "Small" ? "400" : "700")}`}>Aa</span>`,
      })),
      layout: "tiles",
      onChange: (roleId) => this.#commit({ roleId: roleId ?? "" }),
    });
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

  #trackOpen = (event: Event) => {
    this._open = (event.target as HTMLDetailsElement).open;
  };

  override render() {
    if (this._headingEditor) return this.#renderHeading();
    const v = this._value;
    const inherited = v.mode === "inherit";
    const presets = this.#presets();
    const preset = presetForRole(presets, v.roleId);
    const element = v.element || this._defaultElement;
    const showH1Warning = element === "h1" && !this._allowH1;

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${inherited ? "Follows the theme" : typographySummary(v, presets, this._defaultElement)}</span>
          ${inherited ? nothing : html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#reset()}>Reset to theme</button>`}
        </div>

        <details class="sk-details sk-details--main" ?open=${this._open || !inherited} @toggle=${this.#trackOpen}>
          <summary>${inherited ? "Change the text style" : "Text style options"}</summary>
        ${this._elements.length > 1
          ? optionGrid({
              label: "HTML element (meaning)",
              help: "What the text is for search engines and screen readers. The look sets its size.",
              value: v.element ?? null,
              inherit: { label: "Default", detail: this._defaultElement === "p" ? "paragraph" : this._defaultElement.toUpperCase() },
              options: this._elements.map((e) => ({
                value: e,
                label: e === "p" ? "Paragraph" : e === "div" ? "Block" : e === "span" ? "Inline" : e.toUpperCase(),
                ariaLabel: e === "p" ? "Paragraph (p)" : e === "div" ? "Block (div)" : e === "span" ? "Inline (span)" : `Heading ${e.slice(1)} (${e})`,
              })),
              layout: "pills",
              onChange: (element) => this.#commit({ element: element ?? "" }),
            })
          : nothing}
        ${this.#allLookTiles(presets)}
        ${this.#alignment()}
        ${this.#colour()}

        ${showH1Warning
          ? html`<p class="sk-warning" role="status">Use one H1 per page, normally the page's main (hero) heading. Pick H2 here and use the look to make it large.</p>`
          : nothing}

        <details class="sk-details">
          <summary>More text options</summary>
          ${this.#pills("Weight", v.weight, TYPE_OPTIONS.weight, (value) => this.#commit({ weight: value }))}
          ${this.#pills("Line height", v.lineHeight, TYPE_OPTIONS.lineHeight, (value) => this.#commit({ lineHeight: value }))}
          ${this.#pills("Letter spacing", v.letterSpacing, TYPE_OPTIONS.letterSpacing, (value) => this.#commit({ letterSpacing: value }))}
          ${this.#pills("Font", v.family, TYPE_OPTIONS.family, (value) => this.#commit({ family: value }))}
          ${this.#pills("Capitals", v.textTransform, TYPE_OPTIONS.transform, (value) => this.#commit({ textTransform: value }))}
          ${this.#deviceLooks(presets)}
        </details>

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
        <details class="sk-details sk-details--main" ?open=${this._open || !inherited} @toggle=${this.#trackOpen}>
          <summary>${inherited ? "Change the heading style" : "Heading style options"}</summary>
        ${this.#lookTiles(presets)}
        ${this.#colour()}
        <details class="sk-details">
          <summary>More text options</summary>
          ${this.#pills("Font", v.family, TYPE_OPTIONS.family, (value) => this.#commit({ family: value }))}
          ${this.#pills("Capitals", v.textTransform, TYPE_OPTIONS.transform, (value) => this.#commit({ textTransform: value }))}
          ${this.#pills("Letter spacing", v.letterSpacing, TYPE_OPTIONS.letterSpacing, (value) => this.#commit({ letterSpacing: value }))}
          ${this.#pills("Line height", v.lineHeight, TYPE_OPTIONS.lineHeight, (value) => this.#commit({ lineHeight: value }))}
          ${this.#deviceLooks(presets)}
        </details>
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
      .sk-details > summary { margin-bottom: 10px; }
      .sk-details--main > summary { font-weight: 700; }
      .sk-details--main > .sk-details { margin-left: 0; }
      .tp-align { display: grid; gap: 3px; width: 22px; height: 22px; align-content: center; }
      .tp-align i { display: block; height: 2px; border-radius: 1px; background: currentColor; }
      .tp-align i:nth-child(2) { width: 62%; }
      .tp-align i:nth-child(3) { width: 82%; }
      .tp-align--center { justify-items: center; }
      .tp-align--end { justify-items: end; }
      .tp-align--justify i { width: 100%; }
      .tp-align--auto { justify-items: center; padding: 3px; box-sizing: border-box; border: 1px dashed currentColor; border-radius: 4px; opacity: .7; }
    `,
  ];
}

export default UmbfySkTypographyPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-typography-picker": UmbfySkTypographyPickerElement;
  }
}
