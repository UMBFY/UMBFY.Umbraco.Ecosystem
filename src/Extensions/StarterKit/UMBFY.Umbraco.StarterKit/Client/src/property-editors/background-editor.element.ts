import { html, css, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "@umbraco-cms/backoffice/media";
import type { UmbInputMediaElement } from "@umbraco-cms/backoffice/media";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION, type BackgroundKind, type BackgroundStyleValue } from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import { COLOR_TOKEN_CATALOG } from "../shared/tokens.js";
import { consumeDesignPalette, contrastLabel } from "../shared/design-palette.js";
import { contrastRatio, type DesignPalette, type DesignScheme } from "../api/design.api.js";
import { backgroundSummary, previewBackground, schemeById } from "../shared/background.js";
import { fitLabel, normalizePlacement, PLACEMENT_ANCHORS } from "../shared/background-placement.js";
import { BACKGROUND_REPEATS, backgroundKindChoices, CARD_BACKGROUND_KINDS, GRADIENT_DIRECTIONS, OVERLAY_STOPS, imageReadability, inheritDetail, overlayText, showsContentOverlay } from "../shared/background-choices.js";
import { controlStyles, optionGrid, segmented, stopSlider, swatchPicker } from "../shared/visual-controls.js";
import { UMB_BLOCK_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/block";

const DEFAULT: BackgroundStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit", kind: "inherit" };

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
  /** Element type of the block's content (in a block's settings), to know whether it is a Hero. */
  @state() private _contentTypeKey?: string;
  /** `scope: "card"` on the data type: the background of the block's card, not of the band around it. */
  @state() private _card = false;

  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._card = config?.getValueByAlias<string>("scope") === "card";
  }

  constructor() {
    super();
    consumeDesignPalette(this, (palette) => (this._palette = palette));
    this.consumeContext(UMB_BLOCK_WORKSPACE_CONTEXT, (block) => {
      if (block) this.observe(block.content.contentTypeId, (id) => (this._contentTypeKey = id ?? undefined), "umbfyBlockContentType");
    });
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
      Object.assign(base, { mediaKey: v.kind === "video" ? v.posterMediaKey : v.mediaKey, mobileMediaKey: v.mobileMediaKey, fit: v.fit, position: v.position, focalPoint: v.focalPoint, repeat: v.repeat });
      base.schemeId = v.schemeId ?? "dark";
      // 0.105: a new image starts with an overlay that keeps the text readable on any photo, not a fixed 60%.
      base.overlayOpacity = v.overlayOpacity ?? this.#readableOverlay(base.schemeId);
    }
    if (kind === "video") {
      Object.assign(base, { mediaKey: v.kind === "video" ? v.mediaKey : undefined, posterMediaKey: v.posterMediaKey ?? (v.kind === "media" ? v.mediaKey : undefined) });
      base.schemeId = v.schemeId ?? "dark";
      base.overlayOpacity = v.overlayOpacity ?? this.#readableOverlay(base.schemeId);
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

  /** Overlay colour + strength: for the Image background, and for a Hero's own photo or video. */
  #overlayFields(v: BackgroundStyleValue, forMedia: boolean) {
    const opacity = v.overlayOpacity ?? (forMedia ? 0.6 : 0);
    const tint = schemeById(this.#schemes(), v.schemeId)?.background ?? "#000000";
    return html`
      ${this.#schemeSwatches(
        forMedia ? "Overlay colour, and the text colours on top" : "Overlay colour",
        v.schemeId,
        (id) => this.#commit({ ...v, schemeId: id ?? undefined }),
        forMedia ? { label: "None", detail: "No tint" } : { label: "Black", detail: "Default", background: "#000000", foreground: "#ffffff" },
      )}
      ${stopSlider({
        label: "Overlay strength",
        help: forMedia ? "Dims the image so text stays readable." : "Dims the photo or video behind the text.",
        value: opacity,
        min: 0,
        max: 0.95,
        step: 0.05,
        stops: OVERLAY_STOPS,
        format: overlayText,
        onInput: (value) => this.#commit({ ...v, overlayOpacity: value }),
        preview: html`<span class="bg-overlay-preview" style=${`--tint:${tint};--alpha:${opacity}`}><b>Aa</b></span>`,
      })}
      ${this.#readability(v, opacity)}
    `;
  }

  /** The weakest overlay (60% or more) that keeps the scheme's text readable on any photo. */
  #readableOverlay(schemeId: string | undefined): number {
    const scheme = schemeById(this.#schemes(), schemeId);
    if (!scheme) return 0.6;
    const needed = imageReadability(scheme.foreground, scheme.background, 0, contrastRatio).needed;
    return Math.max(0.6, needed ?? 0.6);
  }

  /**
   * 0.105: whether the text stays readable on any photo through this overlay, and the one click that makes it so.
   * The text takes the overlay scheme's colour (light text when no scheme is set), so changing the overlay colour
   * also changes the text: the check says which.
   */
  #readability(v: BackgroundStyleValue, opacity: number) {
    const scheme = schemeById(this.#schemes(), v.schemeId);
    const text = scheme?.foreground ?? "#f8fafc";
    const check = imageReadability(text, scheme?.background ?? "#000000", opacity, contrastRatio);
    if (check.pass) {
      return html`<p class="sk-help" role="status">
        Text reads well on any photo: ${check.ratio}:1 with ${scheme ? `the ${scheme.name} overlay's text colour` : "light text"}.
      </p>`;
    }

    if (check.needed === undefined) {
      return html`<p class="sk-warning" role="status">
        The ${scheme ? `${scheme.name} overlay's` : ""} text colour is too close to the overlay colour to read on a bright
        or busy photo. Pick a darker or lighter overlay colour.
      </p>`;
    }

    return html`<p class="sk-warning" role="status">
      On the brightest part of a photo the text drops to ${check.ratio}:1, below the 4.5:1 that reads comfortably.
      <uui-button look="secondary" compact ?disabled=${this.readonly}
        label=${`Raise the overlay to ${overlayText(check.needed)}`}
        @click=${() => this.#commit({ ...v, overlayOpacity: check.needed })}></uui-button>
    </p>`;
  }

  #schemes(): DesignScheme[] {
    return this._palette?.schemes ?? [];
  }

  /** The theme's colour schemes as swatches (a surface with its text colour), with their contrast. */
  #schemeSwatches(label: string, selected: string | undefined, onPick: (id: string | null) => void, inherit?: { label: string; detail: string; background?: string; foreground?: string }, help?: string, compact = false) {
    const schemes = this.#schemes();
    if (schemes.length === 0) return html`<p class="sk-help">Loading the theme's colour schemes…</p>`;
    return swatchPicker({
      label,
      help,
      value: selected ?? null,
      inherit,
      groups: [{
        // Compact: colour dots (gradient ends), else surfaces with their text and contrast.
        kind: compact ? "colour" : "scheme",
        swatches: schemes.map((s) => {
          const text = s.checks.find((c) => c.pair === "text");
          return { value: s.id, label: s.name, background: s.background, foreground: s.foreground, badge: text && !compact ? contrastLabel(text.ratio, text.required) : undefined };
        }),
      }],
      onChange: onPick,
    });
  }

  #media(label: string, key: string | undefined, onChange: (key: string | undefined) => void, help: string) {
    return html`<div class="sk-field">
      <span class="sk-label">${label}</span>
      <umb-input-media max="1" .selection=${key ? [key] : []}
        @change=${(e: Event) => onChange(((e.target as UmbInputMediaElement).selection ?? [])[0] || undefined)}></umb-input-media>
      <span class="sk-help">${help}</span>
    </div>`;
  }

  /** Small picture of each kind of background, in the theme's colours when they are known. */
  #kindVisual(kind: BackgroundKind) {
    const schemes = this.#schemes();
    const brand = schemeById(schemes, "brand") ?? schemes[0];
    const dark = schemeById(schemes, "dark") ?? schemes[schemes.length - 1];
    const bg = brand?.background ?? "#2563eb";
    const fg = brand?.foreground ?? "#ffffff";
    switch (kind) {
      case "scheme": return html`<span class="bgk" style=${`background:${bg};color:${fg}`}><i></i><i></i></span>`;
      case "gradient": return html`<span class="bgk" style=${`background:linear-gradient(135deg,${bg},${dark?.background ?? "#0f172a"});color:${fg}`}><i></i><i></i></span>`;
      case "media": return html`<span class="bgk bgk--photo"><i></i><i></i></span>`;
      case "video": return html`<span class="bgk bgk--photo bgk--video"><i></i><i></i></span>`;
      case "transparent": return html`<span class="bgk bgk--clear"><i></i><i></i></span>`;
      case "custom": return html`<span class="bgk bgk--custom" style=${`background:${this._value.customColor ?? "#e11d48"}`}><i></i><i></i></span>`;
      default: return html`<span class="bgk bgk--theme"><i></i><i></i></span>`;
    }
  }

  override render() {
    const v = this._value;
    const kind = (v.kind ?? "inherit") as BackgroundKind;
    const scheme = schemeById(this.#schemes(), v.schemeId ?? (kind === "gradient" ? v.gradient?.from : undefined));
    const options = (this._card ? [...CARD_BACKGROUND_KINDS] : backgroundKindChoices(kind)).map((k) => ({ ...k, visual: this.#kindVisual(k.value) }));
    if (kind === "semantic") options.push({ value: "semantic" as never, label: "Theme colour", help: "Older setting", visual: this.#kindVisual("scheme") });

    return html`
      <div class="sk-editor">
        <div class="sk-status">
          <span class="sk-badge">${backgroundSummary(v, this.#schemes())}</span>
          ${kind === "inherit" ? nothing : html`<button type="button" class="sk-btn" ?disabled=${this.readonly} @click=${() => this.#setKind("inherit")}>${this._card ? "Remove" : "Reset to theme"}</button>`}
        </div>

        <fieldset class="bg-group" ?disabled=${this.readonly}>
          ${optionGrid({
            label: this._card ? "Card background" : "Background",
            hideLabel: true,
            value: kind === "inherit" ? null : kind,
            options,
            inherit: {
              label: this._card ? "None" : "Theme",
              detail: this._card ? "The panel chosen in Design & Motion" : inheritDetail(this._contentTypeKey),
              visual: this.#kindVisual("inherit"),
            },
            layout: "tiles",
            onChange: (value) => this.#setKind((value ?? "inherit") as BackgroundKind),
          })}
          <span class="sk-help">
            ${this._card
              ? "Text, links and buttons follow this background. Background and Section style show around the card."
              : ["scheme", "gradient", "transparent", "custom", "semantic"].includes(kind)
              ? "This block uses an older colour background, which still works. A Section style with colours of its own (Settings › Section style) now replaces it on the website; choose Theme here to remove it."
              : "Colours come from Settings › Section style. Add a photo or a video behind the text here."}
          </span>

          ${kind === "scheme"
            ? this.#schemeSwatches("Colour scheme", v.schemeId, (id) => this.#commit({ ...v, schemeId: id ?? "soft" }), undefined, "Text, links and borders follow the scheme, so they stay readable.")
            : nothing}

          ${kind === "gradient" ? this.#gradient(v) : nothing}

          ${kind === "media"
            ? html`<div class="sk-row">
                  ${this.#media("Image", v.mediaKey, (key) => this.#commit({ ...v, mediaKey: key }), "Large landscape photos work best.")}
                  ${this.#media("Phone image (optional)", v.mobileMediaKey, (key) => this.#commit({ ...v, mobileMediaKey: key }), "A portrait crop for phones.")}
                </div>
                <div class="sk-row">
                  <div class="sk-field">
                    <span class="sk-label">Fit</span>
                    ${segmented("Fit", v.fit ?? "cover", (["cover", "contain", "auto"] as const).map((fit) => ({ value: fit, label: fitLabel(fit) })), (fit) => this.#commit({ ...v, fit, repeat: fit === "cover" ? undefined : v.repeat }))}
                    ${(v.fit ?? "cover") === "cover"
                      ? nothing
                      : html`<span class="sk-label">Repeat</span>
                          ${segmented("Repeat", v.repeat ?? "no-repeat", BACKGROUND_REPEATS.map((r) => ({ value: r.value, label: r.label })), (repeat) => this.#commit({ ...v, repeat: repeat === "no-repeat" ? undefined : (repeat as BackgroundStyleValue["repeat"]) }))}
                          <span class="sk-help">Tile a pattern or a small picture. A photo that fills the area never repeats.</span>`}
                  </div>
                  <div class="sk-field">
                    <span class="sk-label" id="sk-bg-anchor">Image focus</span>
                    <div class="sk-pad" role="group" aria-labelledby="sk-bg-anchor">
                      ${PLACEMENT_ANCHORS.map((cell) => {
                        const active = normalizePlacement(v.position) === cell.id;
                        return html`<button type="button" class="sk-pad-cell" ?disabled=${this.readonly}
                          aria-pressed=${active ? "true" : "false"} title=${cell.label} aria-label=${cell.label}
                          @click=${() => this.#commit({ ...v, position: cell.id === "center" ? undefined : cell.id })}></button>`;
                      })}
                    </div>
                    <span class="sk-help">The part of the photo that stays in view when it is cropped.</span>
                  </div>
                </div>
                ${this.#overlayFields(v, true)}`
            : nothing}

          ${kind === "video"
            ? html`<div class="sk-row">
                  ${this.#media("Video", v.mediaKey, (key) => this.#commit({ ...v, mediaKey: key }), "An MP4 or WebM file, muted and looping. Short and small files load fastest.")}
                  ${this.#media("Poster image (optional)", v.posterMediaKey, (key) => this.#commit({ ...v, posterMediaKey: key }), "Shows until the video plays, and for visitors who turn off motion.")}
                </div>
                ${this.#overlayFields(v, true)}`
            : nothing}

          ${kind === "custom"
            ? html`${swatchPicker({
                  label: "Custom colour",
                  value: v.customColor ?? "#2563EB",
                  groups: [],
                  custom: true,
                  onChange: (colour) => this.#commit({ ...v, mode: "custom", kind: "custom", customColor: colour ?? "#2563EB" }),
                })}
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
                <p class="sk-help">This older setting keeps working. For matching text, link and border colours, choose a Section style instead.</p>`
            : nothing}

          ${!this._card && showsContentOverlay(v, this._contentTypeKey)
            ? html`<details class="sk-field sk-details" ?open=${(v.overlayOpacity ?? 0) > 0}>
                  <summary>Overlay on the Hero's photo or video</summary>
                  <span class="sk-help">For a photo or video set in Content › Media. It sits between the media and the text.</span>
                  ${this.#overlayFields(v, false)}
                </details>`
            : nothing}
        </fieldset>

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

  #gradient(v: BackgroundStyleValue) {
    const g = v.gradient ?? {};
    const shape = g.type ?? "linear";
    const radial = shape === "radial";
    const angle = g.angle ?? 135;
    const setGradient = (patch: Partial<NonNullable<BackgroundStyleValue["gradient"]>>) => this.#commit({ ...v, gradient: { ...g, ...patch } });
    return html`
      <div class="sk-field">
        <span class="sk-label">Shape</span>
        ${segmented("Gradient shape", shape, [{ value: "linear", label: "Linear" }, { value: "radial", label: "Radial" }, { value: "conic", label: "Angular" }], (type) => setGradient({ type: type as "linear" | "radial" | "conic" }))}
      </div>
      ${radial
        ? nothing
        : optionGrid({
            label: shape === "conic" ? "Starts at" : "Direction",
            value: GRADIENT_DIRECTIONS.some((d) => d.angle === angle) ? String(angle) : null,
            options: GRADIENT_DIRECTIONS.map((d) => ({ value: String(d.angle), label: d.arrow, ariaLabel: d.label })),
            layout: "pills",
            onChange: (value) => setGradient({ angle: value === null ? 135 : Number(value) }),
          })}
      ${this.#schemeSwatches("From", g.from, (id) => setGradient({ from: id ?? undefined }), undefined, undefined, true)}
      ${this.#schemeSwatches("To", g.to, (id) => setGradient({ to: id ?? undefined }), undefined, undefined, true)}
      ${this.#schemeSwatches("Text colours from", v.schemeId, (id) => this.#commit({ ...v, schemeId: id ?? undefined }), { label: "First colour", detail: "Default" }, "Check the text also reads well where the gradient ends.", true)}
    `;
  }

  #customContrast(colour: string) {
    const dark = contrastRatio("#111111", colour);
    const light = contrastRatio("#FFFFFF", colour);
    const best = Math.max(dark, light);
    return html`<p class=${best >= 4.5 ? "sk-help" : "sk-warning"} role="status">
      The text on this colour is ${dark >= light ? "dark" : "light"} (${contrastLabel(best)}).
      ${best >= 4.5 ? "" : "No text colour reaches 4.5:1 on it: pick a darker or lighter one."}
    </p>`;
  }

  static override styles = [
    editorStyles,
    controlStyles,
    css`
      .bg-group { border: 0; margin: 0; padding: 0; min-width: 0; display: grid; gap: 14px; }
      .bg-group .vc-field { margin-bottom: 0; }
      .bg-group .vc-options--tiles { grid-template-columns: repeat(auto-fill, minmax(92px, 1fr)); gap: 8px; }
      /* Kind tiles: a little section with a heading and a line of text on it. */
      .bgk {
        display: grid; align-content: center; gap: 4px; width: 56px; height: 38px; padding: 0 8px; box-sizing: border-box;
        border-radius: 5px; border: 1px solid color-mix(in srgb, currentColor 18%, transparent); color: var(--uui-color-text);
      }
      .bgk i { display: block; height: 3px; border-radius: 2px; background: currentColor; opacity: .85; }
      .bgk i + i { width: 70%; opacity: .45; }
      .bgk--theme { background: var(--uui-color-surface); border-style: dashed; }
      .bgk--photo { background: linear-gradient(180deg, #7dd3fc 0 45%, #4ade80 45% 100%); color: #fff; position: relative; }
      .bgk--video::after {
        content: "";
        position: absolute;
        left: 50%;
        top: 50%;
        transform: translate(-40%, -50%);
        border-top: 7px solid transparent;
        border-bottom: 7px solid transparent;
        border-left: 11px solid #fff;
        filter: drop-shadow(0 1px 2px rgba(0, 0, 0, 0.4));
      }
      .bgk--clear { background: repeating-conic-gradient(#e5e7eb 0 25%, #fff 0 50%) 0 0 / 10px 10px; }
      .bgk--custom { color: #fff; }
      .bg-overlay-preview {
        display: grid; place-items: center; width: 64px; height: 40px; border-radius: 6px; color: #fff;
        background: linear-gradient(color-mix(in srgb, var(--tint) calc(var(--alpha) * 100%), transparent), color-mix(in srgb, var(--tint) calc(var(--alpha) * 100%), transparent)),
          linear-gradient(180deg, #7dd3fc 0 45%, #4ade80 45% 100%);
      }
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
