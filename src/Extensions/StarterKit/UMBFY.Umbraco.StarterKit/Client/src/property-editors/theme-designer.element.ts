import {
  css,
  html,
  nothing,
  customElement,
  property,
  state,
  query,
  type TemplateResult,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { serverErrorMessage } from "../api/starter-kit.api.js";
import {
  fetchThemeDesignerOptions,
  requestThemePreview,
  type ThemeDesignerContrast,
  type ThemeDesignerOptions,
  type ThemeDesignerPreview,
} from "../api/theme-designer.api.js";
import {
  applyPreset,
  extractPalette,
  FONT_PAIRINGS,
  isLocked,
  normalizeHex,
  previewUrl,
  toRecipe,
  type Panel,
  type ThemeRecipe,
} from "../shared/theme-designer.js";

type Section = "start" | Panel | "locks";
type Device = "desktop" | "tablet" | "mobile";

const DEVICE_WIDTH: Record<Device, number> = { desktop: 1280, tablet: 820, mobile: 390 };
const PANEL_TITLES: Record<Section, string> = {
  start: "Start",
  colors: "Colours",
  fonts: "Fonts",
  type: "Text",
  shape: "Shapes & buttons",
  layout: "Layout & spacing",
  motion: "Motion",
  advanced: "Advanced",
  locks: "Locks",
};

/**
 * Theme Designer: edits a Theme node's design with plain-language, visual choices and shows the
 * result live on the site's own pages. The value is a ThemeRecipe (see shared/theme-designer.ts).
 */
@customElement("umbfy-sk-theme-designer")
export class UmbfySkThemeDesignerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    const recipe = toRecipe(raw);
    this._recipe = recipe;
    // The saved version is the first real value (the editor can be created before the node loads).
    if (!this.#initialised) {
      this._saved = recipe;
      this.#initialised = raw != null && raw !== "";
    }
  }

  public get value(): ThemeRecipe {
    return this._recipe;
  }

  @state() private _recipe: ThemeRecipe = toRecipe(null);
  @state() private _saved: ThemeRecipe = toRecipe(null);
  @state() private _options?: ThemeDesignerOptions;
  @state() private _preview?: ThemeDesignerPreview;
  @state() private _section: Section = "start";
  @state() private _advanced = false;
  @state() private _device: Device = "desktop";
  @state() private _page?: string;
  @state() private _frameSrc?: string;
  @state() private _compare = false;
  @state() private _error?: string;
  @state() private _logoColours: string[] = [];
  @state() private _importText = "";
  @state() private _scale = 1;

  @query("iframe") private _frame?: HTMLIFrameElement;
  @query(".td-stage") private _stage?: HTMLElement;

  #initialised = false;
  #getConfig?: StarterKitAuthConfigProvider;
  #themeKey?: string;
  #timer?: ReturnType<typeof setTimeout>;
  #abort?: AbortController;
  #frameToken?: string;
  #frameLoaded = false;
  #resize?: ResizeObserver;

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      this.#themeKey = workspace?.getUnique() ?? undefined;
    });
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      void this.#load();
    });
  }

  override firstUpdated(): void {
    this.#resize = new ResizeObserver(() => this.#fit());
    if (this._stage) this.#resize.observe(this._stage);
  }

  override disconnectedCallback(): void {
    this.#resize?.disconnect();
    this.#abort?.abort();
    clearTimeout(this.#timer);
    super.disconnectedCallback();
  }

  // ------------------------------------------------------------------ data

  async #load(): Promise<void> {
    if (!this.#getConfig) return;
    try {
      this._options = await fetchThemeDesignerOptions(this.#getConfig, this.#themeKey);
      this._page ??= this._options.sites[0]?.pages[0]?.url;
      this._section = this._recipe.basedOn || this.#initialisedFromStore() ? "colors" : "start";
      await this.#refreshPreview();
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The Theme Designer could not load. Reload the page to try again.";
    }
  }

  #initialisedFromStore(): boolean {
    return JSON.stringify(this._saved) !== JSON.stringify(toRecipe(null));
  }

  #update(mutate: (recipe: ThemeRecipe) => ThemeRecipe): void {
    this._recipe = mutate(structuredClone(this._recipe));
    this.dispatchEvent(new UmbChangeEvent());
    this._compare = false;
    this.#schedulePreview();
  }

  #schedulePreview(delay = 180): void {
    clearTimeout(this.#timer);
    this.#timer = setTimeout(() => void this.#refreshPreview(), delay);
  }

  async #refreshPreview(): Promise<void> {
    if (!this.#getConfig) return;
    this.#abort?.abort();
    this.#abort = new AbortController();
    const recipe = this._compare ? this._saved : this._recipe;
    try {
      const preview = await requestThemePreview(this.#getConfig, recipe, this.#themeKey, this._preview?.token, this.#abort.signal);
      this._error = undefined;
      if (!this._compare) this._preview = preview;
      this.#show(preview);
    } catch (error) {
      if ((error as Error)?.name === "AbortError") return;
      this._error = serverErrorMessage(error) ?? "The preview could not be updated.";
    }
  }

  /** Same page and token: swap the CSS in place (instant). Otherwise (re)load the page with the token. */
  #show(preview: ThemeDesignerPreview): void {
    if (!this._page) return;
    const src = previewUrl(this._page, preview.queryKey, preview.token);
    if (this.#frameLoaded && this.#frameToken === preview.token && this._frameSrc === src) {
      this._frame?.contentWindow?.postMessage({ type: "umbfy-theme-preview", css: preview.css, fontsHref: preview.fontsHref ?? null }, "*");
      return;
    }

    this.#frameToken = preview.token;
    this.#frameLoaded = false;
    this._frameSrc = src;
  }

  #onFrameLoad(): void {
    this.#frameLoaded = true;
    // The page was rendered with the latest design already; re-send in case it changed during loading.
    if (this._preview && !this._compare) this.#show(this._preview);
  }

  #fit(): void {
    const width = this._stage?.clientWidth ?? 0;
    const target = DEVICE_WIDTH[this._device];
    this._scale = width > 0 ? Math.min(1, (width - 24) / target) : 1;
  }

  #setDevice(device: Device): void {
    this._device = device;
    this.#fit();
  }

  #setPage(url: string): void {
    this._page = url;
    if (this._preview) this.#show(this._preview);
  }

  #toggleCompare(): void {
    this._compare = !this._compare;
    void this.#refreshPreview();
  }

  async #coloursFromLogo(url: string): Promise<void> {
    try {
      const image = new Image();
      image.crossOrigin = "anonymous";
      image.src = url;
      await image.decode();
      const canvas = document.createElement("canvas");
      canvas.width = 96;
      canvas.height = 96;
      const ctx = canvas.getContext("2d");
      if (!ctx) return;
      ctx.drawImage(image, 0, 0, 96, 96);
      this._logoColours = extractPalette(ctx.getImageData(0, 0, 96, 96).data);
      if (this._logoColours.length === 0) this._error = "No brand colours found in that logo (it may be black and white).";
    } catch {
      this._error = "That logo could not be read. Pick the colours by hand instead.";
    }
  }

  #fix(check: ThemeDesignerContrast): void {
    if (!check.suggestion || !check.field) return;
    const colour = check.suggestion;
    this.#update((r) => {
      if (check.field === "colors.text") r.colors.text = colour;
      if (check.field === "colors.background") r.colors.background = colour;
      if (check.field === "colors.dark") r.colors.dark = colour;
      if (check.field === "colors.primary") r.colors.primary = colour;
      return r;
    });
  }

  #importJson(): void {
    try {
      const imported = toRecipe(JSON.parse(this._importText));
      this.#update((r) => ({ ...imported, locks: r.locks ?? null }));
      this._importText = "";
    } catch {
      this._error = "That is not a valid theme. Paste the text from \"Copy theme\".";
    }
  }

  // ------------------------------------------------------------------ render

  override render() {
    return html`
      <div class="td">
        <aside class="td-panel">
          <div class="td-head">
          <div class="td-mode" role="group" aria-label="Detail level">
            <button type="button" aria-pressed=${!this._advanced} @click=${() => (this._advanced = false)}>Simple</button>
            <button type="button" aria-pressed=${this._advanced} @click=${() => (this._advanced = true)}>Advanced</button>
          </div>
          <nav class="td-nav" aria-label="Design sections">
            ${this.#sections().map(
              (s) => html`<button type="button" aria-current=${this._section === s ? "true" : "false"} @click=${() => (this._section = s)}>
                ${PANEL_TITLES[s]}${s !== "start" && s !== "locks" && isLocked(this._recipe, s, this._options?.canManageLocks ?? false)
                  ? html`<span class="td-lock" title="Locked by an administrator">🔒</span>`
                  : nothing}
              </button>`,
            )}
          </nav>
          ${this.#contrastSummary()}
          </div>
          <div class="td-section">${this.#renderSection()}</div>
          ${this._error ? html`<p class="td-error" role="alert">${this._error}</p>` : nothing}
        </aside>
        <section class="td-preview" aria-label="Live preview">
          ${this.#toolbar()}
          <div class="td-stage">
            ${this._frameSrc
              ? html`<iframe
                  title="Preview of your website with this theme"
                  src=${this._frameSrc}
                  style="width:${DEVICE_WIDTH[this._device]}px;height:${Math.round(100 / this._scale)}%;transform:scale(${this._scale})"
                  @load=${() => this.#onFrameLoad()}
                ></iframe>`
              : html`<p class="td-help td-empty">${this._options && this._options.sites.length === 0
                  ? "Create a website first: the preview shows your own pages."
                  : "Loading preview…"}</p>`}
          </div>
        </section>
      </div>
    `;
  }

  #sections(): Section[] {
    const sections: Section[] = ["start", "colors", "fonts", "type", "shape", "layout"];
    if (this._advanced) sections.push("advanced");
    if (this._options?.canManageLocks) sections.push("locks");
    return sections;
  }

  #toolbar(): TemplateResult {
    const sites = this._options?.sites ?? [];
    return html`
      <div class="td-toolbar">
        <label class="td-page">
          <span class="td-visually-hidden">Page</span>
          <select @change=${(e: Event) => this.#setPage((e.target as HTMLSelectElement).value)}>
            ${sites.map(
              (site) => html`<optgroup label=${site.name}>
                ${site.pages.map((p) => html`<option value=${p.url} ?selected=${p.url === this._page}>${p.name}</option>`)}
              </optgroup>`,
            )}
          </select>
        </label>
        <div class="td-devices" role="group" aria-label="Screen size">
          ${(["desktop", "tablet", "mobile"] as Device[]).map(
            (d) => html`<button type="button" aria-pressed=${this._device === d} @click=${() => this.#setDevice(d)}>
              ${d === "desktop" ? "Desktop" : d === "tablet" ? "Tablet" : "Phone"}
            </button>`,
          )}
        </div>
        <button type="button" class="td-compare" aria-pressed=${this._compare} @click=${() => this.#toggleCompare()}
          title="Show the last saved version of this theme">
          ${this._compare ? "Showing saved version" : "Compare with saved"}
        </button>
        ${this._frameSrc ? html`<a class="td-open" href=${this._frameSrc} target="_blank" rel="noopener">Open ↗</a>` : nothing}
      </div>
    `;
  }

  #contrastSummary(): TemplateResult | typeof nothing {
    const checks = this._preview?.contrast ?? [];
    if (checks.length === 0) return nothing;
    const failing = checks.filter((c) => !c.passes);
    return failing.length === 0
      ? html`<p class="td-ok" role="status">✓ All text is easy to read (WCAG AA)</p>`
      : html`<button type="button" class="td-warn" @click=${() => (this._section = "colors")}>
          ${failing.some((c) => c.blocking) ? "⚠ Some text is hard to read: fix before publishing" : `⚠ ${failing.length} readability tip${failing.length > 1 ? "s" : ""}`}
        </button>`;
  }

  #renderSection(): TemplateResult {
    const locked = (panel: Panel) => isLocked(this._recipe, panel, this._options?.canManageLocks ?? false);
    const lockedNote = html`<p class="td-locked" role="note">🔒 An administrator locked this part of the theme.</p>`;
    switch (this._section) {
      case "start":
        return this.#startSection();
      case "locks":
        return this.#locksSection();
      default: {
        const panel = this._section;
        const body =
          panel === "colors" ? this.#colorsSection()
          : panel === "fonts" ? this.#fontsSection()
          : panel === "type" ? this.#typeSection()
          : panel === "shape" ? this.#shapeSection()
          : panel === "layout" ? this.#layoutSection()
          : this.#advancedSection();
        return html`${locked(panel) ? lockedNote : nothing}<fieldset ?disabled=${locked(panel)}>${body}</fieldset>`;
      }
    }
  }

  // ------------------------------------------------------------------ sections

  #startSection(): TemplateResult {
    const logos = (this._options?.sites ?? []).filter((s) => s.logoUrl);
    return html`
      <h3>Start from a look</h3>
      <p class="td-help">Pick a starting point, then make it yours. You can change everything afterwards.</p>
      <div class="td-presets">
        ${(this._options?.presets ?? []).map(
          (p) => html`<button type="button" class="td-preset" aria-pressed=${this._recipe.basedOn === p.id}
              @click=${() => this.#update((r) => applyPreset(r, p.recipe, p.id))}>
            <span class="td-swatches" aria-hidden="true">
              ${[p.recipe.colors.primary, p.recipe.colors.accent ?? p.recipe.colors.secondary, p.recipe.colors.dark]
                .filter(Boolean)
                .map((c) => html`<span style="background:${c}"></span>`)}
            </span>
            <strong>${p.name}</strong>
            <span class="td-help">${p.description}</span>
          </button>`,
        )}
      </div>
      ${logos.length
        ? html`<h3>Or start from your logo</h3>
            <p class="td-help">We pick the brand colours out of a logo you already use.</p>
            <div class="td-row">
              ${logos.map((s) => html`<button type="button" class="td-logo" @click=${() => this.#coloursFromLogo(s.logoUrl!)}>
                <img src=${s.logoUrl!} alt="" /> ${s.name}
              </button>`)}
            </div>
            ${this.#logoColours()}`
        : nothing}
    `;
  }

  #logoColours(): TemplateResult | typeof nothing {
    if (this._logoColours.length === 0) return nothing;
    return html`<div class="td-logo-colours">
      ${this._logoColours.map(
        (c) => html`<div class="td-chip">
          <span class="td-dot" style="background:${c}"></span><code>${c}</code>
          <button type="button" @click=${() => this.#update((r) => ({ ...r, colors: { ...r.colors, primary: c } }))}>Main</button>
          <button type="button" @click=${() => this.#update((r) => ({ ...r, colors: { ...r.colors, accent: c } }))}>Accent</button>
        </div>`,
      )}
    </div>`;
  }

  #colorsSection(): TemplateResult {
    const c = this._recipe.colors;
    const backgrounds: Array<[string, string, string]> = [
      ["white", "White", "#FFFFFF"],
      ["warm", "Warm", "#FFFBF5"],
      ["cool", "Cool", "#F8FAFC"],
      ["tinted", "Tinted", `color-mix(in srgb, ${c.primary} 6%, white)`],
    ];
    const custom = c.background.startsWith("#");
    return html`
      <h3>Colours</h3>
      ${this.#colour("Main colour", "Buttons, links and highlights.", c.primary, (v) => this.#setColour("primary", v ?? "#2563EB"), false)}
      ${this.#colour("Second colour", "Optional. Leave on Auto to derive it from the main colour.", c.secondary, (v) => this.#setColour("secondary", v))}
      ${this.#colour("Accent", "Optional. Small highlights such as eyebrows and icons.", c.accent, (v) => this.#setColour("accent", v))}
      <div class="td-field">
        <span class="td-label">Page background</span>
        <div class="td-tiles">
          ${backgrounds.map(
            ([id, label, swatch]) => html`<button type="button" class="td-tile" aria-pressed=${c.background === id}
                @click=${() => this.#setColour("background", id)}>
              <span class="td-tile-swatch" style="background:${swatch}"></span>${label}
            </button>`,
          )}
          <label class="td-tile" aria-pressed=${custom}>
            <input type="color" .value=${custom ? c.background : "#FFFFFF"}
              @change=${(e: Event) => this.#setColour("background", (e.target as HTMLInputElement).value)} />
            Custom
          </label>
        </div>
      </div>
      ${this._advanced
        ? html`
            ${this.#colour("Text", "Leave on Auto: we pick the most readable near-black for your brand.", c.text, (v) => this.#setColour("text", v))}
            ${this.#colour("Dark sections & footer", "Background of dark sections and the footer.", c.dark, (v) => this.#setColour("dark", v))}`
        : nothing}
      <div class="td-field">
        <span class="td-label">Dark mode</span>
        <div class="td-segment" role="group">
          <button type="button" aria-pressed=${this._recipe.darkMode === "off"} @click=${() => this.#update((r) => ({ ...r, darkMode: "off" }))}>Always light</button>
          <button type="button" aria-pressed=${this._recipe.darkMode === "auto"} @click=${() => this.#update((r) => ({ ...r, darkMode: "auto" }))}>Follow visitor's device</button>
        </div>
      </div>
      ${this.#contrastList()}
    `;
  }

  #contrastList(): TemplateResult | typeof nothing {
    const checks = this._preview?.contrast ?? [];
    if (checks.length === 0) return nothing;
    return html`<h3>Readability</h3>
      <ul class="td-checks">
        ${checks.map(
          (check) => html`<li class=${check.passes ? "pass" : check.blocking ? "fail" : "warn"}>
            <span class="td-sample" style="color:${check.foreground};background:${check.background}">Aa</span>
            <span>
              ${check.label}
              <span class="td-help">${check.ratio.toFixed(1)}:1 · needs ${check.required}:1</span>
            </span>
            ${!check.passes && check.suggestion && check.field
              ? html`<button type="button" @click=${() => this.#fix(check)}>Fix</button>`
              : html`<span aria-label=${check.passes ? "passes" : "warning"}>${check.passes ? "✓" : "!"}</span>`}
          </li>`,
        )}
      </ul>`;
  }

  #setColour(key: keyof ThemeRecipe["colors"], value: string | null): void {
    this.#update((r) => ({ ...r, colors: { ...r.colors, [key]: value } }));
  }

  #colour(label: string, help: string, value: string | null | undefined, set: (v: string | null) => void, optional = true): TemplateResult {
    const hex = normalizeHex(value);
    return html`<div class="td-field">
      <span class="td-label">${label}</span>
      <span class="td-help">${help}</span>
      <div class="td-colour">
        <input type="color" aria-label=${label} .value=${hex ?? "#888888"} @input=${(e: Event) => set((e.target as HTMLInputElement).value.toUpperCase())} />
        <input type="text" class="td-hex" aria-label=${`${label} (hex)`} placeholder=${optional ? "Auto" : "#2563EB"} .value=${hex ?? ""}
          @change=${(e: Event) => {
            const next = normalizeHex((e.target as HTMLInputElement).value);
            if (next || optional) set(next);
          }} />
        ${optional && hex ? html`<button type="button" class="td-link" @click=${() => set(null)}>Auto</button>` : nothing}
      </div>
    </div>`;
  }

  #fontsSection(): TemplateResult {
    const f = this._recipe.fonts;
    return html`
      <h3>Fonts</h3>
      <p class="td-help">Quick pairings that work well together:</p>
      <div class="td-row">
        ${FONT_PAIRINGS.map((p) => html`<button type="button" class="td-pill"
          aria-pressed=${f.heading.id === p.heading && f.body.id === p.body}
          @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, heading: { id: p.heading }, body: { id: p.body } } }))}>${p.name}</button>`)}
      </div>
      ${this.#fontSelect("Headings", "heading")} ${this.#fontSelect("Body text", "body")}
      <div class="td-field">
        <span class="td-label">Google Fonts</span>
        <div class="td-segment" role="group">
          <button type="button" aria-pressed=${f.hosting === "google"} @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, hosting: "google" } }))}>Load from Google</button>
          <button type="button" aria-pressed=${f.hosting === "self"} @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, hosting: "self" } }))}>Host on this website</button>
        </div>
        <span class="td-help">"Host on this website" copies the fonts once, so visitors' browsers never contact Google (privacy-friendly, GDPR).</span>
      </div>
    `;
  }

  #fontSelect(label: string, role: "heading" | "body"): TemplateResult {
    const fonts = this._options?.fonts ?? [];
    const current = this._recipe.fonts[role];
    const groups: Array<[string, (font: (typeof fonts)[number]) => boolean]> = [
      ["Fast: already on every device", (x) => x.source === "system"],
      ["Google Fonts: sans-serif", (x) => x.source === "google" && x.category === "sans"],
      ["Google Fonts: serif", (x) => x.source === "google" && x.category === "serif"],
      ["Google Fonts: display", (x) => x.source === "google" && x.category === "display"],
    ];
    return html`<label class="td-field">
      <span class="td-label">${label}</span>
      <select @change=${(e: Event) => {
        const id = (e.target as HTMLSelectElement).value;
        this.#update((r) => ({ ...r, fonts: { ...r.fonts, [role]: { id } } }));
      }}>
        ${current.id === "custom" ? html`<option value="custom" selected>${current.name} (uploaded)</option>` : nothing}
        ${groups.map(([name, filter]) => html`<optgroup label=${name}>
          ${fonts.filter(filter).map((x) => html`<option value=${x.id} ?selected=${x.id === current.id}>${x.name}</option>`)}
        </optgroup>`)}
      </select>
    </label>`;
  }

  #typeSection(): TemplateResult {
    const t = this._recipe.type;
    return html`
      <h3>Text</h3>
      <label class="td-field">
        <span class="td-label">Text size: ${t.baseSize}px</span>
        <input type="range" min="15" max="20" step="1" .value=${String(t.baseSize)}
          @input=${(e: Event) => this.#update((r) => ({ ...r, type: { ...r.type, baseSize: Number((e.target as HTMLInputElement).value) } }))} />
      </label>
      ${this.#choice("Heading sizes", t.scale, [
        ["compact", "Compact", html`<span class="td-aa" style="font-size:18px">Aa</span>`],
        ["balanced", "Balanced", html`<span class="td-aa" style="font-size:24px">Aa</span>`],
        ["dramatic", "Dramatic", html`<span class="td-aa" style="font-size:32px">Aa</span>`],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, scale: v as ThemeRecipe["type"]["scale"] } })))}
      ${this.#choice("Heading weight", String(t.headingWeight), [
        ["400", "Light", html`<span class="td-aa" style="font-weight:400">Aa</span>`],
        ["600", "Medium", html`<span class="td-aa" style="font-weight:600">Aa</span>`],
        ["700", "Bold", html`<span class="td-aa" style="font-weight:700">Aa</span>`],
        ["800", "Heavy", html`<span class="td-aa" style="font-weight:800">Aa</span>`],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, headingWeight: Number(v) } })))}
      ${this.#choice("Line spacing", t.lineHeight, [
        ["tight", "Tight", nothing],
        ["normal", "Normal", nothing],
        ["relaxed", "Relaxed", nothing],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, lineHeight: v as ThemeRecipe["type"]["lineHeight"] } })))}
      <label class="td-check">
        <input type="checkbox" .checked=${t.uppercaseHeadings}
          @change=${(e: Event) => this.#update((r) => ({ ...r, type: { ...r.type, uppercaseHeadings: (e.target as HTMLInputElement).checked } }))} />
        HEADINGS IN CAPITALS
      </label>
    `;
  }

  #shapeSection(): TemplateResult {
    const s = this._recipe.shape;
    const primary = this._recipe.colors.primary;
    const radius: Record<string, string> = { sharp: "0", soft: "6px", rounded: "12px", extra: "20px" };
    const buttonRadius: Record<string, string> = { square: "0", rounded: "8px", pill: "999px" };
    return html`
      <h3>Shapes & buttons</h3>
      ${this.#choice("Corners", s.corners, (["sharp", "soft", "rounded", "extra"] as const).map((v) => [
        v, v === "extra" ? "Extra round" : v[0].toUpperCase() + v.slice(1),
        html`<span class="td-shape" style="border-radius:${radius[v]}"></span>`,
      ]), (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, corners: v as ThemeRecipe["shape"]["corners"] } })))}
      ${this.#choice("Buttons", s.buttons, (["square", "rounded", "pill"] as const).map((v) => [
        v, v[0].toUpperCase() + v.slice(1),
        html`<span class="td-button" style="border-radius:${buttonRadius[v]};background:${primary}"></span>`,
      ]), (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, buttons: v as ThemeRecipe["shape"]["buttons"] } })))}
      ${this.#choice("Button text", s.buttonCase, [
        ["normal", "Normal", nothing],
        ["uppercase", "CAPITALS", nothing],
      ], (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, buttonCase: v as ThemeRecipe["shape"]["buttonCase"] } })))}
      ${this.#choice("Shadows", s.shadows, (["none", "subtle", "strong"] as const).map((v) => [
        v, v[0].toUpperCase() + v.slice(1),
        html`<span class="td-shape" style="box-shadow:${v === "none" ? "none" : v === "subtle" ? "0 4px 10px rgba(0,0,0,.12)" : "0 10px 24px rgba(0,0,0,.25)"}"></span>`,
      ]), (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, shadows: v as ThemeRecipe["shape"]["shadows"] } })))}
    `;
  }

  #layoutSection(): TemplateResult {
    const l = this._recipe.layout;
    return html`
      <h3>Layout</h3>
      ${this.#choice("Content width", l.width, (["narrow", "standard", "wide"] as const).map((v) => [
        v, v[0].toUpperCase() + v.slice(1),
        html`<span class="td-width"><span style="width:${v === "narrow" ? 50 : v === "standard" ? 70 : 90}%"></span></span>`,
      ]), (v) => this.#update((r) => ({ ...r, layout: { ...r.layout, width: v as ThemeRecipe["layout"]["width"] } })))}
      ${this.#choice("Whitespace", l.density, (["compact", "balanced", "airy"] as const).map((v) => [
        v, v[0].toUpperCase() + v.slice(1),
        html`<span class="td-density" style="gap:${v === "compact" ? 2 : v === "balanced" ? 5 : 9}px"><span></span><span></span><span></span></span>`,
      ]), (v) => this.#update((r) => ({ ...r, layout: { ...r.layout, density: v as ThemeRecipe["layout"]["density"] } })))}
    `;
  }

  #advancedSection(): TemplateResult {
    const overrides = Object.entries(this._recipe.overrides ?? {});
    const heading = this._recipe.fonts.heading;
    return html`
      <h3>Your own font</h3>
      <p class="td-help">Upload a .woff2 file to the Media library, then paste its address here (e.g. /media/abc/brand.woff2).</p>
      <div class="td-field">
        <input type="text" placeholder="Font name, e.g. Brand Sans" .value=${heading.id === "custom" ? heading.name ?? "" : ""}
          @change=${(e: Event) => this.#setCustomFont((e.target as HTMLInputElement).value, heading.files?.[0]?.url ?? "")} />
        <input type="text" placeholder="/media/…/font.woff2" .value=${heading.id === "custom" ? heading.files?.[0]?.url ?? "" : ""}
          @change=${(e: Event) => this.#setCustomFont(heading.name ?? "", (e.target as HTMLInputElement).value)} />
        <span class="td-help">Used for headings and body text. Choose a font in Fonts to switch back.</span>
      </div>

      <h3>Individual design tokens</h3>
      <p class="td-help">For developers: exact values that win over the choices above, e.g. color.status.error = #B91C1C.</p>
      <ul class="td-overrides">
        ${overrides.map(([id, val]) => html`<li><code>${id}</code> = <code>${val}</code>
          <button type="button" class="td-link" @click=${() => this.#update((r) => {
            const next = { ...(r.overrides ?? {}) };
            delete next[id];
            return { ...r, overrides: Object.keys(next).length ? next : null };
          })}>Remove</button></li>`)}
      </ul>
      <form class="td-row" @submit=${(e: SubmitEvent) => {
        e.preventDefault();
        const form = e.target as HTMLFormElement;
        const id = (form.elements.namedItem("id") as HTMLInputElement).value.trim();
        const val = (form.elements.namedItem("val") as HTMLInputElement).value.trim();
        if (id && val) this.#update((r) => ({ ...r, overrides: { ...(r.overrides ?? {}), [id]: val } }));
        form.reset();
      }}>
        <input name="id" placeholder="token id" aria-label="Token id" />
        <input name="val" placeholder="value" aria-label="Value" />
        <button type="submit">Add</button>
      </form>

      <h3>Copy or import a theme</h3>
      <p class="td-help">Move a design between websites: copy it here, then import it in another Theme.</p>
      <div class="td-row">
        <button type="button" @click=${() => navigator.clipboard?.writeText(JSON.stringify(this._recipe, null, 2))}>Copy theme</button>
      </div>
      <textarea rows="4" placeholder="Paste a copied theme here" .value=${this._importText}
        @input=${(e: Event) => (this._importText = (e.target as HTMLTextAreaElement).value)}></textarea>
      <button type="button" ?disabled=${!this._importText.trim()} @click=${() => this.#importJson()}>Import</button>
    `;
  }

  #setCustomFont(name: string, url: string): void {
    const clean = name.trim();
    if (!clean) return;
    this.#update((r) => {
      const font = { id: "custom", name: clean, category: "sans", files: url.trim() ? [{ url: url.trim(), weight: 400, style: "normal" as const }] : [] };
      return { ...r, fonts: { ...r.fonts, heading: font, body: font } };
    });
  }

  #locksSection(): TemplateResult {
    const locks = new Set(this._recipe.locks ?? []);
    const panels = (this._options?.lockablePanels ?? []) as Panel[];
    return html`
      <h3>Lock parts of this theme</h3>
      <p class="td-help">Editors who are not administrators can't change locked parts, e.g. keep the brand colours and fonts fixed but let editors adjust the layout.</p>
      ${panels.map((panel) => html`<label class="td-check">
        <input type="checkbox" .checked=${locks.has(panel)} @change=${(e: Event) => {
          const on = (e.target as HTMLInputElement).checked;
          this.#update((r) => {
            const next = new Set(r.locks ?? []);
            if (on) next.add(panel); else next.delete(panel);
            return { ...r, locks: next.size ? [...next] : null };
          });
        }} />
        ${PANEL_TITLES[panel]}
      </label>`)}
    `;
  }

  #choice(
    label: string,
    value: string,
    options: Array<readonly [string, string, TemplateResult | typeof nothing]>,
    set: (value: string) => void,
  ): TemplateResult {
    return html`<div class="td-field">
      <span class="td-label">${label}</span>
      <div class="td-tiles" role="group" aria-label=${label}>
        ${options.map(([v, name, visual]) => html`<button type="button" class="td-tile" aria-pressed=${value === v} @click=${() => set(v)}>
          ${visual}<span>${name}</span>
        </button>`)}
      </div>
    </div>`;
  }

  static override styles = css`
    :host { display: block; font-family: var(--uui-font-family), sans-serif; color: var(--uui-color-text); }
    .td { display: grid; grid-template-columns: minmax(300px, 360px) 1fr; gap: var(--uui-size-space-5); min-height: 720px; height: calc(100vh - 240px); }
    @media (max-width: 1100px) { .td { grid-template-columns: 1fr; height: auto; } .td-preview { height: 640px; } }
    .td-panel { overflow-y: auto; padding-right: var(--uui-size-space-3); display: flex; flex-direction: column; gap: var(--uui-size-space-3); }
    .td-head { position: sticky; top: 0; z-index: 1; display: grid; gap: var(--uui-size-space-3); padding-bottom: var(--uui-size-space-3); background: var(--uui-color-surface); border-bottom: 1px solid var(--uui-color-border); }
    .td-nav { display: flex; flex-wrap: wrap; gap: 4px; }
    .td-nav button, .td-mode button, .td-devices button, .td-segment button, .td-pill, .td-compare {
      font: inherit; padding: 6px 12px; border: 1px solid var(--uui-color-border); border-radius: 999px; background: var(--uui-color-surface); color: inherit; cursor: pointer;
    }
    .td-nav button[aria-current="true"], .td-mode button[aria-pressed="true"], .td-devices button[aria-pressed="true"],
    .td-segment button[aria-pressed="true"], .td-pill[aria-pressed="true"], .td-compare[aria-pressed="true"] {
      background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); border-color: var(--uui-color-selected);
    }
    .td-mode { display: inline-flex; gap: 4px; }
    .td-lock { margin-left: 4px; font-size: 11px; }
    h3 { margin: var(--uui-size-space-4) 0 var(--uui-size-space-2); font-size: 15px; }
    fieldset { border: 0; margin: 0; padding: 0; min-width: 0; }
    fieldset:disabled { opacity: .55; }
    .td-help { color: var(--uui-color-text-alt); font-size: 12px; display: block; }
    .td-field { display: flex; flex-direction: column; gap: 4px; margin-bottom: var(--uui-size-space-4); }
    .td-label { font-weight: 600; }
    .td-row { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; margin-bottom: var(--uui-size-space-3); }
    .td-colour { display: flex; gap: 6px; align-items: center; }
    .td-colour input[type="color"] { width: 44px; height: 36px; padding: 0; border: 1px solid var(--uui-color-border); border-radius: 6px; background: none; cursor: pointer; }
    input[type="text"], select, textarea, form input { font: inherit; padding: 6px 8px; border: 1px solid var(--uui-color-border); border-radius: 6px; background: var(--uui-color-surface); color: inherit; }
    .td-hex { width: 110px; font-family: monospace; }
    select { width: 100%; }
    textarea { width: 100%; box-sizing: border-box; font-family: monospace; font-size: 12px; }
    button { font: inherit; }
    .td-link { background: none; border: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; padding: 0 4px; }
    .td-tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(78px, 1fr)); gap: 6px; }
    .td-tile { display: flex; flex-direction: column; align-items: center; gap: 6px; padding: 10px 6px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); cursor: pointer; font-size: 12px; text-align: center; }
    .td-tile[aria-pressed="true"] { border: 2px solid var(--uui-color-selected); padding: 9px 5px; }
    .td-tile input[type="color"] { width: 28px; height: 28px; border: 0; padding: 0; background: none; }
    .td-tile-swatch { width: 28px; height: 28px; border-radius: 50%; border: 1px solid var(--uui-color-border); }
    .td-shape { width: 34px; height: 26px; background: var(--uui-color-surface-alt); border: 1px solid var(--uui-color-border); display: block; }
    .td-button { width: 46px; height: 16px; display: block; }
    .td-aa { line-height: 1; font-family: Georgia, serif; }
    .td-width { width: 52px; height: 26px; border: 1px solid var(--uui-color-border); border-radius: 4px; display: flex; justify-content: center; align-items: center; }
    .td-width span { display: block; height: 14px; background: var(--uui-color-border-emphasis); border-radius: 2px; }
    .td-density { display: flex; flex-direction: column; width: 40px; }
    .td-density span { display: block; height: 5px; background: var(--uui-color-border-emphasis); border-radius: 2px; }
    .td-presets { display: grid; gap: 8px; }
    .td-preset { display: grid; gap: 4px; text-align: left; padding: 10px 12px; border: 1px solid var(--uui-color-border); border-radius: 10px; background: var(--uui-color-surface); cursor: pointer; }
    .td-preset[aria-pressed="true"] { border: 2px solid var(--uui-color-selected); padding: 9px 11px; }
    .td-swatches { display: flex; gap: 4px; }
    .td-swatches span, .td-dot { width: 18px; height: 18px; border-radius: 50%; display: inline-block; border: 1px solid rgba(0,0,0,.1); }
    .td-logo { display: inline-flex; align-items: center; gap: 6px; padding: 4px 10px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); cursor: pointer; }
    .td-logo img { height: 22px; width: auto; max-width: 60px; }
    .td-logo-colours { display: grid; gap: 6px; }
    .td-chip { display: flex; align-items: center; gap: 6px; }
    .td-chip button { font-size: 12px; padding: 2px 8px; border: 1px solid var(--uui-color-border); border-radius: 999px; background: var(--uui-color-surface); cursor: pointer; }
    .td-check { display: flex; gap: 8px; align-items: center; margin-bottom: 8px; }
    .td-checks { list-style: none; margin: 0; padding: 0; display: grid; gap: 6px; }
    .td-checks li { display: grid; grid-template-columns: 34px 1fr auto; gap: 8px; align-items: center; padding: 6px; border-radius: 8px; border: 1px solid var(--uui-color-border); }
    .td-checks li.fail { border-color: var(--uui-color-danger); background: color-mix(in srgb, var(--uui-color-danger) 8%, transparent); }
    .td-checks li.warn { border-color: var(--uui-color-warning); }
    .td-checks button { padding: 4px 10px; border-radius: 999px; border: 0; background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); cursor: pointer; }
    .td-sample { width: 34px; height: 26px; border-radius: 4px; display: grid; place-items: center; font-weight: 700; border: 1px solid rgba(0,0,0,.08); }
    .td-ok { color: var(--uui-color-positive); margin: 0; font-size: 13px; }
    .td-warn { text-align: left; border: 1px solid var(--uui-color-warning); background: color-mix(in srgb, var(--uui-color-warning) 12%, transparent); border-radius: 8px; padding: 6px 10px; cursor: pointer; }
    .td-locked { padding: 8px 10px; border-radius: 8px; background: var(--uui-color-surface-alt); }
    .td-error { color: var(--uui-color-danger); }
    .td-overrides { margin: 0 0 8px; padding-left: 18px; font-size: 12px; }
    .td-preview { display: flex; flex-direction: column; min-height: 0; border: 1px solid var(--uui-color-border); border-radius: 12px; overflow: hidden; background: var(--uui-color-surface-alt); }
    .td-toolbar { display: flex; flex-wrap: wrap; gap: 8px; align-items: center; padding: 8px; border-bottom: 1px solid var(--uui-color-border); background: var(--uui-color-surface); }
    .td-page { flex: 1 1 200px; }
    .td-devices { display: inline-flex; gap: 4px; }
    .td-open { color: var(--uui-color-interactive); }
    .td-stage { flex: 1; position: relative; overflow: hidden; display: flex; justify-content: center; padding: 12px; min-height: 0; }
    iframe { border: 0; background: #fff; transform-origin: top center; box-shadow: 0 4px 24px rgba(0,0,0,.12); border-radius: 6px; flex: none; }
    .td-empty { align-self: center; }
    .td-visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
  `;
}

export default UmbfySkThemeDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-designer": UmbfySkThemeDesignerElement;
  }
}
