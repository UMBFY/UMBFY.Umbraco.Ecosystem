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
import { requestDraftBlockRender } from "../api/draft-render.api.js";
import {
  applyPreset,
  CORNER_PREVIEW,
  extractPalette,
  FONT_PAIRINGS,
  hasOverrides,
  isLocked,
  MOTION_INTENSITIES,
  motionIntensity,
  motionPreview,
  normalizeHex,
  previewUrl,
  resetSection,
  sectionSummary,
  setMotion,
  setOptional,
  setSpacing,
  SHADOW_PREVIEW,
  toRecipe,
  type DesignerSection,
  type Motion,
  type Panel,
  type RecipeButtonStyle,
  type RecipeScheme,
  type RecipeTextStyle,
  MAX_BUTTON_STYLES,
  MAX_CUSTOM_SCHEMES,
  MAX_TEXT_STYLES,
  idFromName,
  type ResettableSection,
  type Spacing,
  type ThemeRecipe,
} from "../shared/theme-designer.js";
import {
  PREVIEW_DEVICE_WIDTH,
  PREVIEW_MESSAGE,
  clampEditorRatio,
  postToPreview,
  type PreviewDevice,
} from "../shared/preview.js";
import { sampleHeroDraft } from "../shared/visual-draft.js";

type Section = DesignerSection;
type Device = PreviewDevice;
type Option = readonly [string, string, TemplateResult | typeof nothing];
type ColourTab = "brand" | "schemes" | "buttons" | "text";

const DEVICE_WIDTH = PREVIEW_DEVICE_WIDTH;
/** Remember Simple/Advanced across Theme Designer sessions in this browser. */
const ADVANCED_MODE_KEY = "umbfy.themeDesigner.advanced";
/** Config panel width as a fraction of the designer (mirrors Visual Editor prefs key family). */
const CONFIG_RATIO_KEY = "umbfy.themeDesigner.configRatio";
const PANEL_TITLES: Record<Section, string> = {
  start: "Overview",
  colors: "Colours",
  fonts: "Fonts",
  type: "Typography",
  spacing: "Spacing",
  shape: "Components",
  layout: "Layout",
  motion: "Effects",
  advanced: "Advanced",
  locks: "Locks",
};

/** Lock names: spacing is part of the layout lock (it refines layout). */
const LOCK_TITLES: Record<Panel, string> = {
  colors: "Colours",
  fonts: "Fonts",
  type: "Text",
  shape: "Borders & shapes",
  layout: "Layout & spacing",
  motion: "Motion",
  advanced: "Advanced",
};

const HINTS: Record<Section, string> = {
  start: "Presets and logo colours",
  colors: "Brand colours, background, readability",
  fonts: "Heading and body fonts",
  type: "Sizes, weights and spacing of text",
  spacing: "Whitespace around and inside sections",
  shape: "Corners, buttons and shadows",
  layout: "Page and section widths",
  motion: "Transitions and hover effects",
  advanced: "Own font, tokens, copy & import",
  locks: "What editors may change",
};

const RESETTABLE: Partial<Record<Section, ResettableSection>> = { type: "type", spacing: "spacing", shape: "shape", layout: "layout", motion: "motion" };

/** The lock that protects a designer section. */
const lockOf = (section: Exclude<Section, "start" | "locks">): Panel => (section === "spacing" ? "layout" : section);

const title = (v: string) => v[0].toUpperCase() + v.slice(1).replace("-", " ");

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
  /** Active category in the compact nav (one pane at a time). */
  @state() private _section: Section = "start";
  @state() private _advanced = (() => {
    try {
      return globalThis.localStorage?.getItem(ADVANCED_MODE_KEY) === "1";
    } catch {
      return false;
    }
  })();
  @state() private _colourTab: ColourTab = "brand";
  @state() private _device: Device = "desktop";
  @state() private _page?: string;
  @state() private _frameSrc?: string;
  /** srcdoc Visual Draft Canvas when no published page is available. */
  @state() private _documentHtml?: string;
  @state() private _compare = false;
  @state() private _error?: string;
  @state() private _previewStatus: "idle" | "loading" | "ready" | "empty" | "error" = "idle";
  @state() private _logoColours: string[] = [];
  @state() private _importText = "";
  @state() private _scale = 1;
  @state() private _configRatio = (() => {
    try {
      const raw = globalThis.localStorage?.getItem(CONFIG_RATIO_KEY);
      const n = raw ? Number.parseFloat(raw) : Number.NaN;
      return Number.isFinite(n) ? clampEditorRatio(Math.min(0.48, Math.max(0.28, n))) : 0.38;
    } catch {
      return 0.38;
    }
  })();

  @query("iframe") private _frame?: HTMLIFrameElement;
  @query(".td-stage") private _stage?: HTMLElement;
  @query(".td") private _shell?: HTMLElement;

  #initialised = false;
  #getConfig?: StarterKitAuthConfigProvider;
  #themeKey?: string;
  #timer?: ReturnType<typeof setTimeout>;
  #abort?: AbortController;
  #frameToken?: string;
  #frameLoaded = false;
  /** True when the preview iframe is the draft-render srcdoc canvas (not a live page). */
  #canvasMode = false;
  #canvasRevision = 0;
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
    this._previewStatus = "loading";
    const recipe = this._compare ? this._saved : this._recipe;
    try {
      const preview = await requestThemePreview(this.#getConfig, recipe, this.#themeKey, this._preview?.token, this.#abort.signal);
      this._error = undefined;
      if (!this._compare) this._preview = preview;
      if (this._page) {
        this.#showPage(preview);
      } else {
        await this.#showDraftCanvas(preview);
      }
    } catch (error) {
      if ((error as Error)?.name === "AbortError") return;
      this._previewStatus = "error";
      this._error = serverErrorMessage(error) ?? "The preview could not be updated.";
    }
  }

  /** Same page and token: swap the CSS in place (instant). Otherwise (re)load the page with the token. */
  #showPage(preview: ThemeDesignerPreview): void {
    this.#canvasMode = false;
    this._documentHtml = undefined;
    const src = previewUrl(this._page!, preview.queryKey, preview.token);
    if (this.#frameLoaded && this.#frameToken === preview.token && this._frameSrc === src) {
      postToPreview(this._frame, {
        type: PREVIEW_MESSAGE.themeCss,
        css: preview.css,
        fontsHref: preview.fontsHref ?? null,
      });
      this._previewStatus = "ready";
      return;
    }

    this.#frameToken = preview.token;
    this.#frameLoaded = false;
    this._previewStatus = "loading";
    this._frameSrc = src;
  }

  /**
   * No site page available — render a sample Hero via the shared draft-render endpoint
   * with the unsaved theme CSS injected (same foundation as the Visual Block Editor).
   */
  async #showDraftCanvas(preview: ThemeDesignerPreview): Promise<void> {
    if (!this.#getConfig) return;
    this.#canvasMode = true;
    this._frameSrc = undefined;
    // Instant CSS swap when the canvas document is already loaded.
    if (this.#frameLoaded && this._documentHtml) {
      postToPreview(this._frame, {
        type: PREVIEW_MESSAGE.themeCss,
        css: preview.css,
        fontsHref: preview.fontsHref ?? null,
      });
      this._previewStatus = "ready";
      return;
    }

    const revision = ++this.#canvasRevision;
    const sample = sampleHeroDraft();
    try {
      const result = await requestDraftBlockRender(
        this.#getConfig,
        {
          contentTypeAlias: "umbfyHero",
          content: sample.content,
          settings: sample.settings,
          blockKey: "theme-designer-sample",
          themeCss: preview.css,
          revision,
        },
        this.#abort?.signal,
      );
      if (revision !== this.#canvasRevision) return;
      if (result.error && !result.documentHtml) {
        this._previewStatus = "error";
        this._error = result.error;
        return;
      }
      this.#frameLoaded = false;
      this._documentHtml = result.documentHtml;
      this._previewStatus = "ready";
    } catch (error) {
      if ((error as Error)?.name === "AbortError") return;
      this._previewStatus = "error";
      this._error = serverErrorMessage(error) ?? "The draft canvas could not be rendered.";
    }
  }

  #onFrameLoad(): void {
    this.#frameLoaded = true;
    this._previewStatus = "ready";
    // Re-send latest CSS in case it changed while the frame was loading.
    if (this._preview && !this._compare) {
      postToPreview(this._frame, {
        type: PREVIEW_MESSAGE.themeCss,
        css: this._preview.css,
        fontsHref: this._preview.fontsHref ?? null,
      });
    }
  }

  #onConfigDividerDown(event: PointerEvent): void {
    const shell = this._shell;
    if (!shell) return;
    event.preventDefault();
    const startX = event.clientX;
    const start = this._configRatio;
    const width = shell.clientWidth || 1;
    const move = (e: PointerEvent) => {
      const next = Math.min(0.48, Math.max(0.28, start + (e.clientX - startX) / width));
      this._configRatio = next;
      try {
        globalThis.localStorage?.setItem(CONFIG_RATIO_KEY, String(next));
      } catch {
        /* ignore */
      }
    };
    const up = () => {
      window.removeEventListener("pointermove", move);
      window.removeEventListener("pointerup", up);
    };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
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
    this._page = url || undefined;
    this.#canvasMode = !this._page;
    this._documentHtml = undefined;
    this.#frameLoaded = false;
    void this.#refreshPreview();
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
    const configPct = Math.round(this._configRatio * 100);
    const previewPct = 100 - configPct;
    const active = this._section;
    const canManage = this._options?.canManageLocks ?? false;
    const resettable = RESETTABLE[active];
    const changed = resettable ? hasOverrides(this._recipe, resettable) : false;
    const preset = this._options?.presets.find((p) => p.id === this._recipe.basedOn)?.name;
    const fontName = (id: string) => this._options?.fonts.find((f) => f.id === id)?.name ?? id.replace(/^[a-z]+:/, "");

    return html`
      <div class="td" style="--td-config:${configPct}%;--td-preview:${previewPct}%">
        <aside class="td-panel" aria-label="Theme configuration">
          <div class="td-head">
            <div class="td-head-row">
              <strong class="td-title">Theme Designer</strong>
              <div class="td-mode" role="group" aria-label="Detail level">
                <button type="button" aria-pressed=${!this._advanced} @click=${() => this.#setAdvanced(false)}>Simple</button>
                <button type="button" aria-pressed=${this._advanced} @click=${() => this.#setAdvanced(true)}>Advanced</button>
              </div>
            </div>
            ${this.#contrastSummary()}
          </div>
          ${this._error ? html`<p class="td-error" role="alert">${this._error}</p>` : nothing}
          <div class="td-config">
            <nav class="td-nav" aria-label="Theme categories">
              ${this.#sections().map((s) => {
                const itemLocked = s !== "start" && s !== "locks" && isLocked(this._recipe, lockOf(s), canManage);
                const itemChanged = RESETTABLE[s] ? hasOverrides(this._recipe, RESETTABLE[s]!) : false;
                return html`<button
                  type="button"
                  class="td-nav-item"
                  aria-current=${active === s ? "page" : "false"}
                  @click=${() => this.#selectSection(s)}
                >
                  ${s === "colors"
                    ? html`<span class="td-nav-swatches" aria-hidden="true">${[this._recipe.colors.primary, this._recipe.colors.secondary, this._recipe.colors.accent]
                        .filter((c): c is string => !!c)
                        .map((c) => html`<span style="background:${c}"></span>`)}</span>`
                    : nothing}
                  <span class="td-nav-text">
                    <span class="td-nav-title">${PANEL_TITLES[s]}${itemLocked ? html`<span class="td-lock" title="Locked by an administrator">🔒</span>` : nothing}</span>
                    <span class="td-nav-summary">${sectionSummary(this._recipe, s, fontName, preset)}</span>
                  </span>
                  ${itemChanged ? html`<span class="td-nav-changed" title="Changed from the defaults">•</span>` : nothing}
                </button>`;
              })}
            </nav>
            <div class="td-pane" role="region" aria-label=${PANEL_TITLES[active]}>
              <div class="td-pane-head">
                <div>
                  <h3 class="td-pane-title">${PANEL_TITLES[active]}</h3>
                  <p class="td-help">${HINTS[active]}</p>
                </div>
                ${resettable && changed
                  ? html`<button type="button" class="td-link" @click=${() => this.#update((r) => resetSection(r, resettable))}>Reset to defaults</button>`
                  : nothing}
              </div>
              <div class="td-pane-body">${this.#renderSection(active)}</div>
            </div>
          </div>
        </aside>
        <div
          class="td-divider"
          role="separator"
          aria-orientation="vertical"
          aria-label="Resize theme configuration"
          @pointerdown=${(e: PointerEvent) => this.#onConfigDividerDown(e)}
        ></div>
        <section class="td-preview" aria-label="Live website preview">
          ${this.#toolbar()}
          <div class="td-stage">
            ${this.#previewBody()}
          </div>
          <p class="td-preview-status" role="status">${this.#previewStatusLabel()}</p>
        </section>
      </div>
    `;
  }

  #selectSection(s: Section): void {
    this._section = s;
  }

  #previewStatusLabel(): string {
    switch (this._previewStatus) {
      case "loading":
        return this._compare ? "Loading saved theme…" : "Updating preview…";
      case "ready":
        if (this._compare) return "Showing last saved theme";
        return this.#canvasMode || this._documentHtml
          ? "Draft canvas ready (unsaved theme CSS)"
          : "Live preview ready";
      case "empty":
        return "No page to preview";
      case "error":
        return "Preview failed";
      default:
        return "";
    }
  }

  #previewBody(): TemplateResult {
    if (this._frameSrc) {
      return html`<iframe
        title="Preview of your website with this theme"
        src=${this._frameSrc}
        style="width:${DEVICE_WIDTH[this._device]}px;height:${Math.round(100 / this._scale)}%;transform:scale(${this._scale})"
        @load=${() => this.#onFrameLoad()}
      ></iframe>`;
    }
    if (this._documentHtml) {
      return html`<iframe
        title="Theme draft canvas"
        .srcdoc=${this._documentHtml}
        style="width:${DEVICE_WIDTH[this._device]}px;height:${Math.round(100 / this._scale)}%;transform:scale(${this._scale})"
        @load=${() => this.#onFrameLoad()}
      ></iframe>`;
    }
    if (this._previewStatus === "error") {
      return html`<div class="td-empty-state" role="alert">
        <strong>Preview unavailable</strong>
        <p class="td-help">${this._error ?? "Check that the selected page URL is reachable from the backoffice (same host / HTTPS)."}</p>
        <button type="button" class="td-pill" @click=${() => void this.#refreshPreview()}>Try again</button>
      </div>`;
    }
    return html`<div class="td-empty-state" role="status">
      <strong>Loading preview…</strong>
      <p class="td-help">${this._page ? "Compiling theme CSS for the selected page." : "Building draft canvas with unsaved theme CSS…"}</p>
    </div>`;
  }

  #setAdvanced(on: boolean): void {
    this._advanced = on;
    try {
      globalThis.localStorage?.setItem(ADVANCED_MODE_KEY, on ? "1" : "0");
    } catch {
      /* private mode / blocked storage */
    }
    // Advanced-only accordion row disappears in Simple — land somewhere useful.
    if (!on && this._section === "advanced") this._section = "colors";
    if (on) this._colourTab = "brand";
  }

  #sections(): Section[] {
    const sections: Section[] = ["start", "colors", "fonts", "type", "spacing", "shape", "layout", "motion"];
    if (this._advanced) sections.push("advanced");
    if (this._options?.canManageLocks) sections.push("locks");
    return sections;
  }

  /** Hint under Simple Colours when libraries exist but are edited in Advanced. */
  #librariesHint(): TemplateResult | typeof nothing {
    if (this._advanced) return nothing;
    const schemes = this._recipe.palette?.schemes?.length ?? 0;
    const buttons = this._recipe.buttons?.styles?.length ?? 0;
    const text = this._recipe.text?.styles?.length ?? 0;
    if (!schemes && !buttons && !text) {
      return html`<p class="td-help td-more">Colour schemes, button styles and text styles are in
        <button type="button" class="td-link" @click=${() => this.#setAdvanced(true)}>Advanced</button>.</p>`;
    }
    const parts = [
      schemes ? `${schemes} colour scheme${schemes > 1 ? "s" : ""}` : null,
      buttons ? `${buttons} button style${buttons > 1 ? "s" : ""}` : null,
      text ? `${text} text style${text > 1 ? "s" : ""}` : null,
    ].filter(Boolean);
    return html`<p class="td-help td-more">${parts.join(" · ")} — edit in
      <button type="button" class="td-link" @click=${() => this.#setAdvanced(true)}>Advanced</button>.</p>`;
  }

  #toolbar(): TemplateResult {
    const sites = this._options?.sites ?? [];
    const pageCount = sites.reduce((n, s) => n + s.pages.length, 0);
    return html`
      <div class="td-toolbar">
        <label class="td-page">
          <span class="td-visually-hidden">Page</span>
          <select
            aria-label="Preview page"
            ?disabled=${pageCount === 0}
            @change=${(e: Event) => this.#setPage((e.target as HTMLSelectElement).value)}
          >
            ${pageCount === 0
              ? html`<option value="">No pages available</option>`
              : sites.map(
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
        <button type="button" class="td-pill" @click=${() => void this.#refreshPreview()} title="Reload the preview">
          Refresh
        </button>
        <button type="button" class="td-compare" aria-pressed=${this._compare} @click=${() => this.#toggleCompare()}
          title="Show the last saved version of this theme">
          ${this._compare ? "Showing saved version" : "Compare with saved"}
        </button>
        ${this._frameSrc ? html`<a class="td-open" href=${this._frameSrc} target="_blank" rel="noopener">Open full preview ↗</a>` : nothing}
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

  #renderSection(section: Section): TemplateResult {
    const locked = (panel: Panel) => isLocked(this._recipe, panel, this._options?.canManageLocks ?? false);
    const lockedNote = html`<p class="td-locked" role="note">🔒 An administrator locked this part of the theme.</p>`;
    switch (section) {
      case "start":
        return this.#startSection();
      case "locks":
        return this.#locksSection();
      default: {
        const panel = lockOf(section);
        const body =
          section === "colors" ? this.#colorsSection()
          : section === "fonts" ? this.#fontsSection()
          : section === "type" ? this.#typeSection()
          : section === "spacing" ? this.#spacingSection()
          : section === "shape" ? this.#shapeSection()
          : section === "layout" ? this.#layoutSection()
          : section === "motion" ? this.#motionSection()
          : this.#advancedSection();
        return html`${locked(panel) ? lockedNote : nothing}<fieldset ?disabled=${locked(panel)}>${body}</fieldset>`;
      }
    }
  }

  // ------------------------------------------------------------------ sections

  #startSection(): TemplateResult {
    const logos = (this._options?.sites ?? []).filter((s) => s.logoUrl);
    return html`
      ${this.#group("Theme presets", html`
      <p class="td-help">Pick a starting point, then make it yours. Preset identities stay compatible with existing themes.</p>
      <div class="td-presets td-presets--grid">
        ${(this._options?.presets ?? []).map(
          (p) => html`<button type="button" class="td-preset" aria-pressed=${this._recipe.basedOn === p.id}
              @click=${() => this.#update((r) => applyPreset(r, p.recipe, p.id))}>
            <span class="td-preset-thumb" aria-hidden="true" style="--td-p:${p.recipe.colors.primary};--td-b:${p.recipe.colors.background};--td-a:${p.recipe.colors.accent ?? p.recipe.colors.secondary ?? p.recipe.colors.primary}">
              <span class="td-preset-chrome"></span>
              <span class="td-preset-hero"></span>
              <span class="td-preset-lines"><i></i><i></i><i></i></span>
            </span>
            <span class="td-swatches" aria-hidden="true">
              ${[p.recipe.colors.primary, p.recipe.colors.accent ?? p.recipe.colors.secondary, p.recipe.colors.dark]
                .filter(Boolean)
                .map((c) => html`<span style="background:${c}"></span>`)}
            </span>
            <strong>${p.name}</strong>
            <span class="td-help">${p.description}</span>
          </button>`,
        )}
      </div>`)}
      ${logos.length
        ? this.#group("Or start from your logo", html`
            <p class="td-help">We pick the brand colours out of a logo you already use.</p>
            <div class="td-row">
              ${logos.map((s) => html`<button type="button" class="td-logo" @click=${() => this.#coloursFromLogo(s.logoUrl!)}>
                <img src=${s.logoUrl!} alt="" /> ${s.name}
              </button>`)}
            </div>
            ${this.#logoColours()}`)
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

  #brandColoursBody(): TemplateResult {
    const c = this._recipe.colors;
    const backgrounds: Array<[string, string, string]> = [
      ["white", "White", "#FFFFFF"],
      ["warm", "Warm", "#FFFBF5"],
      ["cool", "Cool", "#F8FAFC"],
      ["tinted", "Tinted", `color-mix(in srgb, ${c.primary} 6%, white)`],
    ];
    const custom = c.background.startsWith("#");
    return html`
      ${this.#group("Brand colours", html`
      ${this.#colour("Main colour", "Buttons, links and highlights.", c.primary, (v) => this.#setColour("primary", v ?? "#2563EB"), false)}
      ${this.#colour("Second colour", "Optional. Leave on Auto to derive it from the main colour.", c.secondary, (v) => this.#setColour("secondary", v))}
      ${this.#colour("Accent", "Optional. Small highlights such as eyebrows and icons.", c.accent, (v) => this.#setColour("accent", v))}`)}
      ${this.#group("Background & text", html`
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
        : nothing}`)}
      ${this.#group("Dark mode", html`
      <div class="td-field">
        <div class="td-segment" role="group">
          <button type="button" aria-pressed=${this._recipe.darkMode === "off"} @click=${() => this.#update((r) => ({ ...r, darkMode: "off" }))}>Always light</button>
          <button type="button" aria-pressed=${this._recipe.darkMode === "auto"} @click=${() => this.#update((r) => ({ ...r, darkMode: "auto" }))}>Follow visitor's device</button>
        </div>
      </div>`)}
    `;
  }

  #colorsSection(): TemplateResult {
    if (!this._advanced) {
      return html`
        ${this.#brandColoursBody()}
        ${this.#librariesHint()}
        ${this.#contrastList()}
      `;
    }
    const tabs: Array<[ColourTab, string]> = [
      ["brand", "Brand"],
      ["schemes", "Schemes"],
      ["buttons", "Buttons"],
      ["text", "Text styles"],
    ];
    return html`
      <div class="td-subtabs" role="tablist" aria-label="Colour libraries">
        ${tabs.map(
          ([id, label]) => html`<button type="button" role="tab" aria-selected=${this._colourTab === id}
            @click=${() => (this._colourTab = id)}>${label}</button>`,
        )}
      </div>
      ${this._colourTab === "brand"
        ? html`${this.#brandColoursBody()}${this.#contrastList()}`
        : this._colourTab === "schemes"
          ? this.#schemesGroup()
          : this._colourTab === "buttons"
            ? this.#buttonStylesGroup()
            : this.#textStylesGroup()}
    `;
  }

  // SK-08.12: colour schemes (background + derived text colours) components pick instead of raw colours.
  #schemesGroup(): TemplateResult {
    const resolved = this._preview?.schemes ?? [];
    const custom = this._recipe.palette?.schemes ?? [];
    const setSchemes = (schemes: RecipeScheme[]) =>
      this.#update((r) => ({ ...r, palette: schemes.length ? { schemes } : null }));
    const patch = (index: number, change: Partial<RecipeScheme>) =>
      setSchemes(custom.map((s, i) => (i === index ? { ...s, ...change } : s)));
    return this.#group("Colour schemes", html`
      <p class="td-help">Blocks and cards pick a scheme instead of a colour: its text, link and border colours come with it,
        always readable. Built-in schemes follow your brand colours; add your own below.</p>
      <div class="td-schemes" role="list">
        ${resolved.map((scheme) => {
          const failing = scheme.checks.filter((c) => !c.passes && c.pair !== "border");
          return html`<div class="td-scheme" role="listitem" style="background:${scheme.background};color:${scheme.foreground};border-color:${scheme.border}">
            <strong>${scheme.name}</strong>
            <span style="color:${scheme.muted}">Muted text</span>
            <span style="color:${scheme.link};text-decoration:underline">Link</span>
            <span class="td-scheme-badge">${failing.length ? `⚠ ${failing.map((c) => c.pair).join(", ")}` : `AA ${scheme.checks[0]?.ratio.toFixed(1)}:1`}</span>
          </div>`;
        })}
      </div>
      ${custom.map(
        (scheme, index) => html`<div class="td-custom-row">
          <input type="text" aria-label="Scheme name" .value=${scheme.name} maxlength="40"
            @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || scheme.name })} />
          <label class="td-inline">Background
            <input type="color" .value=${normalizeHex(scheme.background) ?? "#888888"}
              @change=${(e: Event) => patch(index, { background: (e.target as HTMLInputElement).value.toUpperCase() })} /></label>
          <label class="td-inline">Text
            <input type="color" .value=${normalizeHex(scheme.foreground) ?? "#FFFFFF"}
              @change=${(e: Event) => patch(index, { foreground: (e.target as HTMLInputElement).value.toUpperCase() })} /></label>
          ${scheme.foreground ? html`<button type="button" class="td-link" @click=${() => patch(index, { foreground: null })}>Auto text</button>` : nothing}
          <button type="button" class="td-link" @click=${() => setSchemes(custom.filter((_, i) => i !== index))}>Remove</button>
        </div>`,
      )}
      ${custom.length < MAX_CUSTOM_SCHEMES
        ? html`<button type="button" class="td-pill" @click=${() => {
            const name = `Scheme ${custom.length + 1}`;
            setSchemes([...custom, { id: idFromName(name, custom.map((s) => s.id)), name, background: this._recipe.colors.primary }]);
          }}>+ Add a colour scheme</button>`
        : html`<p class="td-help">Up to ${MAX_CUSTOM_SCHEMES} custom schemes.</p>`}`);
  }

  // SK-08.12: button styles of this theme, on top of Primary, Secondary, Outline, Ghost, Text link and Destructive.
  #buttonStylesGroup(): TemplateResult {
    const styles = this._recipe.buttons?.styles ?? [];
    const schemes = this._preview?.schemes ?? [];
    const setStyles = (next: RecipeButtonStyle[]) =>
      this.#update((r) => ({ ...r, buttons: next.length ? { styles: next } : null }));
    const patch = (index: number, change: Partial<RecipeButtonStyle>) =>
      setStyles(styles.map((s, i) => (i === index ? { ...s, ...change } : s)));
    const opt = <T extends string>(value: T | null | undefined, values: Array<[T | "", string]>, set: (v: T | null) => void, label: string) =>
      html`<label class="td-inline">${label}
        <select @change=${(e: Event) => set(((e.target as HTMLSelectElement).value || null) as T | null)}>
          ${values.map(([v, l]) => html`<option value=${v} ?selected=${(value ?? "") === v}>${l}</option>`)}
        </select></label>`;
    return this.#group("Button styles", html`
      <p class="td-help">Primary, Secondary, Outline, Ghost, Text link and Destructive are always available. Add styles of your own
        (for example a large call-to-action); editors pick them on every button.</p>
      ${styles.map((style, index) => {
        const scheme = schemes.find((s) => s.id === style.scheme);
        const solid = style.base === "solid";
        return html`<div class="td-custom-row">
          <input type="text" aria-label="Button style name" .value=${style.name} maxlength="40"
            @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
          ${opt(style.base, [["solid", "Filled"], ["outline", "Outline"], ["ghost", "Ghost"], ["link", "Text link"]], (v) => patch(index, { base: v ?? "solid" }), "Kind")}
          <label class="td-inline">Colour scheme
            <select @change=${(e: Event) => patch(index, { scheme: (e.target as HTMLSelectElement).value })}>
              ${schemes.map((s) => html`<option value=${s.id} ?selected=${s.id === style.scheme}>${s.name}</option>`)}
            </select></label>
          ${opt(style.shape, [["", "Theme"], ["square", "Square"], ["rounded", "Rounded"], ["pill", "Pill"]], (v) => patch(index, { shape: v }), "Shape")}
          ${opt(style.size, [["", "Theme"], ["compact", "Compact"], ["normal", "Normal"], ["roomy", "Roomy"]], (v) => patch(index, { size: v }), "Size")}
          ${opt(style.case, [["", "Theme"], ["normal", "As typed"], ["uppercase", "UPPERCASE"]], (v) => patch(index, { case: v }), "Letters")}
          ${opt(style.weight, [["", "Theme"], ["regular", "Regular"], ["semibold", "Semibold"], ["bold", "Bold"]], (v) => patch(index, { weight: v }), "Weight")}
          <span class="td-btn-preview" style=${[
            `background:${solid ? scheme?.background ?? "#2563EB" : "transparent"}`,
            `color:${solid ? scheme?.foreground ?? "#FFFFFF" : "#2563EB"}`,
            `border:1px solid ${style.base === "outline" ? "currentColor" : solid ? scheme?.background ?? "#2563EB" : "transparent"}`,
            `border-radius:${style.shape === "pill" ? "999px" : style.shape === "square" ? "0" : "6px"}`,
            `text-transform:${style.case === "uppercase" ? "uppercase" : "none"}`,
            style.base === "link" ? "text-decoration:underline" : "",
          ].join(";")}>${style.name}</span>
          <button type="button" class="td-link" @click=${() => setStyles(styles.filter((_, i) => i !== index))}>Remove</button>
        </div>`;
      })}
      ${styles.length < MAX_BUTTON_STYLES
        ? html`<button type="button" class="td-pill" @click=${() => {
            const name = `Button ${styles.length + 1}`;
            setStyles([...styles, { id: idFromName(name, styles.map((s) => s.id)), name, base: "solid", scheme: "brand" }]);
          }}>+ Add a button style</button>`
        : html`<p class="td-help">Up to ${MAX_BUTTON_STYLES} button styles.</p>`}`);
  }

  // SK-08.14: named heading / paragraph styles (size role + optional scheme or gradient background).
  #textStylesGroup(): TemplateResult {
    const styles = this._recipe.text?.styles ?? [];
    const schemes = this._preview?.schemes ?? [];
    const roleOptions: Array<[string, string]> = [
      ["type.display-xl", "Display XL"],
      ["type.display-l", "Display L"],
      ["type.h1", "Display M / H1 size"],
      ["type.h2", "Heading XL / H2"],
      ["type.h3", "Heading L / H3"],
      ["type.h4", "Heading M / H4"],
      ["type.h5", "Heading S / H5"],
      ["type.body-large", "Body L"],
      ["type.body", "Body M"],
      ["type.body-small", "Body S"],
      ["type.caption", "Caption"],
      ["type.label", "Eyebrow"],
    ];
    const setStyles = (next: RecipeTextStyle[]) =>
      this.#update((r) => ({ ...r, text: next.length ? { styles: next } : null }));
    const patch = (index: number, change: Partial<RecipeTextStyle>) =>
      setStyles(styles.map((s, i) => (i === index ? { ...s, ...change } : s)));
    return this.#group("Text styles", html`
      <p class="td-help">Create a few named heading and paragraph looks for this website (size, weight, optional
        colour-scheme or gradient background). Editors pick them on every section instead of setting each value again.</p>
      ${styles.map((style, index) => {
        const scheme = schemes.find((s) => s.id === (style.gradientFrom || style.scheme));
        const end = schemes.find((s) => s.id === style.gradientTo);
        const bg = style.gradientFrom && style.gradientTo
          ? `linear-gradient(${style.gradientAngle ?? 135}deg, ${scheme?.background ?? "#2563EB"}, ${end?.background ?? "#0F172A"})`
          : scheme?.background ?? "transparent";
        const fg = scheme?.foreground ?? "inherit";
        return html`<div class="td-custom-row">
          <input type="text" aria-label="Text style name" .value=${style.name} maxlength="40"
            @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
          <label class="td-inline">Based on
            <select @change=${(e: Event) => patch(index, { roleId: (e.target as HTMLSelectElement).value })}>
              ${roleOptions.map(([v, l]) => html`<option value=${v} ?selected=${v === style.roleId}>${l}</option>`)}
            </select></label>
          <label class="td-inline">Group
            <select @change=${(e: Event) => patch(index, { group: (e.target as HTMLSelectElement).value })}>
              ${(["Display", "Heading", "Body", "Small"] as const).map((g) => html`<option value=${g} ?selected=${g === style.group}>${g}</option>`)}
            </select></label>
          <label class="td-inline">Weight
            <select @change=${(e: Event) => patch(index, { weight: ((e.target as HTMLSelectElement).value || null) as RecipeTextStyle["weight"] })}>
              <option value="" ?selected=${!style.weight}>Theme</option>
              <option value="regular" ?selected=${style.weight === "regular"}>Regular</option>
              <option value="medium" ?selected=${style.weight === "medium"}>Medium</option>
              <option value="semibold" ?selected=${style.weight === "semibold"}>Semibold</option>
              <option value="bold" ?selected=${style.weight === "bold"}>Bold</option>
            </select></label>
          <label class="td-inline">Background
            <select @change=${(e: Event) => {
              const value = (e.target as HTMLSelectElement).value;
              if (!value) patch(index, { scheme: null, gradientFrom: null, gradientTo: null, gradientAngle: null });
              else if (value.startsWith("grad:")) {
                const [, from, to] = value.split(":");
                patch(index, { scheme: null, gradientFrom: from, gradientTo: to, gradientAngle: style.gradientAngle ?? 135 });
              } else patch(index, { scheme: value, gradientFrom: null, gradientTo: null, gradientAngle: null });
            }}>
              <option value="" ?selected=${!style.scheme && !style.gradientFrom}>None</option>
              ${schemes.map((s) => html`<option value=${s.id} ?selected=${s.id === style.scheme && !style.gradientFrom}>${s.name}</option>`)}
              ${schemes.length > 1
                ? html`<optgroup label="Gradients">${schemes.flatMap((a, i) => schemes.filter((_, j) => j !== i).map((b) => {
                    const id = `grad:${a.id}:${b.id}`;
                    const selected = style.gradientFrom === a.id && style.gradientTo === b.id;
                    return html`<option value=${id} ?selected=${selected}>${a.name} → ${b.name}</option>`;
                  }))}</optgroup>`
                : nothing}
            </select></label>
          <span class="td-btn-preview" style=${`background:${bg};color:${fg};font-weight:${style.weight === "bold" ? 700 : style.weight === "semibold" ? 600 : 400}`}>${style.name}</span>
          <button type="button" class="td-link" @click=${() => setStyles(styles.filter((_, i) => i !== index))}>Remove</button>
        </div>`;
      })}
      ${styles.length < MAX_TEXT_STYLES
        ? html`<button type="button" class="td-pill" @click=${() => {
            const name = `Style ${styles.length + 1}`;
            setStyles([...styles, { id: idFromName(name, styles.map((s) => s.id)), name, roleId: "type.h2", group: "Heading" }]);
          }}>+ Add a text style</button>`
        : html`<p class="td-help">Up to ${MAX_TEXT_STYLES} text styles.</p>`}`);
  }

  #contrastList(): TemplateResult | typeof nothing {
    const checks = this._preview?.contrast ?? [];
    if (checks.length === 0) return nothing;
    const failing = checks.filter((c) => !c.passes);
    // Keep the green AA banner in the header; details stay collapsed unless something fails.
    const summary = failing.length
      ? `${failing.length} readability tip${failing.length > 1 ? "s" : ""} to review`
      : "Readability details · all pass";
    return html`<details class="td-readability" ?open=${failing.length > 0}>
      <summary>${summary}</summary>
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
      </ul>
    </details>`;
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
      ${this.#group("Pairings", html`
      <p class="td-help">Quick pairings that work well together:</p>
      <div class="td-row">
        ${FONT_PAIRINGS.map((p) => html`<button type="button" class="td-pill"
          aria-pressed=${f.heading.id === p.heading && f.body.id === p.body}
          @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, heading: { id: p.heading }, body: { id: p.body } } }))}>${p.name}</button>`)}
      </div>`)}
      ${this.#group("Fonts", html`${this.#fontSelect("Headings", "heading")} ${this.#fontSelect("Body text", "body")}`)}
      ${this._advanced
        ? this.#group("Loading", html`
      <div class="td-field">
        <span class="td-label">Google Fonts</span>
        <div class="td-segment" role="group">
          <button type="button" aria-pressed=${f.hosting === "google"} @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, hosting: "google" } }))}>Load from Google</button>
          <button type="button" aria-pressed=${f.hosting === "self"} @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, hosting: "self" } }))}>Host on this website</button>
        </div>
        <span class="td-help">"Host on this website" copies the fonts once, so visitors' browsers never contact Google (privacy-friendly, GDPR).</span>
      </div>`)
        : nothing}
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
    const setType = <K extends keyof ThemeRecipe["type"]>(key: K, v: ThemeRecipe["type"][K] | null) =>
      this.#update((r) => setOptional(r, "type", key as never, v as never));
    return html`
      ${this.#group("Size", html`
      <label class="td-field">
        <span class="td-label">Text size: ${t.baseSize}px</span>
        <input type="range" min="15" max="20" step="1" .value=${String(t.baseSize)} aria-valuetext=${`${t.baseSize} pixels`}
          @input=${(e: Event) => this.#update((r) => ({ ...r, type: { ...r.type, baseSize: Number((e.target as HTMLInputElement).value) } }))} />
      </label>
      ${this.#choice("Heading sizes", t.scale, [
        ["compact", "Compact", html`<span class="td-aa" style="font-size:18px">Aa</span>`],
        ["balanced", "Balanced", html`<span class="td-aa" style="font-size:24px">Aa</span>`],
        ["dramatic", "Dramatic", html`<span class="td-aa" style="font-size:32px">Aa</span>`],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, scale: v as ThemeRecipe["type"]["scale"] } })))}`)}
      ${this.#group("Headings", html`
      ${this.#choice("Heading weight", String(t.headingWeight), [
        ["400", "Light", html`<span class="td-aa" style="font-weight:400">Aa</span>`],
        ["600", "Medium", html`<span class="td-aa" style="font-weight:600">Aa</span>`],
        ["700", "Bold", html`<span class="td-aa" style="font-weight:700">Aa</span>`],
        ["800", "Heavy", html`<span class="td-aa" style="font-weight:800">Aa</span>`],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, headingWeight: Number(v) } })))}
      <label class="td-check">
        <input type="checkbox" .checked=${t.uppercaseHeadings}
          @change=${(e: Event) => this.#update((r) => ({ ...r, type: { ...r.type, uppercaseHeadings: (e.target as HTMLInputElement).checked } }))} />
        HEADINGS IN CAPITALS
      </label>
      ${this._advanced
        ? html`
      ${this.#optional("Heading line spacing", "Space between lines of a multi-line heading.", t.headingLineHeight, "Normal", [
        ["tight", "Tight", html`<span class="td-lines" style="gap:1px"><span></span><span></span></span>`],
        ["normal", "Normal", html`<span class="td-lines" style="gap:3px"><span></span><span></span></span>`],
        ["relaxed", "Relaxed", html`<span class="td-lines" style="gap:6px"><span></span><span></span></span>`],
      ], (v) => setType("headingLineHeight", v as ThemeRecipe["type"]["headingLineHeight"]))}
      ${this.#optional("Heading letter spacing", "Tight suits large, bold headings; wide suits capitals.", t.headingTracking, "Normal", [
        ["tight", "Tight", html`<span class="td-aa" style="letter-spacing:-0.06em">Aa</span>`],
        ["normal", "Normal", html`<span class="td-aa">Aa</span>`],
        ["wide", "Wide", html`<span class="td-aa" style="letter-spacing:0.12em">Aa</span>`],
      ], (v) => setType("headingTracking", v as ThemeRecipe["type"]["headingTracking"]))} `
        : nothing}`)}
      ${this.#group("Body text", html`
      ${this.#choice("Line spacing", t.lineHeight, [
        ["tight", "Tight", html`<span class="td-lines" style="gap:2px"><span></span><span></span><span></span></span>`],
        ["normal", "Normal", html`<span class="td-lines" style="gap:4px"><span></span><span></span><span></span></span>`],
        ["relaxed", "Relaxed", html`<span class="td-lines" style="gap:6px"><span></span><span></span><span></span></span>`],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, lineHeight: v as ThemeRecipe["type"]["lineHeight"] } })))}
      ${this._advanced
        ? html`
      ${this.#optional("Text weight", "Light body text needs a font that has a light weight.", t.bodyWeight, "Regular", [
        ["light", "Light", html`<span class="td-aa td-body" style="font-weight:300">Aa</span>`],
        ["regular", "Regular", html`<span class="td-aa td-body" style="font-weight:400">Aa</span>`],
        ["medium", "Medium", html`<span class="td-aa td-body" style="font-weight:500">Aa</span>`],
      ], (v) => setType("bodyWeight", v as ThemeRecipe["type"]["bodyWeight"]))}
      ${this.#optional("Letter spacing", "Slightly wider spacing can help small or light text.", t.bodyTracking, "Normal", [
        ["normal", "Normal", html`<span class="td-aa td-body">abc</span>`],
        ["wide", "Wide", html`<span class="td-aa td-body" style="letter-spacing:0.08em">abc</span>`],
      ], (v) => setType("bodyTracking", v as ThemeRecipe["type"]["bodyTracking"]))}
      ${this.#optional("Paragraph rhythm", "Space between paragraphs and below headings.", t.paragraphSpacing, "Normal", [
        ["compact", "Compact", html`<span class="td-lines" style="gap:3px"><span></span><span></span><span></span></span>`],
        ["normal", "Normal", html`<span class="td-lines" style="gap:6px"><span></span><span></span><span></span></span>`],
        ["relaxed", "Relaxed", html`<span class="td-lines" style="gap:9px"><span></span><span></span><span></span></span>`],
      ], (v) => setType("paragraphSpacing", v as ThemeRecipe["type"]["paragraphSpacing"]))} `
        : nothing}`)}
    `;
  }

  #spacingSection(): TemplateResult {
    const l = this._recipe.layout;
    const sp: Spacing = this._recipe.spacing ?? {};
    const set = <K extends keyof Spacing>(key: K) => (v: string | null) => this.#update((r) => setSpacing(r, key, v as Spacing[K]));
    const bars = (gap: number, count = 3) =>
      html`<span class="td-density" style="gap:${gap}px">${Array.from({ length: count }, () => html`<span></span>`)}</span>`;
    const pad = (px: number) => html`<span class="td-pad" style="padding:${px}px"><span></span></span>`;
    const cols = (gap: number) => html`<span class="td-cols" style="gap:${gap}px"><span></span><span></span><span></span></span>`;
    return html`
      ${this.#group("Sections", html`
      ${this.#choice("Overall whitespace", l.density, (["compact", "balanced", "airy"] as const).map((v) => [
        v, title(v), bars(v === "compact" ? 2 : v === "balanced" ? 5 : 9),
      ]), (v) => this.#update((r) => ({ ...r, layout: { ...r.layout, density: v as ThemeRecipe["layout"]["density"] } })))}
      ${this.#optional("Section padding", "Space above and below each section.", sp.section, "Comfortable", [
        ["compact", "Compact", pad(3)], ["comfortable", "Comfortable", pad(6)], ["spacious", "Spacious", pad(9)], ["extra", "Extra", pad(12)],
      ], set("section"))}
      ${this.#optional("On phones", "Section padding on small screens, compared with desktop.", sp.mobile, "Reduced", [
        ["same", "Same", html`<span class="td-phone" style="padding:8px 3px"><span></span></span>`],
        ["reduced", "Reduced", html`<span class="td-phone" style="padding:5px 3px"><span></span></span>`],
        ["compact", "Compact", html`<span class="td-phone" style="padding:3px 3px"><span></span></span>`],
      ], set("mobile"))}`)}
      ${this.#group("Cards & grids", html`
      ${this.#optional("Card padding", "Inside cards, testimonials, pricing plans and form panels.", sp.cardPadding, "Comfortable", [
        ["compact", "Compact", pad(3)], ["comfortable", "Comfortable", pad(6)], ["spacious", "Spacious", pad(9)],
      ], set("cardPadding"))}
      ${this.#optional("Grid gap", "Between cards in grids and between columns.", sp.gap, "Standard", [
        ["tight", "Tight", cols(2)], ["standard", "Standard", cols(5)], ["loose", "Loose", cols(9)],
      ], set("gap"))}`)}
      ${this.#group("Page edges", html`
      ${this.#optional("Page gutters", "Space at the left and right edge of the page; grows on larger screens.", sp.gutter, "Standard", [
        ["tight", "Tight", html`<span class="td-gutter" style="padding:0 2px"><span></span></span>`],
        ["standard", "Standard", html`<span class="td-gutter" style="padding:0 6px"><span></span></span>`],
        ["roomy", "Roomy", html`<span class="td-gutter" style="padding:0 11px"><span></span></span>`],
      ], set("gutter"))}`)}
      ${this._advanced
        ? this.#group("Fine-tuning", html`
            ${this.#optional("Stacked blocks", "Space between blocks stacked inside a section or column.", sp.rhythm, "Normal", [
              ["tight", "Tight", bars(2, 2)], ["normal", "Normal", bars(5, 2)], ["relaxed", "Relaxed", bars(9, 2)],
            ], set("rhythm"))}
            ${this.#optional("Small spacing", "Spacing inside components (labels, lists, buttons).", sp.unit, "Standard", [
              ["compact", "Compact", bars(2, 4)], ["standard", "Standard", bars(3, 4)], ["roomy", "Roomy", bars(5, 4)],
            ], set("unit"))}`)
        : nothing}
    `;
  }

  #shapeSection(): TemplateResult {
    const s = this._recipe.shape;
    const primary = this._recipe.colors.primary;
    const buttonRadius: Record<string, string> = { square: "0", rounded: "8px", pill: "999px" };
    const setShape = <K extends keyof ThemeRecipe["shape"]>(key: K) => (v: string | null) =>
      this.#update((r) => setOptional(r, "shape", key as never, v as never));
    const shape = (radius: string) => html`<span class="td-shape" style="border-radius:${radius}"></span>`;
    const corners = (values: readonly string[]): Option[] =>
      values.map((v) => [v, v === "extra" ? "Extra round" : title(v), shape(CORNER_PREVIEW[v])] as const);
    const shadows = (values: readonly string[]): Option[] =>
      values.map((v) => [v, title(v), html`<span class="td-shape td-lifted" style="box-shadow:${SHADOW_PREVIEW[v]}"></span>`] as const);
    const elementShadows = ["none", "subtle", "soft", "elevated", "floating", "strong"] as const;
    return html`
      ${this.#group("Corners", html`
      ${this.#choice("Corners", s.corners, corners(["sharp", "subtle", "soft", "rounded", "extra", "pill"]),
        (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, corners: v as ThemeRecipe["shape"]["corners"] } })))}
      ${this._advanced
        ? html`
      ${this.#optional("Cards", "Cards, testimonials, pricing plans and framed panels. Leaf rounds two opposite corners.", s.cards,
        "Same as corners", corners(["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"]), setShape("cards"))}
      ${this.#optional("Images", "Photos, videos and galleries.", s.images, "Same as corners",
        corners(["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"]), setShape("images"))}
      ${this.#optional("Form fields", "Text boxes and drop-down lists in forms.", s.inputs, "Same as corners",
        corners(["sharp", "subtle", "soft", "rounded", "pill"]), setShape("inputs"))} `
        : nothing}`)}
      ${this.#group("Buttons", html`
      ${this.#choice("Buttons", s.buttons, (["square", "rounded", "pill"] as const).map((v) => [
        v, title(v), html`<span class="td-button" style="border-radius:${buttonRadius[v]};background:${primary}"></span>`,
      ]), (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, buttons: v as ThemeRecipe["shape"]["buttons"] } })))}
      ${this.#choice("Button text", s.buttonCase, [
        ["normal", "Normal", nothing],
        ["uppercase", "CAPITALS", nothing],
      ], (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, buttonCase: v as ThemeRecipe["shape"]["buttonCase"] } })))}`)}
      ${this.#group("Shadows", html`
      ${this.#choice("Shadows", s.shadows, shadows(["none", "subtle", "strong"]),
        (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, shadows: v as ThemeRecipe["shape"]["shadows"] } })))}
      ${this._advanced
        ? this.#optional("Card shadow", "Linked cards get the next level up when hovered.", s.cardShadow, "From shadows",
          shadows(elementShadows), setShape("cardShadow"))
        : nothing}`)}
      ${this._advanced
        ? this.#group("Lines & menus", html`
            ${this.#optional("Border width", "Lines around fields, menus and the header.", s.borderWidth, "Thin", (["none", "thin", "medium", "thick"] as const).map((v) => [
              v, title(v), html`<span class="td-shape" style="border-width:${{ none: 0, thin: 1, medium: 2, thick: 3 }[v]}px;border-color:var(--uui-color-text)"></span>`,
            ]), setShape("borderWidth"))}
            ${this.#optional("Menus", "Drop-down and mega menu panels.", s.dropdowns, "Same as corners",
              corners(["sharp", "subtle", "soft", "rounded", "extra"]), setShape("dropdowns"))}
            ${this.#optional("Menu shadow", "Depth of drop-down and mega menu panels.", s.dropdownShadow, "From shadows",
              shadows(elementShadows), setShape("dropdownShadow"))}
            ${this.#optional("Header shadow", "A shadow under the header separates it from the page.", s.headerShadow, "None",
              shadows(elementShadows), setShape("headerShadow"))}`)
        : nothing}
    `;
  }

  #layoutSection(): TemplateResult {
    const l = this._recipe.layout;
    const width = (pct: number) => html`<span class="td-width"><span style="width:${pct}%"></span></span>`;
    return html`
      ${this.#group("Width", html`
      ${this.#choice("Content width", l.width, (["narrow", "standard", "wide", "fluid"] as const).map((v) => [
        v, v === "fluid" ? "Full width" : title(v), width(v === "narrow" ? 50 : v === "standard" ? 70 : v === "wide" ? 85 : 100),
      ]), (v) => this.#update((r) => ({ ...r, layout: { ...r.layout, width: v as ThemeRecipe["layout"]["width"] } })))}
      ${this.#optional("Section width", "How wide sections are unless a section chooses its own width.", l.sectionWidth, "Wide",
        (["standard", "wide", "extra-wide", "full"] as const).map((v) => [
          v, title(v), width(v === "standard" ? 65 : v === "wide" ? 80 : v === "extra-wide" ? 90 : 100),
        ]), (v) => this.#update((r) => setOptional(r, "layout", "sectionWidth", v as ThemeRecipe["layout"]["sectionWidth"])))}`)}
      ${this.#group("Headings", html`
      ${this.#optional("Section headings", "Alignment of section titles and intros, unless a section sets its own.", l.headingAlign, "Left", [
        ["start", "Left", html`<span class="td-align" style="align-items:flex-start"><span></span><span></span></span>`],
        ["center", "Centred", html`<span class="td-align" style="align-items:center"><span></span><span></span></span>`],
      ], (v) => this.#update((r) => setOptional(r, "layout", "headingAlign", v as ThemeRecipe["layout"]["headingAlign"])))}`)}
      <p class="td-help">Page gutters, grid gaps and section padding are under <button type="button" class="td-link" @click=${() => (this._section = "spacing")}>Spacing</button>.</p>
    `;
  }

  #motionSection(): TemplateResult {
    const m: Motion = this._recipe.motion ?? {};
    const intensity = motionIntensity(this._recipe);
    const set = <K extends keyof Motion>(key: K) => (v: string | null) => this.#update((r) => setMotion(r, key, v as Motion[K]));
    const demo = motionPreview(this._recipe);
    return html`
      ${this.#group("Intensity", html`
      <p class="td-help">Visitors who ask their device for reduced motion always get none.</p>
      <div class="td-field">
        <div class="td-presets td-presets--grid" role="group" aria-label="Motion intensity">
          ${MOTION_INTENSITIES.map((p) => html`<button type="button" class="td-preset" aria-pressed=${intensity === p.id}
              @click=${() => this.#update((r) => ({ ...r, motion: { ...p.motion } }))}>
            <strong>${p.name}</strong><span class="td-help">${p.help}</span>
          </button>`)}
        </div>
      </div>`)}
      ${this._advanced
        ? this.#group("Fine-tune", html`
      ${this.#optional("Transition speed", "Menus open and cards react at this speed.", m.speed, "Normal", (["instant", "fast", "normal", "slow"] as const).map((v) => [
        v, title(v), nothing,
      ]), set("speed"))}
      ${this.#optional("Feel", "How a movement starts and stops.", m.easing, "Standard", [
        ["standard", "Standard", nothing], ["smooth", "Smooth", nothing], ["snappy", "Snappy", nothing], ["gentle", "Gentle", nothing],
      ], set("easing"))}
      ${this.#optional("Hover", "How far linked cards rise when hovered.", m.hoverLift, "Normal", (["none", "subtle", "normal", "strong"] as const).map((v) => [
        v, v === "none" ? "Stay still" : title(v), nothing,
      ]), set("hoverLift"))}`)
        : nothing}
      ${this.#group("Try it", html`
      <div class="td-field">
        <span class="td-help">Hover or focus the card to feel the motion.</span>
        <button type="button" class="td-motion-demo" style="--td-duration:${demo.duration};--td-easing:${demo.easing};--td-lift:${demo.lift}">
          Linked card
        </button>
      </div>`)}
    `;
  }

  #advancedSection(): TemplateResult {
    const overrides = Object.entries(this._recipe.overrides ?? {});
    const heading = this._recipe.fonts.heading;
    return html`
      ${this.#group("Your own font", html`
      <p class="td-help">Upload a .woff2 file to the Media library, then paste its address here (e.g. /media/abc/brand.woff2).</p>
      <div class="td-field">
        <input type="text" placeholder="Font name, e.g. Brand Sans" .value=${heading.id === "custom" ? heading.name ?? "" : ""}
          @change=${(e: Event) => this.#setCustomFont((e.target as HTMLInputElement).value, heading.files?.[0]?.url ?? "")} />
        <input type="text" placeholder="/media/…/font.woff2" .value=${heading.id === "custom" ? heading.files?.[0]?.url ?? "" : ""}
          @change=${(e: Event) => this.#setCustomFont(heading.name ?? "", (e.target as HTMLInputElement).value)} />
        <span class="td-help">Used for headings and body text. Choose a font in Fonts to switch back.</span>
      </div>`)}
      ${this.#group("Individual design tokens", html`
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
      </form>`)}
      ${this.#group("Copy or import a theme", html`
      <p class="td-help">Move a design between websites: copy it here, then import it in another Theme.</p>
      <div class="td-row">
        <button type="button" @click=${() => navigator.clipboard?.writeText(JSON.stringify(this._recipe, null, 2))}>Copy theme</button>
      </div>
      <textarea rows="4" placeholder="Paste a copied theme here" .value=${this._importText}
        @input=${(e: Event) => (this._importText = (e.target as HTMLTextAreaElement).value)}></textarea>
      <button type="button" ?disabled=${!this._importText.trim()} @click=${() => this.#importJson()}>Import</button>`)}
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
      ${this.#group("Lock parts of this theme", html`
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
        ${LOCK_TITLES[panel] ?? panel}
      </label>`)}`)}
    `;
  }

  #choice(
    label: string,
    value: string,
    options: ReadonlyArray<Option>,
    set: (value: string) => void,
  ): TemplateResult {
    return html`<div class="td-field">
      <span class="td-label">${label}</span>
      <div class="td-tiles ${options.every(([, , visual]) => visual === nothing) ? "td-tiles--text" : ""}" role="group" aria-label=${label}>
        ${options.map(([v, name, visual]) => html`<button type="button" class="td-tile" aria-pressed=${value === v} @click=${() => set(v)}>
          ${visual === nothing ? nothing : html`<span class="td-visual" aria-hidden="true">${visual}</span>`}<span>${name}</span>
        </button>`)}
      </div>
    </div>`;
  }

  /**
   * An inheritable choice: the first tile ("Default") clears it so the theme inherits, and says what
   * that inherited value is.
   */
  #optional(
    label: string,
    help: string,
    value: string | null | undefined,
    inherited: string,
    options: ReadonlyArray<Option>,
    set: (value: string | null) => void,
  ): TemplateResult {
    const isDefault = value == null;
    return html`<div class="td-field">
      <span class="td-label">${label}</span>
      <span class="td-help">${help}</span>
      <div class="td-tiles ${options.every(([, , visual]) => visual === nothing) ? "td-tiles--text" : ""}" role="group" aria-label=${label}>
        <button type="button" class="td-tile td-tile--default" aria-pressed=${isDefault} aria-label=${`Default: ${inherited}`}
          @click=${() => set(null)}>
          <span class="td-default-mark" aria-hidden="true">↺</span><span>Default</span><span class="td-help">${inherited}</span>
        </button>
        ${options.map(([v, name, visual]) => html`<button type="button" class="td-tile" aria-pressed=${value === v} @click=${() => set(v)}>
          ${visual === nothing ? nothing : html`<span class="td-visual" aria-hidden="true">${visual}</span>`}<span>${name}</span>
        </button>`)}
      </div>
    </div>`;
  }

  /** A titled card of related fields inside an open section. */
  #group(heading: string, body: unknown): TemplateResult {
    return html`<div class="td-group"><h4>${heading}</h4>${body}</div>`;
  }

  static override styles = css`
    /* SK-08.12 colour schemes and button styles */
    .td-schemes { display: grid; grid-template-columns: repeat(auto-fill, minmax(8.5rem, 1fr)); gap: 0.5rem; margin-bottom: 0.75rem; }
    .td-scheme { display: flex; flex-direction: column; gap: 0.1rem; padding: 0.55rem 0.65rem; border: 1px solid; border-radius: 6px; font-size: 0.8125rem; }
    .td-scheme strong { font-size: 0.875rem; }
    .td-scheme-badge { margin-top: 0.25rem; font-size: 0.7rem; opacity: 0.9; }
    .td-custom-row { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; padding: 0.5rem 0; border-top: 1px solid var(--uui-color-border); }
    .td-custom-row input[type="text"] { min-width: 9rem; }
    .td-inline { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8125rem; }
    .td-btn-preview { display: inline-flex; align-items: center; padding: 0.45rem 1rem; font-weight: 600; font-size: 0.8125rem; }

    :host { display: block; font-family: var(--uui-font-family), sans-serif; color: var(--uui-color-text); }
    .td {
      display: grid;
      grid-template-columns: minmax(300px, var(--td-config, 38%)) 6px minmax(0, var(--td-preview, 62%));
      gap: 0;
      min-height: 720px;
      height: calc(100vh - 220px);
      background:
        radial-gradient(circle at 0% 0%, color-mix(in srgb, var(--uui-color-selected) 8%, transparent), transparent 42%),
        var(--uui-color-surface);
      border: 1px solid var(--uui-color-border);
      border-radius: 14px;
      overflow: hidden;
    }
    @media (max-width: 1100px) {
      .td { grid-template-columns: 1fr; height: auto; }
      .td-divider { display: none; }
      .td-preview { height: 640px; border-top: 1px solid var(--uui-color-border); }
    }
    .td-panel { min-width: 0; min-height: 0; overflow: hidden; padding: 0; display: flex; flex-direction: column; gap: 0; background: var(--uui-color-surface); }
    .td-head { display: grid; gap: 8px; padding: 12px 14px; background: var(--uui-color-surface); border-bottom: 1px solid var(--uui-color-border); }
    .td-head-row { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
    .td-title { font-size: 17px; letter-spacing: -0.01em; }
    .td-divider {
      cursor: col-resize;
      background: linear-gradient(90deg, transparent, rgba(0,0,0,.06), transparent);
      border-left: 1px solid var(--uui-color-border);
      border-right: 1px solid var(--uui-color-border);
    }
    .td-divider:hover, .td-divider:focus-visible { background: color-mix(in srgb, var(--uui-color-focus) 35%, transparent); }

    /* Category nav + one active pane (SK-THEME-UX-01). */
    .td-config { flex: 1; min-height: 0; display: grid; grid-template-columns: minmax(7.5rem, 9.75rem) minmax(0, 1fr); }
    .td-nav {
      overflow-y: auto; padding: 8px 6px; border-right: 1px solid var(--uui-color-border);
      background: linear-gradient(180deg, var(--uui-color-surface-alt), var(--uui-color-surface));
      display: flex; flex-direction: column; gap: 2px;
    }
    .td-nav-item {
      display: flex; align-items: flex-start; gap: 8px; width: 100%; text-align: left;
      padding: 8px 8px; border: 0; border-radius: 8px; background: transparent; color: inherit; cursor: pointer; font: inherit;
    }
    .td-nav-item:hover { background: color-mix(in srgb, var(--uui-color-selected) 6%, transparent); }
    .td-nav-item[aria-current="page"] {
      background: color-mix(in srgb, var(--uui-color-selected) 12%, transparent);
      box-shadow: inset 2px 0 0 var(--uui-color-selected);
    }
    .td-nav-item:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: -2px; }
    .td-nav-text { display: grid; gap: 2px; min-width: 0; flex: 1; }
    .td-nav-title { font-weight: 700; font-size: 12.5px; }
    .td-nav-summary { font-size: 10.5px; color: var(--uui-color-text-alt); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .td-nav-swatches { display: flex; margin-top: 2px; }
    .td-nav-swatches span { width: 10px; height: 10px; border-radius: 50%; border: 1px solid var(--uui-color-surface); margin-left: -3px; box-shadow: 0 0 0 1px rgba(0,0,0,.08); }
    .td-nav-swatches span:first-child { margin-left: 0; }
    .td-nav-changed { color: var(--uui-color-selected); font-weight: 700; line-height: 1; margin-top: 2px; }
    .td-pane { min-width: 0; min-height: 0; overflow-y: auto; padding: 12px 14px 18px; display: flex; flex-direction: column; gap: 12px; }
    .td-pane-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 10px; }
    .td-pane-title { margin: 0 0 2px; font-size: 15px; letter-spacing: -0.01em; }
    .td-pane-body { display: grid; gap: 14px; }
    .td-empty-state {
      align-self: center; max-width: 22rem; text-align: center; padding: 1.5rem 1rem;
      display: grid; gap: 0.5rem; justify-items: center;
    }
    .td-empty-state strong { font-size: 0.95rem; }
    .td-preview-status {
      margin: 0; padding: 6px 12px; font-size: 11.5px; color: var(--uui-color-text-alt);
      border-top: 1px solid var(--uui-color-border); background: var(--uui-color-surface);
    }
    .td-preset-thumb {
      display: grid; gap: 4px; padding: 8px; border-radius: 8px; background: var(--td-b, #fff);
      border: 1px solid color-mix(in srgb, var(--td-p) 25%, var(--uui-color-border));
      margin-bottom: 2px;
    }
    .td-preset-chrome { height: 6px; border-radius: 3px; background: color-mix(in srgb, var(--td-p) 55%, #fff); }
    .td-preset-hero { height: 28px; border-radius: 4px; background: linear-gradient(120deg, var(--td-p), var(--td-a)); opacity: 0.9; }
    .td-preset-lines { display: grid; gap: 3px; }
    .td-preset-lines i { display: block; height: 3px; border-radius: 2px; background: color-mix(in srgb, var(--td-p) 22%, #999); opacity: 0.55; }
    .td-preset-lines i:nth-child(2) { width: 78%; }
    .td-preset-lines i:nth-child(3) { width: 55%; }
    /* Soft groups: less nested "card in card" noise than bordered boxes. */
    .td-group { border: 0; border-radius: 0; padding: 0 0 4px; background: transparent; border-bottom: 1px solid var(--uui-color-border); }
    .td-group:last-child { border-bottom: 0; padding-bottom: 0; }
    .td-group > h4 { margin: 0 0 10px; }
    .td-group .td-tile, .td-group .td-preset, .td-group select, .td-group input[type="text"], .td-group textarea { background: var(--uui-color-surface); }
    .td-more { margin: 0; padding: 10px 12px; border-radius: 8px; background: var(--uui-color-surface-alt); line-height: 1.45; }
    .td-subtabs {
      display: flex; flex-wrap: wrap; gap: 4px; padding: 3px; margin-bottom: 12px;
      border: 1px solid var(--uui-color-border); border-radius: 10px; background: var(--uui-color-surface-alt);
    }
    .td-subtabs button {
      font: inherit; font-size: 12.5px; font-weight: 600; padding: 6px 12px; border: 0; border-radius: 7px;
      background: transparent; color: inherit; cursor: pointer;
    }
    .td-subtabs button[aria-selected="true"] {
      background: var(--uui-color-surface); box-shadow: 0 1px 2px rgba(0,0,0,.08);
    }
    .td-readability { border: 1px solid var(--uui-color-border); border-radius: 8px; padding: 0; background: var(--uui-color-surface-alt); }
    .td-readability > summary {
      cursor: pointer; list-style: none; padding: 10px 12px; font-size: 12.5px; font-weight: 600; color: var(--uui-color-text-alt);
    }
    .td-readability > summary::-webkit-details-marker { display: none; }
    .td-readability[open] > summary { border-bottom: 1px solid var(--uui-color-border); }
    .td-readability .td-checks { margin: 0; padding: 8px 10px 10px; }
    .td-mode button, .td-devices button, .td-segment button, .td-pill, .td-compare {
      font: inherit; padding: 7px 14px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); color: inherit; cursor: pointer;
    }
    .td-mode button[aria-pressed="true"], .td-devices button[aria-pressed="true"],
    .td-segment button[aria-pressed="true"], .td-pill[aria-pressed="true"], .td-compare[aria-pressed="true"] {
      background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); border-color: var(--uui-color-selected);
    }
    .td-mode { display: inline-flex; gap: 0; padding: 3px; border: 1px solid var(--uui-color-border); border-radius: 10px; background: var(--uui-color-surface-alt); }
    .td-mode button { border: 0; padding: 6px 14px; font-size: 13px; font-weight: 600; border-radius: 7px; background: transparent; }
    .td-mode button[aria-pressed="true"] { background: var(--uui-color-surface); color: var(--uui-color-text); border-color: transparent; box-shadow: 0 1px 2px rgba(0,0,0,.08); }
    .td-lock { margin-left: 4px; font-size: 11px; }
    
    fieldset { border: 0; margin: 0; padding: 0; min-width: 0; }
    fieldset:disabled { opacity: .55; }
    .td-help { color: var(--uui-color-text-alt); font-size: 12px; display: block; }
    .td-field { display: flex; flex-direction: column; gap: 6px; margin-bottom: 14px; }
    .td-label { font-weight: 600; font-size: 13px; }
    .td-row { display: flex; flex-wrap: wrap; gap: 6px; align-items: center; margin-bottom: var(--uui-size-space-3); }
    .td-colour { display: flex; gap: 6px; align-items: center; }
    .td-colour input[type="color"] { width: 44px; height: 36px; padding: 0; border: 1px solid var(--uui-color-border); border-radius: 6px; background: none; cursor: pointer; }
    input[type="text"], select, textarea, form input { font: inherit; padding: 6px 8px; border: 1px solid var(--uui-color-border); border-radius: 6px; background: var(--uui-color-surface); color: inherit; }
    .td-hex { width: 110px; font-family: monospace; }
    select { width: 100%; }
    textarea { width: 100%; box-sizing: border-box; font-family: monospace; font-size: 12px; }
    button { font: inherit; }
    .td-link { background: none; border: 0; color: var(--uui-color-interactive); text-decoration: underline; cursor: pointer; padding: 0 4px; }
    .td-tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(62px, 1fr)); gap: 6px; }
    /* Choices without a picture are compact pills; Default shows what it means inline. */
    .td-tiles--text { display: flex; flex-wrap: wrap; }
    .td-tiles--text .td-tile { flex-direction: row; gap: 4px; padding: 7px 12px; border-radius: 8px; font-size: 12.5px; }
    .td-tiles--text .td-default-mark { font-size: 13px; line-height: 1; }
    .td-tiles--text .td-tile--default .td-help { font-size: 11px; }
    .td-tiles--text .td-tile--default .td-help::before { content: "· "; }
    .td-tile { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 5px; padding: 8px 4px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); cursor: pointer; font-size: 11.5px; text-align: center; color: inherit; }
    .td-tile:hover { border-color: var(--uui-color-border-emphasis); }
    .td-tile[aria-pressed="true"] { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); background: color-mix(in srgb, var(--uui-color-selected) 6%, var(--uui-color-surface)); }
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
    .td-presets--grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    h4 { font-size: 11px; font-weight: 700; text-transform: uppercase; letter-spacing: .08em; color: var(--uui-color-text-alt); }
    .td-section-head { display: flex; align-items: baseline; justify-content: space-between; gap: 8px; }
    .td-tile:focus-visible, .td-preset:focus-visible, .td-link:focus-visible, .td-motion-demo:focus-visible {
      outline: 2px solid var(--uui-color-focus); outline-offset: 2px;
    }
    .td-visual { display: contents; }
    .td-tile--default { color: var(--uui-color-text-alt); }
    .td-tile--default .td-help { font-size: 10px; line-height: 1.2; }
    .td-default-mark { font-size: 16px; line-height: 22px; }
    .td-lifted { background: var(--uui-color-surface); }
    .td-body { font-family: var(--uui-font-family), sans-serif; font-size: 18px; }
    .td-lines { display: flex; flex-direction: column; width: 40px; }
    .td-lines span { display: block; height: 4px; background: var(--uui-color-border-emphasis); border-radius: 2px; }
    .td-pad, .td-phone, .td-gutter { display: block; border: 1px solid var(--uui-color-border); border-radius: 4px; box-sizing: border-box; }
    .td-pad { width: 42px; }
    .td-phone { width: 20px; height: 32px; }
    .td-gutter { width: 52px; height: 26px; display: flex; }
    .td-pad span, .td-phone span, .td-gutter span { display: block; height: 100%; min-height: 6px; background: var(--uui-color-border-emphasis); border-radius: 2px; flex: 1; }
    .td-cols { display: flex; width: 46px; }
    .td-cols span { flex: 1; height: 18px; background: var(--uui-color-border-emphasis); border-radius: 2px; }
    .td-align { display: flex; flex-direction: column; gap: 3px; width: 46px; }
    .td-align span { display: block; height: 5px; width: 60%; background: var(--uui-color-border-emphasis); border-radius: 2px; }
    .td-align span + span { width: 85%; height: 3px; }
    .td-motion-demo {
      font: inherit; padding: 16px; border: 1px solid var(--uui-color-border); border-radius: 10px; background: var(--uui-color-surface);
      box-shadow: 0 1px 3px rgba(0,0,0,.08); cursor: pointer; text-align: left;
      transition: transform var(--td-duration) var(--td-easing), box-shadow var(--td-duration) var(--td-easing);
    }
    .td-motion-demo:hover, .td-motion-demo:focus-visible { transform: translateY(var(--td-lift)); box-shadow: 0 10px 24px rgba(0,0,0,.14); }
    @media (prefers-reduced-motion: reduce) { .td-motion-demo { transition: none; } }
    .td-preset { display: grid; gap: 4px; text-align: left; padding: 10px 12px; border: 1px solid var(--uui-color-border); border-radius: 10px; background: var(--uui-color-surface); cursor: pointer; }
    .td-preset[aria-pressed="true"] { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); }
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
    .td-preview { display: flex; flex-direction: column; min-height: 0; min-width: 0; overflow: hidden; background:
      linear-gradient(180deg, #eef1f6 0%, #e4e8ef 100%); }
    .td-toolbar { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 10px 12px; border-bottom: 1px solid var(--uui-color-border); background: var(--uui-color-surface); }
    .td-page { flex: 1 1 200px; }
    .td-devices { display: inline-flex; gap: 4px; }
    .td-open { color: var(--uui-color-interactive); font-size: 12.5px; }
    .td-stage { flex: 1; position: relative; overflow: hidden; display: flex; justify-content: center; align-items: flex-start; padding: 12px; min-height: 0; }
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
