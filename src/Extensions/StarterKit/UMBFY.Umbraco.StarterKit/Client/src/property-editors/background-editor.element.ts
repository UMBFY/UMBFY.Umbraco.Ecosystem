import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "@umbraco-cms/backoffice/media";
import type { UmbInputMediaElement } from "@umbraco-cms/backoffice/media";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type BackgroundKind, type BackgroundStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { COLOR_TOKEN_CATALOG } from "../shared/tokens.js";
import { consumeDesignPalette, contrastLabel } from "../shared/design-palette.js";
import { contrastRatio, type DesignPalette, type DesignScheme } from "../api/design.api.js";
import { backgroundSummary, previewBackground, schemeById } from "../shared/background.js";
import { fitLabel, normalizePlacement, PLACEMENT_ANCHORS } from "../shared/background-placement.js";

const DEFAULT: BackgroundStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit", kind: "inherit" };

const KINDS: { id: BackgroundKind; label: string }[] = [
  { id: "inherit", label: "Theme default" },
  { id: "scheme", label: "Colour scheme (recommended)" },
  { id: "gradient", label: "Gradient" },
  { id: "media", label: "Image" },
  { id: "transparent", label: "Transparent" },
  { id: "custom", label: "Custom colour (advanced)" },
];

const LEGACY_TOKENS = COLOR_TOKEN_CATALOG.filter((t) => t.category === "surface" || t.category === "brand");

/**
 * UMBFY Background Picker (SK-08.12): a colour scheme (background + matching text colours), a gradient between
 * two schemes, or an image with an overlay whose scheme also decides the text colour. Older "theme colour" values
 * keep working and can be switched to a scheme.
 */
@customElement("umbfy-sk-background-editor")
export class UmbfySkBackgroundEditorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(normalizeValue<BackgroundStyleValue>(raw, DEFAULT));
  }

  public get value(): BackgroundStyleValue {
    return this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: BackgroundStyleValue = { ...DEFAULT };
  @state() private _palette?: DesignPalette;

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
  }

  #commit(next: BackgroundStyleValue): void {
    if (this.readonly) return;
    const clean: BackgroundStyleValue = { ...next };
    for (const key of Object.keys(clean) as (keyof BackgroundStyleValue)[]) {
      if (clean[key] === "" || clean[key] === undefined) delete clean[key];
    }
    this._value = withSchemaVersion(clean);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #setKind(kind: BackgroundKind): void {
    const v = this._value;
    const mode = kind === "inherit" ? "inherit" : kind === "custom" ? "custom" : "preset";
    // Keep only what the new kind uses, so stale fields never render.
    const base: BackgroundStyleValue = { schemaVersion: SCHEMA_VERSION, mode, kind };
    if (kind === "scheme") {
      base.schemeId = v.schemeId ?? "soft";
      base.overlayOpacity = v.overlayOpacity;
    }
    if (kind === "gradient") {
      base.gradient = v.gradient ?? { type: "linear", from: "brand", to: "dark", angle: 135 };
      base.schemeId = v.schemeId;
      base.overlayOpacity = v.overlayOpacity;
    }
    if (kind === "media") {
      Object.assign(base, { mediaKey: v.mediaKey, mobileMediaKey: v.mobileMediaKey, fit: v.fit, position: v.position, focalPoint: v.focalPoint });
      base.schemeId = v.schemeId ?? "dark";
      base.overlayOpacity = v.overlayOpacity ?? 0.6;
    }
    if (kind === "inherit") {
      base.overlayOpacity = v.overlayOpacity;
      base.schemeId = v.schemeId;
    }
    if (kind === "custom") {
      base.customColor = v.customColor ?? "#2563EB";
      base.overlayOpacity = v.overlayOpacity;
      base.schemeId = v.schemeId;
    }
    this.#commit(base);
  }

  /** Overlay strength for Style media images and for Heroes whose photo/video comes from Content. */
  #overlayFields(v: BackgroundStyleValue, forMedia: boolean) {
    const opacity = v.overlayOpacity ?? (forMedia ? 0.6 : 0);
    return html`
      <div class="sk-field">
        <label for="sk-bg-overlay">Overlay on image / video (${Math.round(opacity * 100)}%)</label>
        <input id="sk-bg-overlay" class="sk-input" type="range" min="0" max="0.95" step="0.05" ?disabled=${this.readonly}
          .value=${String(opacity)} @input=${(e: Event) => this.#commit({ ...v, overlayOpacity: Number((e.target as HTMLInputElement).value) })} />
        <span class="sk-help">${forMedia
          ? "Dims the Style background image so text stays readable."
          : "Dims the photo or video behind the text. Set to 0% for no dimming."}</span>
      </div>
      ${opacity > 0 && opacity < 0.6
        ? html`<p class="sk-warning" role="status">Below 60% the photo/video decides how readable the text is. Check the page on a phone and a desktop before publishing.</p>`
        : nothing}
    `;
  }

  #schemes(): DesignScheme[] {
    return this._palette?.schemes ?? [];
  }

  #schemeGrid(selected: string | undefined, onPick: (id: string) => void, label: string) {
    const schemes = this.#schemes();
    if (schemes.length === 0) {
      return html`<p class="sk-help">Loading the theme's colour schemes…</p>`;
    }
    return html`<div class="sk-field">
      <span class="sk-label" id="sk-bg-scheme-label">${label}</span>
      <div class="sk-scheme-grid" role="group" aria-labelledby="sk-bg-scheme-label">
        ${schemes.map((s) => {
          const text = s.checks.find((c) => c.pair === "text");
          return html`<button type="button" class="sk-scheme" ?disabled=${this.readonly} aria-pressed=${selected === s.id ? "true" : "false"}
            style="background:${s.background};color:${s.foreground}" @click=${() => onPick(s.id)}>
            <strong>${s.name}</strong>
            <small style="color:${s.muted}">Text · <span style="color:${s.link};text-decoration:underline">link</span></small>
            <small>${text ? contrastLabel(text.ratio, text.required) : ""}</small>
          </button>`;
        })}
      </div>
    </div>`;
  }

  #schemeSelect(id: string, label: string, current: string | undefined, onChange: (v: string) => void, placeholder?: string) {
    return html`<div class="sk-field">
      <label for=${id}>${label}</label>
      <select id=${id} class="sk-select" ?disabled=${this.readonly} @change=${(e: Event) => onChange((e.target as HTMLSelectElement).value)}>
        ${placeholder ? html`<option value="">${placeholder}</option>` : nothing}
        ${this.#schemes().map((s) => html`<option value=${s.id} ?selected=${s.id === current}>${s.name}</option>`)}
      </select>
    </div>`;
  }

  #media(label: string, key: string | undefined, onChange: (key: string | undefined) => void, help: string) {
    return html`<div class="sk-field">
      <span class="sk-label">${label}</span>
      <umb-input-media max="1" .selection=${key ? [key] : []}
        @change=${(e: Event) => onChange(((e.target as UmbInputMediaElement).selection ?? [])[0] || undefined)}></umb-input-media>
      <span class="sk-help">${help}</span>
    </div>`;
  }

  override render() {
    const v = this._value;
    const kind = (v.kind ?? "inherit") as BackgroundKind;
    const scheme = schemeById(this.#schemes(), v.schemeId ?? (kind === "gradient" ? v.gradient?.from : undefined));

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${backgroundSummary(v, this.#schemes())}</span>
          ${kind === "inherit" ? nothing : html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#setKind("inherit")}>Reset to theme</button>`}
        </div>

        <div class="sk-field">
          <label for="sk-bg-kind">Background</label>
          <select id="sk-bg-kind" class="sk-select" ?disabled=${this.readonly} @change=${(e: Event) => this.#setKind((e.target as HTMLSelectElement).value as BackgroundKind)}>
            ${KINDS.map((k) => html`<option value=${k.id} ?selected=${k.id === kind}>${k.label}</option>`)}
            ${kind === "semantic" ? html`<option value="semantic" selected>Theme colour (older setting)</option>` : nothing}
          </select>
        </div>

        ${kind === "scheme"
          ? this.#schemeGrid(v.schemeId, (id) => this.#commit({ ...v, schemeId: id }), "Colour scheme: text, links and borders follow it")
          : nothing}

        ${kind === "gradient"
          ? html`<div class="sk-row">
                <div class="sk-field">
                  <label for="sk-bg-gtype">Type</label>
                  <select id="sk-bg-gtype" class="sk-select" ?disabled=${this.readonly}
                    @change=${(e: Event) => this.#commit({ ...v, gradient: { ...v.gradient, type: (e.target as HTMLSelectElement).value as "linear" | "radial" } })}>
                    <option value="linear" ?selected=${v.gradient?.type !== "radial"}>Linear</option>
                    <option value="radial" ?selected=${v.gradient?.type === "radial"}>Radial</option>
                  </select>
                </div>
                ${this.#schemeSelect("sk-bg-gfrom", "From", v.gradient?.from, (id) => this.#commit({ ...v, gradient: { ...v.gradient, from: id } }))}
                ${this.#schemeSelect("sk-bg-gto", "To", v.gradient?.to, (id) => this.#commit({ ...v, gradient: { ...v.gradient, to: id } }))}
                ${this.#schemeSelect("sk-bg-gtext", "Text colours from", v.schemeId, (id) => this.#commit({ ...v, schemeId: id || undefined }), "The first colour")}
              </div>
              ${v.gradient?.type !== "radial"
                ? html`<div class="sk-field">
                    <label for="sk-bg-gangle">Direction (${v.gradient?.angle ?? 135}°)</label>
                    <input id="sk-bg-gangle" class="sk-input" type="range" min="0" max="360" step="15" ?disabled=${this.readonly}
                      .value=${String(v.gradient?.angle ?? 135)}
                      @input=${(e: Event) => this.#commit({ ...v, gradient: { ...v.gradient, angle: Number((e.target as HTMLInputElement).value) } })} />
                  </div>`
                : nothing}
              <p class="sk-help">Text is checked against the first colour; make sure it also reads well where the gradient ends.</p>`
          : nothing}

        ${kind === "media"
          ? html`${this.#media("Image", v.mediaKey, (key) => this.#commit({ ...v, mediaKey: key }), "Large landscape photos work best; text sits on top.")}
              ${this.#media("Phone image (optional)", v.mobileMediaKey, (key) => this.#commit({ ...v, mobileMediaKey: key }), "A portrait crop shown on phones instead.")}
              <div class="sk-field">
                <span class="sk-label" id="sk-bg-fit">Fit</span>
                <div class="sk-chips" role="group" aria-labelledby="sk-bg-fit">
                  ${(["cover", "contain"] as const).map((fit) => html`<button type="button" class="sk-btn" ?disabled=${this.readonly}
                    aria-pressed=${(v.fit ?? "cover") === fit ? "true" : "false"}
                    @click=${() => this.#commit({ ...v, fit })}>${fitLabel(fit)}</button>`)}
                </div>
              </div>
              <div class="sk-field">
                <span class="sk-label" id="sk-bg-anchor">Image focus</span>
                <div class="sk-pad" role="group" aria-labelledby="sk-bg-anchor">
                  ${PLACEMENT_ANCHORS.map((cell) => {
                    const active = normalizePlacement(v.position) === cell.id;
                    return html`<button type="button" class="sk-pad-cell" ?disabled=${this.readonly}
                      aria-pressed=${active ? "true" : "false"} title=${cell.label}
                      @click=${() => this.#commit({ ...v, position: cell.id === "center" ? undefined : cell.id })}></button>`;
                  })}
                </div>
                <span class="sk-help">Pick which part of the photo stays in view when it is cropped.</span>
              </div>
              ${this.#schemeSelect("sk-bg-overlay-scheme", "Overlay & text colours", v.schemeId, (id) => this.#commit({ ...v, schemeId: id || undefined }), "No overlay scheme")}
              ${this.#overlayFields(v, true)}`
          : nothing}

        ${kind === "inherit" || kind === "scheme" || kind === "custom"
          ? html`<details class="sk-field sk-details" ?open=${(v.overlayOpacity ?? 0) > 0 || (kind !== "scheme" && !!v.schemeId)}>
                <summary>Overlay for a photo or video from Content</summary>
                <span class="sk-help">Only used where the block's own content has a photo or video behind the text (a Hero, for example).</span>
                ${kind !== "scheme" ? this.#schemeSelect("sk-bg-hero-overlay-scheme", "Overlay colour (optional)", v.schemeId, (id) => this.#commit({ ...v, schemeId: id || undefined }), "Black") : nothing}
                ${this.#overlayFields(v, false)}
              </details>`
          : nothing}

        ${kind === "custom"
          ? html`<div class="sk-field">
                <label for="sk-bg-custom">Custom colour</label>
                <input id="sk-bg-custom" class="sk-input" type="color" ?disabled=${this.readonly} .value=${v.customColor ?? "#2563eb"}
                  @input=${(e: Event) => this.#commit({ ...v, mode: "custom", kind: "custom", customColor: (e.target as HTMLInputElement).value })} />
              </div>
              ${this.#customContrast(v.customColor ?? "#2563eb")}`
          : nothing}

        ${kind === "semantic"
          ? html`<div class="sk-field">
                <label for="sk-bg-token">Theme colour</label>
                <select id="sk-bg-token" class="sk-select" ?disabled=${this.readonly}
                  @change=${(e: Event) => this.#commit({ ...v, mode: "preset", kind: "semantic", colorTokenId: (e.target as HTMLSelectElement).value })}>
                  ${LEGACY_TOKENS.map((t) => html`<option value=${t.id} ?selected=${t.id === v.colorTokenId}>${t.label}</option>`)}
                </select>
              </div>
              <p class="sk-help">This older setting keeps working. Choose "Colour scheme" to get matching link and border colours too.</p>`
          : nothing}

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview${this._palette ? ` · ${this._palette.themeName}` : ""}</div>
          <div style=${previewBackground(v, this.#schemes())}>
            <strong style="display:block;font-size:1.1rem">Section heading</strong>
            <span style=${scheme ? `color:${scheme.muted}` : ""}>Supporting text</span> ·
            <span style="text-decoration:underline;${scheme ? `color:${scheme.link}` : ""}">a link</span>
          </div>
        </div>
      </div>
    `;
  }

  #customContrast(colour: string) {
    const dark = contrastRatio("#111111", colour);
    const light = contrastRatio("#FFFFFF", colour);
    const best = Math.max(dark, light);
    return html`<p class=${best >= 4.5 ? "sk-help" : "sk-warning"} role="status">
      Text is not adjusted for custom colours. Best text: ${dark >= light ? "dark" : "white"} (${contrastLabel(best)}).
      ${best >= 4.5 ? "" : "No text colour reaches 4.5:1 on this colour."} A colour scheme does this for you.
    </p>`;
  }

  static override styles = [
    editorStyles,
    css`
      .sk-pad {
        display: grid;
        grid-template-columns: repeat(3, 1.75rem);
        gap: 4px;
        width: fit-content;
        padding: 6px;
        border: 1px solid var(--uui-color-border);
        border-radius: 8px;
        background: var(--uui-color-surface-alt);
      }
      .sk-pad-cell {
        width: 1.75rem;
        height: 1.75rem;
        padding: 0;
        border: 1px solid var(--uui-color-border);
        border-radius: 4px;
        background: var(--uui-color-surface);
        cursor: pointer;
      }
      .sk-pad-cell[aria-pressed="true"] {
        background: var(--uui-color-selected);
        border-color: var(--uui-color-selected);
      }
    `,
  ];
}

export default UmbfySkBackgroundEditorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-background-editor": UmbfySkBackgroundEditorElement;
  }
}
