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
import "@umbraco-cms/backoffice/media";
import type { UmbInputMediaElement } from "@umbraco-cms/backoffice/media";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { serverErrorMessage } from "../api/starter-kit.api.js";
import {
  fetchThemeDesignerOptions,
  fetchThemeFontFile,
  requestThemePreview,
  type ThemeDesignerContrast,
  type ThemeDesignerOptions,
  type ThemeDesignerPreview,
} from "../api/theme-designer.api.js";
import {
  applyPreset,
  BREAKPOINT_PRESETS,
  CORNER_PREVIEW,
  essentialsChecklist,
  extractPalette,
  FONT_PAIRINGS,
  hasOverrides,
  isLocked,
  LOGO_SIZES,
  MOTION_INTENSITIES,
  motionIntensity,
  motionPreview,
  normalizeHex,
  previewUrl,
  resetSection,
  sectionSummary,
  setBreakpoints,
  setLogo,
  setMotion,
  setOptional,
  setSpacing,
  SHADOW_PREVIEW,
  toRecipe,
  type DesignerSection,
  type Motion,
  type Panel,
  type RecipeButtonStyle,
  type RecipeFont,
  type RecipeFontFile,
  type RecipeScheme,
  type RecipeTextStyle,
  SOFT_STYLE_LIMIT,
  MAX_CUSTOM_SCHEMES,
  allocateButtonStyleId,
  allocateContentStyleId,
  BUTTON_DEFAULT_ID,
  CONTENT_DEFAULT_ID,
  ensureDefaultButtonStyles,
  ensureDefaultContentStyles,
  idFromName,
  type RecipeFooterAppearance,
  type RecipeHeaderAppearance,
  type ResettableSection,
  type Spacing,
  type ThemeRecipe,
} from "../shared/theme-designer.js";
import {
  checklistProgress,
  trackThemeDesigner,
} from "../shared/theme-designer-telemetry.js";
import {
  controlStyles,
  loadFontSpecimens,
  optionGrid,
  segmented,
  specimenPicker,
  stopSlider,
  swatchPicker,
  type InheritChoice,
  type Swatch,
  type SwatchGroup,
  type VisualOption,
} from "../shared/visual-controls.js";
import {
  chromePreviewStyles,
  footerColours,
  footerMock,
  headerColours,
  headerMock,
  type ChromePalette,
  type FooterRegion,
  type HeaderRegion,
} from "../shared/chrome-preview.js";
import { BUILT_IN_BUTTONS, buttonLookCss, findButtonLook } from "../shared/button-look.js";

type Section = DesignerSection | "schemes" | "buttons" | "textStyles";
type Device = "desktop" | "tablet" | "mobile";
type Option = readonly [string, string, TemplateResult | typeof nothing];

const DEVICE_WIDTH: Record<Device, number> = { desktop: 1280, tablet: 820, mobile: 390 };
/** Keep the stored preference compatible with earlier Theme Designer versions. */
const ADVANCED_MODE_KEY = "umbfy.themeDesigner.advanced";
const PANEL_TITLES: Record<Section, string> = {
  start: "Starting look",
  colors: "Brand colours",
  schemes: "Colour schemes",
  backgrounds: "Page & surfaces",
  buttons: "Button styles",
  textStyles: "Text styles",
  headerChrome: "Header colours",
  footerChrome: "Footer colours",
  fonts: "Fonts",
  type: "Body & headings",
  spacing: "Space",
  shape: "Corners & buttons",
  layout: "Size & width",
  breakpoints: "Breakpoints",
  motion: "Motion & transitions",
  advanced: "CSS & developer",
  locks: "Editor permissions",
};

/** Lock names: spacing / breakpoints refine layout; backgrounds sit with colours. */
const LOCK_TITLES: Record<Panel, string> = {
  colors: "Brand colours, schemes, backgrounds & reusable styles",
  fonts: "Fonts",
  type: "Text",
  shape: "Borders & shadows",
  layout: "Containers, layout, spacing & breakpoints",
  motion: "Animations & transitions",
  advanced: "Developer settings",
};

const HINTS: Record<Section, string> = {
  start: "Pick a starting look, then make it yours",
  colors: "Main brand colours — keep it simple",
  schemes: "Reusable backgrounds with matching text and links",
  backgrounds: "Light, warm, cool or tinted page surfaces",
  buttons: "Reusable button styles editors pick on buttons",
  textStyles: "Reusable heading and paragraph styles",
  headerChrome: "Bar, links, dropdown, sticky bar and header button",
  footerChrome: "Footer, text, links, bottom bar and newsletter",
  fonts: "Pairings that look good together — or pick each font",
  type: "Body size and heading scale",
  spacing: "How airy or compact the site feels",
  shape: "Soft or sharp corners, button shape and capitals",
  layout: "How wide the content sits and how large the logo is",
  breakpoints: "When layouts switch between phone, tablet and desktop",
  motion: "Transitions and hover effects for sections",
  advanced: "Custom CSS, import and export",
  locks: "What editors may change",
};

/** Essentials-only nav: jobs first, registries behind All settings. */
const ESSENTIALS_GROUPS: ReadonlyArray<{ title: string; sections: Section[] }> = [
  { title: "Start here", sections: ["start"] },
  { title: "Brand", sections: ["colors", "backgrounds"] },
  { title: "Fonts", sections: ["fonts"] },
  { title: "Size & space", sections: ["layout", "spacing"] },
  { title: "Corners & buttons", sections: ["shape"] },
];

const CHECKLIST_DISMISS_KEY = "umbfy.themeDesigner.checklistDismissed";

const RESETTABLE: Partial<Record<Section, ResettableSection>> = {
  type: "type",
  spacing: "spacing",
  shape: "shape",
  layout: "layout",
  motion: "motion",
  breakpoints: "breakpoints",
};

/** The lock that protects a designer section. */
const lockOf = (section: Exclude<Section, "start" | "locks">): Panel =>
  section === "spacing" || section === "breakpoints" ? "layout"
  : section === "schemes" || section === "buttons" || section === "textStyles" || section === "backgrounds"
    || section === "headerChrome" || section === "footerChrome"
    ? "colors"
  : section;

/** THEME-R02/R03/R04 Theme Designer navigation. */
const SECTION_GROUPS: ReadonlyArray<{ title: string; sections: Section[] }> = [
  { title: "01. General", sections: ["start"] },
  { title: "02. Colours", sections: ["colors", "schemes", "backgrounds"] },
  { title: "03. Typography", sections: ["fonts", "type"] },
  { title: "04. Text styles", sections: ["textStyles"] },
  { title: "05. Button styles", sections: ["buttons"] },
  { title: "06. Header", sections: ["headerChrome"] },
  { title: "07. Footer", sections: ["footerChrome"] },
  { title: "08. Shape & motion", sections: ["shape", "motion"] },
  { title: "09. Layout & responsive", sections: ["layout", "spacing", "breakpoints"] },
  { title: "10. Advanced", sections: ["advanced", "locks"] },
];

const SEARCH_TERMS: Partial<Record<Section, string>> = {
  colors: "primary secondary accent dark mode text heading hover link contrast",
  schemes: "palette background foreground muted link border",
  backgrounds: "page background surface dark footer warm cool tinted",
  fonts: "heading body family google self hosted pairing",
  type: "size weight line height tracking letter paragraph uppercase",
  textStyles: "heading paragraph gradient display caption eyebrow",
  spacing: "padding gap gutter mobile density whitespace rhythm sizing",
  shape: "radius rounded border cards images inputs dropdown shadow",
  layout: "container width full fluid logo alignment",
  breakpoints: "responsive tablet desktop phone mobile wide rem media query",
  buttons: "cta filled outline ghost link size shape weight uppercase",
  headerChrome: "navigation header sticky dropdown logo cta",
  footerChrome: "footer newsletter bottom bar links",
  motion: "animation transition speed easing hover lift",
  advanced: "token variable override custom font import export json",
  locks: "lock permission administrator access",
};

const title = (v: string) => v[0].toUpperCase() + v.slice(1).replace("-", " ");

/** Font filter chips of the font pickers. */
const FONT_FILTERS = [
  { value: "all", label: "All" },
  { value: "system", label: "No download" },
  { value: "sans", label: "Sans" },
  { value: "serif", label: "Serif" },
  { value: "display", label: "Display" },
  { value: "mono", label: "Mono" },
  { value: "custom", label: "Your fonts" },
];

/** Fallback stacks a custom font can sit on (the server has the same list). */
const CUSTOM_FONT_CATEGORIES = [
  { value: "sans", label: "Sans" },
  { value: "serif", label: "Serif" },
  { value: "display", label: "Display" },
  { value: "mono", label: "Mono" },
];

const CUSTOM_FONT_WEIGHTS = [100, 200, 300, 400, 500, 600, 700, 800, 900];

/** The fallback each category sits on, for the editor's own specimens (the server has the real stacks). */
const FALLBACK_SAMPLE: Record<string, string> = {
  sans: "system-ui, sans-serif",
  serif: "ui-serif, Georgia, serif",
  display: "system-ui, sans-serif",
  mono: "ui-monospace, Menlo, monospace",
};

/** Up to this many files per custom font (the server keeps the first eight). */
const MAX_FONT_FILES = 8;

const FONT_SAMPLE: Record<"heading" | "body", string> = {
  heading: "Heading looks like this",
  body: "Body text for paragraphs and buttons.",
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
  @state() private _search = "";
  @state() private _advanced = (() => {
    try {
      return globalThis.localStorage?.getItem(ADVANCED_MODE_KEY) === "1";
    } catch {
      return false;
    }
  })();
  @state() private _device: Device = "desktop";
  @state() private _page?: string;
  @state() private _frameSrc?: string;
  @state() private _compare = false;
  @state() private _error?: string;
  @state() private _logoColours: string[] = [];
  @state() private _importText = "";
  @state() private _scale = 1;
  @state() private _fontSearch: Record<"heading" | "body", string> = { heading: "", body: "" };
  @state() private _fontFilter: Record<"heading" | "body", string> = { heading: "all", body: "all" };
  /** Why the last font file could not be used (e.g. it was a .ttf), per role. */
  @state() private _fontError: Record<"heading" | "body", string | undefined> = { heading: undefined, body: undefined };
  @state() private _headerRegion: HeaderRegion = "bar";
  @state() private _footerRegion: FooterRegion = "footer";
  @state() private _checklistDismissed = (() => {
    try {
      return globalThis.localStorage?.getItem(CHECKLIST_DISMISS_KEY) === "1";
    } catch {
      return false;
    }
  })();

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
  /** Avoid re-firing checklist-complete for the same session. */
  #checklistCompleteTracked = false;
  /** Uploaded font files already declared to the backoffice document, so specimens render in them. */
  #loadedFontFiles = new Set<string>();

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
    this.#trackChecklistProgress();
  }

  #mode(): "essentials" | "all" {
    return this._advanced ? "all" : "essentials";
  }

  #trackChecklistProgress(): void {
    if (this._checklistDismissed || this.#checklistCompleteTracked) return;
    const progress = checklistProgress(essentialsChecklist(this._recipe));
    if (!progress.complete) return;
    this.#checklistCompleteTracked = true;
    trackThemeDesigner({
      action: "checklist-complete",
      mode: this.#mode(),
      checklistDone: progress.done,
      checklistTotal: progress.total,
    });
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
    trackThemeDesigner({ action: "preview-device", mode: this.#mode(), device });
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
      if (check.field === "colors.heading") r.colors.heading = colour;
      if (check.field === "colors.linkHover") r.colors.linkHover = colour;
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
        <nav class="td-nav" aria-label="Theme settings">
          <div class="td-head">
            <strong class="td-title">Theme Designer</strong>
            <p class="td-help">Pick a look, tune brand colours and fonts — see it live on your pages.</p>
            ${this._advanced
              ? html`<label class="td-search">
                  <span class="td-label">Find settings</span>
                  <input type="search" placeholder="Try colours, buttons or spacing"
                    .value=${this._search} @input=${(e: Event) => { this._search = (e.target as HTMLInputElement).value; }} />
                </label>`
              : nothing}
          </div>
          ${this.#navigation()}
        </nav>
        <aside class="td-panel" aria-label="Selected theme settings">
          <div class="td-head">
            <div class="td-mode" role="group" aria-label="Settings detail level">
              <button type="button" aria-pressed=${!this._advanced} @click=${() => this.#setAdvanced(false)}>Essentials</button>
              <button type="button" aria-pressed=${this._advanced} @click=${() => this.#setAdvanced(true)}>All settings</button>
            </div>
            <p class="td-help">${this._advanced
              ? "Style libraries, header/footer colours and developer tools."
              : "Brand colours, fonts and spacing. Choose All settings for more control."}</p>
            ${this.#checklist()}
            ${this.#contrastSummary()}
          </div>
          ${this._error ? html`<p class="td-error" role="alert">${this._error}</p>` : nothing}
          ${this.#settingsPanel()}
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
                  : this._page
                    ? "Loading preview…"
                    : "No page available to preview yet."}</p>`}
          </div>
        </section>
      </div>
    `;
  }

  #checklist(): TemplateResult | typeof nothing {
    if (this._advanced || this._checklistDismissed) return nothing;
    const items = essentialsChecklist(this._recipe);
    if (items.every((item) => item.done)) return nothing;
    return html`<div class="td-checklist" role="status">
      <div class="td-checklist-head">
        <strong>Get started</strong>
        <button type="button" class="td-link" @click=${() => this.#dismissChecklist()}>Hide</button>
      </div>
      <ol>
        ${items.map((item) => html`<li class=${item.done ? "done" : ""}>
          <span aria-hidden="true">${item.done ? "✓" : "○"}</span> ${item.label}
        </li>`)}
        <li><span aria-hidden="true">○</span> Save &amp; publish · set as site theme under Settings › Design</li>
      </ol>
    </div>`;
  }

  #dismissChecklist(): void {
    this._checklistDismissed = true;
    const progress = checklistProgress(essentialsChecklist(this._recipe));
    trackThemeDesigner({
      action: "checklist-dismiss",
      mode: this.#mode(),
      checklistDone: progress.done,
      checklistTotal: progress.total,
    });
    try {
      globalThis.localStorage?.setItem(CHECKLIST_DISMISS_KEY, "1");
    } catch {
      /* private mode */
    }
  }

  #summary(section: Section): string {
    if (section === "schemes") return `${this._recipe.palette?.schemes?.length ?? 0} custom schemes`;
    if (section === "buttons") {
      const n = ensureDefaultButtonStyles(this._recipe.buttons).styles.filter((s) => s.id !== BUTTON_DEFAULT_ID).length;
      return `${n} custom style${n === 1 ? "" : "s"}`;
    }
    if (section === "textStyles") {
      const n = ensureDefaultContentStyles(this._recipe.text).styles.filter((s) => s.id !== CONTENT_DEFAULT_ID).length;
      return `${n} custom style${n === 1 ? "" : "s"}`;
    }
    if (section === "headerChrome") return this._recipe.header ? "Custom header palette" : "Default";
    if (section === "footerChrome") return this._recipe.footer ? "Custom footer palette" : "Default";
    const preset = this._options?.presets.find((p) => p.id === this._recipe.basedOn)?.name;
    const fontName = (id: string) => this._options?.fonts.find((f) => f.id === id)?.name ?? id.replace(/^[a-z]+:/, "");
    return sectionSummary(this._recipe, section, fontName, preset);
  }

  #navigation(): TemplateResult {
    const available = this.#sections();
    const query = this._search.trim().toLocaleLowerCase();
    const source = this._advanced ? SECTION_GROUPS : ESSENTIALS_GROUPS;
    const groups = source.map((group) => ({
      ...group,
      sections: group.sections.filter((section) => available.includes(section)
        && (!query || `${PANEL_TITLES[section]} ${HINTS[section]} ${SEARCH_TERMS[section] ?? ""}`.toLocaleLowerCase().includes(query))),
    })).filter((group) => group.sections.length > 0);
    return html`
      ${groups.map((group) => html`<div class="td-nav-group">
        <h3>${group.title}</h3>
        ${group.sections.map((section) => {
          const canManage = this._options?.canManageLocks ?? false;
          const locked = section !== "start" && section !== "locks"
            && (isLocked(this._recipe, lockOf(section), canManage)
              || (section === "buttons" && isLocked(this._recipe, "shape", canManage)));
          return html`<button type="button" class="td-nav-item" aria-current=${this._section === section ? "true" : "false"}
            @click=${() => this.#openSection(section)}>
            <span>${PANEL_TITLES[section]}${locked ? html`<span class="td-lock" aria-label="Locked by an administrator">🔒</span>` : nothing}</span>
            <small>${this.#summary(section)}</small>
          </button>`;
        })}
      </div>`)}
      ${groups.length === 0 ? html`<p class="td-help" role="status">No matching sections. Try another word or choose All settings.</p>` : nothing}
    `;
  }

  #settingsPanel(): TemplateResult {
    const section = this._section;
    const resettable = RESETTABLE[section];
    const changed = resettable ? hasOverrides(this._recipe, resettable) : false;
    const locked = section !== "start" && section !== "locks"
      && isLocked(this._recipe, lockOf(section), this._options?.canManageLocks ?? false);
    return html`<section class="td-settings" aria-labelledby="td-settings-title">
      <div class="td-settings-heading">
        <h2 id="td-settings-title">${PANEL_TITLES[section]}</h2>
        <p class="td-help">${HINTS[section]}</p>
        ${resettable && changed ? html`<button type="button" class="td-link" ?disabled=${locked}
          @click=${() => this.#update((r) => resetSection(r, resettable))}>Reset adjustments to defaults</button>` : nothing}
      </div>
      ${this.#renderSection(section)}
    </section>`;
  }

  #openSection(section: Section): void {
    this._section = section;
    trackThemeDesigner({ action: "section", mode: this.#mode(), section });
  }

  #setAdvanced(on: boolean): void {
    this._advanced = on;
    trackThemeDesigner({ action: "mode", mode: on ? "all" : "essentials" });
    try {
      globalThis.localStorage?.setItem(ADVANCED_MODE_KEY, on ? "1" : "0");
    } catch {
      /* private mode / blocked storage */
    }
    if (!on) {
      const essentials = new Set(ESSENTIALS_GROUPS.flatMap((g) => g.sections));
      if (!essentials.has(this._section)) this._section = "start";
      this._search = "";
    }
  }

  #sections(): Section[] {
    if (!this._advanced) {
      return ESSENTIALS_GROUPS.flatMap((g) => g.sections);
    }
    const sections: Section[] = [
      "start", "colors", "schemes", "fonts", "type", "textStyles",
      "layout", "spacing", "buttons", "headerChrome", "footerChrome",
      "shape", "backgrounds", "breakpoints", "motion", "advanced",
    ];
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

  #renderSection(section: Section): TemplateResult {
    const locked = (panel: Panel) => isLocked(this._recipe, panel, this._options?.canManageLocks ?? false);
    const lockedNote = html`<p class="td-locked" role="note">🔒 An administrator locked this part of the theme.</p>`;
    switch (section) {
      case "start":
        return this.#startSection();
      case "locks":
        return this.#locksSection();
      case "buttons":
        return html`
          <p class="td-help">The default button shape and capitals are under
            <button type="button" class="td-link" @click=${() => this.#openSection("shape")}>Corners &amp; buttons</button>.</p>
          ${locked("colors") ? lockedNote : nothing}
          <fieldset ?disabled=${locked("colors")} aria-label="Reusable button styles">${this.#buttonStylesGroup()}</fieldset>
        `;
      default: {
        const panel = lockOf(section);
        const body =
          section === "colors" ? this.#colorsSection()
          : section === "schemes" ? this.#schemesGroup()
          : section === "backgrounds" ? this.#backgroundsSection()
          : section === "breakpoints" ? this.#breakpointsSection()
          : section === "textStyles" ? this.#textStylesGroup()
          : section === "headerChrome" ? this.#headerChromeSection()
          : section === "footerChrome" ? this.#footerChromeSection()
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
      ${this.#group("Start from a look", html`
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
    return html`
      ${this.#group("Brand colours", html`
      ${this.#colour("Main colour", "Buttons, links and highlights.", c.primary, (v) => this.#setColour("primary", v ?? "#2563EB"), false)}
      ${this.#colour("Second colour", "Optional. Leave on Auto to derive it from the main colour.", c.secondary, (v) => this.#setColour("secondary", v), true, "secondary")}
      ${this.#colour("Accent", "Optional. Small highlights such as eyebrows and icons.", c.accent, (v) => this.#setColour("accent", v), true, "accent")}
      ${this.#colour("Main colour hover", "Optional. Leave on Auto for a slightly darker (or lighter) shade of the main colour.", c.primaryHover, (v) => this.#setColour("primaryHover", v), true, "primaryHover")}`)}
      ${this.#group("Text & links", html`
      ${this.#colour("Headings", "Optional. Leave on Auto to match body text.", c.heading, (v) => this.#setColour("heading", v), true, "heading")}
      ${this._advanced
        ? html`
            ${this.#colour("Text", "Leave on Auto: we pick the most readable near-black for your brand.", c.text, (v) => this.#setColour("text", v), true, "text")}
            ${this.#colour("Link hover", "Optional. Colour of links when hovered.", c.linkHover, (v) => this.#setColour("linkHover", v), true, "linkHover")}`
        : html`<p class="td-help">Page background and dark sections are under
            <button type="button" class="td-link" @click=${() => (this._section = "backgrounds")}>Page &amp; surfaces</button>.
            Link hover is under All settings.</p>`}`)}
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
    return html`${this.#brandColoursBody()}${this.#contrastList()}`;
  }

  #backgroundsSection(): TemplateResult {
    const c = this._recipe.colors;
    const backgrounds: Array<[string, string, string]> = [
      ["white", "White", "#FFFFFF"],
      ["warm", "Warm", "#FFFBF5"],
      ["cool", "Cool", "#F8FAFC"],
      ["tinted", "Tinted", `color-mix(in srgb, ${c.primary} 6%, white)`],
    ];
    return html`
      ${this.#group("Page background", html`
      ${swatchPicker({
        label: "Page background", value: c.background, custom: true,
        groups: [{ kind: "colour", swatches: backgrounds.map(([id, label, swatch]) => ({ value: id, label, background: swatch })) }],
        onChange: (v) => this.#setColour("background", v ?? "white"),
      })}`)}
      ${this.#group("Dark surfaces", html`
      ${this.#colour("Dark sections & footer", "Background of dark sections and the footer. Leave on Auto to derive from the brand.", c.dark, (v) => this.#setColour("dark", v), true, "dark")}
      <p class="td-help">Reusable colour schemes (with matching text) are under
        <button type="button" class="td-link" @click=${() => (this._section = "schemes")}>Colour schemes</button>.
        Gradient text styles are under
        <button type="button" class="td-link" @click=${() => (this._section = "textStyles")}>Text styles</button>.</p>`)}
    `;
  }

  #breakpointsSection(): TemplateResult {
    const active = this._recipe.breakpoints?.preset ?? null;
    const effective = BREAKPOINT_PRESETS.find((p) => p.id === (active ?? "standard")) ?? BREAKPOINT_PRESETS[1];
    return html`
      ${this.#group("Scale", html`
      <p class="td-help">Choose when layouts switch between phone, tablet and desktop. Theme-generated spacing
        media queries follow this scale. The shared site stylesheet still uses the standard 40 / 64 rem steps for most component layout.</p>
      <div class="td-field">
        <div class="td-presets td-presets--grid" role="group" aria-label="Breakpoint scale">
          <button type="button" class="td-preset" aria-pressed=${active == null}
            @click=${() => this.#update((r) => setBreakpoints(r, null))}>
            <strong>Default</strong><span class="td-help">Same as Standard — inherit design-system values.</span>
          </button>
          ${BREAKPOINT_PRESETS.map((p) => html`<button type="button" class="td-preset" aria-pressed=${active === p.id}
              @click=${() => this.#update((r) => setBreakpoints(r, p.id))}>
            <strong>${p.name}</strong><span class="td-help">${p.help}</span>
          </button>`)}
        </div>
      </div>`)}
      ${this.#group("Effective widths", html`
      ${this.#breakpointRuler(effective)}
      <ul class="td-overrides">
        <li><code>tablet</code> ≥ <code>${effective.tablet}</code></li>
        <li><code>desktop</code> ≥ <code>${effective.desktop}</code></li>
        <li><code>wide</code> ≥ <code>${effective.wide}</code></li>
      </ul>
      <p class="td-help">Preview widths (Desktop / Tablet / Phone in the toolbar) stay fixed so you can compare layouts quickly.</p>`)}
    `;
  }

  /** Where the layouts switch, on a 0–1600px ruler. */
  #breakpointRuler(bp: { tablet: string; desktop: string; wide: string }): TemplateResult {
    const px = (rem: string) => Math.round(parseFloat(rem) * 16);
    const at = (rem: string) => `${Math.min(100, (px(rem) / 1600) * 100)}%`;
    return html`<div class="td-ruler" aria-hidden="true">
      <span class="td-ruler-zone">Phone</span>
      ${(["tablet", "desktop", "wide"] as const).map((k) => html`<span class="td-ruler-mark" style=${`left:${at(bp[k])}`}><b>${title(k)}</b>${px(bp[k])}px</span>`)}
    </div>`;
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
      <p class="td-help">Named backgrounds with matching text and links — always readable. Built-in schemes follow your brand;
        add your own below. Editors pick a pack on blocks instead of raw colours.</p>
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
  #buttonDefaults(): TemplateResult {
    const s = this._recipe.shape;
    const primary = this._recipe.colors.primary;
    const buttonRadius: Record<string, string> = { square: "0", rounded: "8px", pill: "999px" };
    return html`
      ${this.#group("Buttons", html`
      ${this.#choice("Buttons", s.buttons, (["square", "rounded", "pill"] as const).map((v) => [
        v, title(v), html`<span class="td-button" style="border-radius:${buttonRadius[v]};background:${primary}"></span>`,
      ]), (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, buttons: v as ThemeRecipe["shape"]["buttons"] } })))}
      ${this.#choice("Button text", s.buttonCase, [
        ["normal", "Normal", nothing],
        ["uppercase", "CAPITALS", nothing],
      ], (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, buttonCase: v as ThemeRecipe["shape"]["buttonCase"] } })))}`)}
    `;
  }

  #buttonStylesGroup(): TemplateResult {
    const registry = ensureDefaultButtonStyles(this._recipe.buttons);
    const styles = registry.styles;
    const schemes = this._preview?.schemes ?? [];
    const customCount = styles.filter((s) => s.id !== BUTTON_DEFAULT_ID).length;
    const setRegistry = (nextStyles: RecipeButtonStyle[], nextId: number) =>
      this.#update((r) => ({ ...r, buttons: { styles: nextStyles, nextId } }));
    const patch = (index: number, change: Partial<RecipeButtonStyle>) => {
      const next = styles.map((s, i) => (i === index ? { ...s, ...change } : s));
      setRegistry(next, registry.nextId);
    };
    return this.#group("Your button styles", html`
      <p class="td-help">Primary, Secondary, Outline, Ghost, Text link and Destructive are always available.
        Name your own looks below — editors pick them on buttons. <strong>Default</strong> cannot be deleted.</p>
      ${styles.map((style, index) => {
        const isDefault = style.id === BUTTON_DEFAULT_ID;
        const lookCss = (state: "normal" | "hover") => buttonLookCss(style, schemes, state, this._recipe.shape.buttons);
        const mini = (change: Partial<RecipeButtonStyle>) =>
          html`<span class="td-btn-preview td-btn-preview--small" style=${buttonLookCss({ ...style, ...change }, schemes, "normal", this._recipe.shape.buttons)}>Aa</span>`;
        const themeShape = this._recipe.shape.buttons;
        return html`<div class="td-look-card">
          <div class="td-style-name">
            <input type="text" aria-label="Button style name" .value=${style.name} maxlength="40"
              @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
            ${!isDefault ? html`<span class="td-id-chip" title="Technical id">${style.id}</span>` : html`<span class="td-id-chip">Default</span>`}
          </div>
          <div class="td-twin" aria-label="Normal and hover preview">
            <span class="td-twin-item"><small>Normal</small><span class="td-btn-preview" style=${lookCss("normal")}>${style.name}</span></span>
            <span class="td-twin-item"><small>Hover</small><span class="td-btn-preview" style=${lookCss("hover")}>${style.name}</span></span>
          </div>
          <div class="td-card-fields">
          ${optionGrid({ label: "Kind", value: style.base, onChange: (v) => patch(index, { base: (v ?? "solid") as RecipeButtonStyle["base"] }),
            options: ([["solid", "Filled"], ["outline", "Outline"], ["ghost", "Ghost"], ["link", "Text link"]] as const).map(([v, l]) => ({ value: v, label: l, visual: mini({ base: v }) })) })}
          ${swatchPicker({ label: "Colour scheme", help: "Fill and label of a filled button; hover tint of the others.", value: style.scheme,
            groups: [{ kind: "scheme", swatches: this.#schemeSwatches() }], onChange: (v) => { if (v) patch(index, { scheme: v }); } })}
          ${optionGrid({ label: "Shape", value: style.shape, inherit: { detail: title(themeShape) }, onChange: (v) => patch(index, { shape: v as RecipeButtonStyle["shape"] }),
            options: (["square", "rounded", "pill"] as const).map((v) => ({ value: v, label: title(v), visual: mini({ shape: v, base: "solid" }) })) })}
          ${optionGrid({ label: "Size", value: style.size, inherit: { detail: "Normal" }, onChange: (v) => patch(index, { size: v as RecipeButtonStyle["size"] }),
            options: (["compact", "normal", "roomy"] as const).map((v) => ({ value: v, label: title(v), visual: html`<span class="td-size" style=${`padding:${v === "compact" ? "2px 6px" : v === "normal" ? "4px 10px" : "7px 14px"}`}></span>` })) })}
          ${optionGrid({ label: "Letters", value: style.case, inherit: { detail: this._recipe.shape.buttonCase === "uppercase" ? "CAPITALS" : "As typed" }, onChange: (v) => patch(index, { case: v as RecipeButtonStyle["case"] }),
            options: [{ value: "normal", label: "As typed", visual: html`<span class="td-aa td-body">Aa</span>` }, { value: "uppercase", label: "Capitals", visual: html`<span class="td-aa td-body">AA</span>` }] })}
          ${optionGrid({ label: "Weight", value: style.weight, inherit: { detail: "Semibold" }, onChange: (v) => patch(index, { weight: v as RecipeButtonStyle["weight"] }),
            options: ([["regular", "Regular", 400], ["semibold", "Semibold", 600], ["bold", "Bold", 700]] as const).map(([v, l, w]) => ({ value: v, label: l, visual: html`<span class="td-aa td-body" style=${`font-weight:${w}`}>Aa</span>` })) })}
          </div>
          ${isDefault ? nothing : html`<button type="button" class="td-link" @click=${() => {
            const next = styles.filter((_, i) => i !== index);
            setRegistry(next, registry.nextId);
          }}>Remove</button>`}
        </div>`;
      })}
      ${styles.length < SOFT_STYLE_LIMIT
        ? html`<button type="button" class="td-pill" @click=${() => {
            const taken = styles.map((s) => s.id);
            const { id, nextId } = allocateButtonStyleId(registry.nextId, taken);
            const def = styles.find((s) => s.id === BUTTON_DEFAULT_ID)!;
            const name = `Button ${customCount + 1}`;
            const { id: _drop, name: _n, ...clone } = def;
            setRegistry([...styles, { ...clone, id, name }], nextId);
          }}>+ Add a button style</button>`
        : html`<p class="td-help">Soft limit of ${SOFT_STYLE_LIMIT} styles in this registry (including Default).</p>`}`);
  }

  // SK-08.14: named heading / paragraph styles (size role + optional scheme or gradient background).
  #textStylesGroup(): TemplateResult {
    const registry = ensureDefaultContentStyles(this._recipe.text);
    const styles = registry.styles;
    const customCount = styles.filter((s) => s.id !== CONTENT_DEFAULT_ID).length;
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
    const roleSize = (role: string | null | undefined) =>
      ({ "type.display-xl": "1.9rem", "type.display-l": "1.7rem", "type.h1": "1.5rem", "type.h2": "1.3rem", "type.h3": "1.15rem",
        "type.h4": "1.05rem", "type.h5": "0.95rem", "type.body-large": "1.05rem", "type.body": "0.95rem", "type.body-small": "0.85rem",
        "type.caption": "0.78rem", "type.label": "0.75rem" } as Record<string, string>)[role ?? ""] ?? "1rem";
    const setRegistry = (nextStyles: RecipeTextStyle[], nextId: number) =>
      this.#update((r) => ({ ...r, text: { styles: nextStyles, nextId } }));
    const patch = (index: number, change: Partial<RecipeTextStyle>) => {
      const next = styles.map((s, i) => (i === index ? { ...s, ...change } : s));
      setRegistry(next, registry.nextId);
    };
    return this.#group("Your text styles", html`
      <p class="td-help">Named heading and paragraph looks. Editors pick them on blocks instead of setting each value again.
        <strong>Default</strong> cannot be deleted.</p>
      ${styles.map((style, index) => {
        const isDefault = style.id === CONTENT_DEFAULT_ID;
        const scheme = schemes.find((s) => s.id === (style.gradientFrom || style.scheme));
        const end = schemes.find((s) => s.id === style.gradientTo);
        const bg = style.gradientFrom && style.gradientTo
          ? `linear-gradient(${style.gradientAngle ?? 135}deg, ${scheme?.background ?? "#2563EB"}, ${end?.background ?? "#0F172A"})`
          : scheme?.background ?? "var(--uui-color-surface-alt)";
        const fg = scheme?.foreground ?? "inherit";
        const size = roleSize(style.roleId);
        return html`<div class="td-look-card">
          <div class="td-style-name">
            <input type="text" aria-label="Text style name" .value=${style.name} maxlength="40"
              @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
            ${!isDefault ? html`<span class="td-id-chip" title="Technical id">${style.id}</span>` : html`<span class="td-id-chip">Default</span>`}
          </div>
          <div class="td-specimen-block" style=${`background:${bg};color:${fg};font-size:${size};font-weight:${style.weight === "bold" ? 700 : style.weight === "semibold" ? 600 : style.weight === "medium" ? 500 : 400}`}>
            ${style.name || "Sample heading"}
            <span class="td-specimen-sub">The quick brown fox jumps over the lazy dog.</span>
          </div>
          <div class="td-card-fields">
          ${optionGrid({ label: "Based on", help: "The size of the theme's type scale this style starts from.", value: style.roleId ?? null, layout: "list",
            onChange: (v) => { if (v) patch(index, { roleId: v }); },
            options: roleOptions.map(([v, l]) => ({ value: v, label: l, visual: html`<span class="td-role-sample" style=${`font-size:${roleSize(v)}`}>Aa</span>` })) })}
          ${optionGrid({ label: "Group", help: "Where editors find it in the style picker.", value: style.group ?? null, layout: "pills",
            onChange: (v) => { if (v) patch(index, { group: v }); },
            options: (["Display", "Heading", "Body", "Small"] as const).map((g) => ({ value: g, label: g })) })}
          ${optionGrid({ label: "Weight", value: style.weight ?? null, inherit: { detail: "Theme" }, onChange: (v) => patch(index, { weight: v as RecipeTextStyle["weight"] }),
            options: ([["regular", "Regular", 400], ["medium", "Medium", 500], ["semibold", "Semibold", 600], ["bold", "Bold", 700]] as const)
              .map(([v, l, w]) => ({ value: v, label: l, visual: html`<span class="td-aa" style=${`font-weight:${w}`}>Aa</span>` })) })}
          ${this.#textStyleBackground(style, (change) => patch(index, change))}
          </div>
          ${isDefault ? nothing : html`<button type="button" class="td-link" @click=${() => {
            setRegistry(styles.filter((_, i) => i !== index), registry.nextId);
          }}>Remove</button>`}
        </div>`;
      })}
      ${styles.length < SOFT_STYLE_LIMIT
        ? html`<button type="button" class="td-pill" @click=${() => {
            const taken = styles.map((s) => s.id);
            const { id, nextId } = allocateContentStyleId(registry.nextId, taken);
            const def = styles.find((s) => s.id === CONTENT_DEFAULT_ID)!;
            const name = `Content ${customCount + 1}`;
            const { id: _drop, name: _n, ...clone } = def;
            setRegistry([...styles, { ...clone, id, name }], nextId);
          }}>+ Add a text style</button>`
        : html`<p class="td-help">Soft limit of ${SOFT_STYLE_LIMIT} styles in this registry (including Default).</p>`}`);
  }

  /** A text style's background: none, a colour scheme, or a gradient between two schemes at an angle. */
  #textStyleBackground(style: RecipeTextStyle, patch: (change: Partial<RecipeTextStyle>) => void): TemplateResult {
    const mode = style.gradientFrom && style.gradientTo ? "gradient" : style.scheme ? "scheme" : "none";
    const schemes = this._preview?.schemes ?? [];
    const swatches = this.#schemeSwatches();
    const first = schemes.find((s) => s.id === "brand")?.id ?? schemes[0]?.id ?? "brand";
    const second = schemes.find((s) => s.id === "dark")?.id ?? schemes[1]?.id ?? "dark";
    const angle = style.gradientAngle ?? 135;
    const bg = (id: string | null | undefined) => schemes.find((s) => s.id === id)?.background ?? "#888888";
    return html`<div class="td-field">
      <span class="td-label">Background</span>
      ${segmented("Background", mode, [{ value: "none", label: "None" }, { value: "scheme", label: "Colour scheme" }, { value: "gradient", label: "Gradient" }], (m) => {
        if (m === "none") patch({ scheme: null, gradientFrom: null, gradientTo: null, gradientAngle: null });
        else if (m === "scheme") patch({ scheme: style.scheme ?? style.gradientFrom ?? first, gradientFrom: null, gradientTo: null, gradientAngle: null });
        else patch({ scheme: null, gradientFrom: style.gradientFrom ?? style.scheme ?? first, gradientTo: style.gradientTo ?? second, gradientAngle: angle });
      })}
      ${mode === "scheme"
        ? swatchPicker({ label: "Colour scheme", hideLabel: true, value: style.scheme, groups: [{ kind: "scheme", swatches }], onChange: (v) => { if (v) patch({ scheme: v }); } })
        : nothing}
      ${mode === "gradient"
        ? html`
          <span class="td-gradient-strip" style=${`background:linear-gradient(${angle}deg, ${bg(style.gradientFrom)}, ${bg(style.gradientTo)})`} aria-hidden="true"></span>
          ${swatchPicker({ label: "From", value: style.gradientFrom, groups: [{ kind: "scheme", swatches }], onChange: (v) => { if (v) patch({ gradientFrom: v }); } })}
          ${swatchPicker({ label: "To", value: style.gradientTo, groups: [{ kind: "scheme", swatches }], onChange: (v) => { if (v) patch({ gradientTo: v }); } })}
          ${stopSlider({ label: "Angle", value: angle, min: 0, max: 360, step: 5, format: (v) => `${v}°`, onInput: (v) => patch({ gradientAngle: v }),
            stops: [0, 90, 135, 180, 270].map((v) => ({ value: v, label: `${v}°` })),
            preview: html`<span class="td-angle" style=${`transform:rotate(${angle}deg)`}>↑</span>` })}
          <p class="td-help">Text on a gradient uses the text colour of the first scheme.</p>`
        : nothing}
    </div>`;
  }

  #patchHeader(patch: Partial<RecipeHeaderAppearance>): void {
    this.#update((r) => {
      const header = { ...(r.header ?? {}), ...patch };
      return { ...r, header: Object.values(header).some((v) => v != null) ? header : null };
    });
  }

  /** A small button drawn in a theme look, for the header and footer mock-ups. */
  #mockButton(id: string | null | undefined): TemplateResult {
    const schemes = this._preview?.schemes ?? [];
    const look = findButtonLook(id, ensureDefaultButtonStyles(this._recipe.buttons).styles) ?? BUILT_IN_BUTTONS[0];
    return html`<span class="cm-btn" style=${buttonLookCss(look, schemes, "normal", this._recipe.shape.buttons)}>Get started</span>`;
  }

  #headerChromeSection(): TemplateResult {
    const h = this._recipe.header ?? {};
    const palette = this.#palette();
    const colours = headerColours(h, palette);
    const page = palette.schemes.find((s) => s.id === "surface") ?? palette.schemes.find((s) => s.id === "page");
    const primary = palette.colors.find((c) => c.id === "color.primary")?.value;
    const text = palette.colors.find((c) => c.id === "color.text.primary")?.value;
    const themeBar = { detail: "Theme default", background: page?.background, foreground: page?.foreground };
    const region = this._headerRegion;
    const fields =
      region === "bar" ? html`
        ${this.#surfacePicker("Bar background", "A colour scheme also sets the bar's text so it stays readable.", h.background, (v) => this.#patchHeader({ background: v }), themeBar, [
          { value: "transparent", label: "Over the hero", background: "transparent", description: "Transparent: the header lies over the opening Hero" },
          { value: "solid", label: "Page colour", background: palette.schemes.find((s) => s.id === "page")?.background ?? "#FFFFFF", foreground: text },
        ])}
        ${optionGrid({
          label: "Logo colour", help: "Turn the logo white or black when it does not read on the bar.", value: h.logoVariant ?? null,
          inherit: { detail: "Original" },
          options: [
            { value: "light", label: "White", visual: html`<span class="td-logo-tile" style="background:#0F172A"><span style="filter:brightness(0) invert(1)"></span></span>` },
            { value: "dark", label: "Black", visual: html`<span class="td-logo-tile" style="background:#F1F5F9"><span style="filter:brightness(0)"></span></span>` },
          ],
          onChange: (v) => this.#patchHeader({ logoVariant: v as RecipeHeaderAppearance["logoVariant"] }),
        })}`
      : region === "links" ? html`
        ${this.#textPicker("Link colour", "Menu links in the bar.", h.navText, (v) => this.#patchHeader({ navText: v }), { detail: "Bar text", background: colours.barText })}
        ${this.#textPicker("Link hover", "A link under the mouse or keyboard focus.", h.navHover, (v) => this.#patchHeader({ navHover: v }), { detail: "Main colour", background: primary })}
        ${this.#textPicker("Active link", "The link of the page you are on.", h.navActive, (v) => this.#patchHeader({ navActive: v }), { detail: "Main colour", background: primary })}`
      : region === "dropdown" ? html`
        ${this.#surfacePicker("Dropdown background", "Drop-down and mega menu panels. A scheme also sets their text and hover.", h.dropdownBackground, (v) => this.#patchHeader({ dropdownBackground: v }),
          { detail: "Theme default", background: page?.background, foreground: page?.foreground })}
        ${this.#textPicker("Dropdown text", "Only when the panel's scheme text is not what you want.", h.dropdownText, (v) => this.#patchHeader({ dropdownText: v }), { detail: "Panel text", background: colours.dropdownText })}`
      : region === "sticky" ? html`
        <p class="td-help">Colours of a sticky header once the page scrolls. Turn sticky on for the Header under Global Configuration › Navigation.</p>
        ${this.#surfacePicker("Sticky background", "", h.stickyBackground, (v) => this.#patchHeader({ stickyBackground: v }), { detail: "Same as the bar", background: colours.bar === "transparent" ? undefined : colours.bar, foreground: colours.barText })}
        ${this.#textPicker("Sticky links", "", h.stickyNavText, (v) => this.#patchHeader({ stickyNavText: v }), { detail: "Scheme or bar text", background: colours.stickyText })}`
      : this.#buttonLookPicker("Header button", "Restyles header buttons that use the Primary look; a button set to another look keeps it.",
          h.ctaButtonStyleId, (v) => this.#patchHeader({ ctaButtonStyleId: v }), "Primary");
    return html`
      ${this.#group("Header", html`
        <p class="td-help">Click a part of the header to change it. Layout (sticky, floating, mega menus) lives on the
          <strong>Header</strong> node under Global Configuration › Navigation; a colour set there wins over these.</p>
        ${headerMock(colours, region, (r) => (this._headerRegion = r), this.#mockButton(h.ctaButtonStyleId))}
        ${this.#regionTabs<HeaderRegion>(region, [["bar", "Bar"], ["links", "Links"], ["dropdown", "Dropdown"], ["sticky", "Sticky"], ["button", "Button"]], (r) => (this._headerRegion = r))}
        <div class="td-region-fields">${fields}</div>
      `)}
    `;
  }

  /** The parts of a mock-up as tabs, so keyboard and screen reader users get the same choice. */
  #regionTabs<T extends string>(active: T, regions: ReadonlyArray<[T, string]>, pick: (r: T) => void): TemplateResult {
    return segmented("Part to change", active, regions.map(([value, label]) => ({ value, label })), (v) => pick(v as T));
  }

  #patchFooter(patch: Partial<RecipeFooterAppearance>): void {
    this.#update((r) => {
      const footer = { ...(r.footer ?? {}), ...patch };
      return { ...r, footer: Object.values(footer).some((v) => v != null) ? footer : null };
    });
  }

  #footerChromeSection(): TemplateResult {
    const f = this._recipe.footer ?? {};
    const palette = this.#palette();
    const colours = footerColours(f, palette);
    const dark = palette.schemes.find((s) => s.id === "dark");
    const region = this._footerRegion;
    const fields =
      region === "footer" ? this.#surfacePicker("Footer background", "A colour scheme also sets the footer's text, divider and logo colour.", f.background, (v) => this.#patchFooter({ background: v }),
          { detail: "Theme default (dark)", background: dark?.background, foreground: dark?.foreground }, [
            { value: "inherit", label: "Same as page", background: palette.schemes.find((s) => s.id === "page")?.background ?? "#FFFFFF", foreground: palette.schemes.find((s) => s.id === "page")?.foreground },
            { value: "transparent", label: "Transparent", background: "transparent" },
          ])
      : region === "text" ? html`
        ${this.#textPicker("Headings", "Column headings.", f.headingText, (v) => this.#patchFooter({ headingText: v }), { detail: "Footer text", background: colours.text })}
        ${this.#textPicker("Body text", "Address, opening hours and paragraphs.", f.bodyText, (v) => this.#patchFooter({ bodyText: v }), { detail: "Scheme text", background: colours.text })}
        ${this.#textPicker("Muted text", "Small print such as opening hours and the copyright.", f.mutedText, (v) => this.#patchFooter({ mutedText: v }), { detail: "Footer text", background: colours.text })}`
      : region === "links" ? html`
        ${this.#textPicker("Links", "", f.link, (v) => this.#patchFooter({ link: v }), { detail: "Footer text", background: colours.text })}
        ${this.#textPicker("Link hover", "", f.linkHover, (v) => this.#patchFooter({ linkHover: v }), { detail: "Same as links", background: colours.link })}`
      : region === "bottom" ? html`
        ${this.#surfacePicker("Bottom bar background", "The strip with the copyright and legal links.", f.bottomBarBackground, (v) => this.#patchFooter({ bottomBarBackground: v }), { detail: "Same as footer", background: colours.footer, foreground: colours.text })}
        ${this.#textPicker("Bottom bar text", "", f.bottomBarText, (v) => this.#patchFooter({ bottomBarText: v }), { detail: "Scheme or footer text", background: colours.bottomText })}`
      : html`
        ${this.#surfacePicker("Newsletter background", "A box behind the footer's newsletter signup.", f.newsletterBackground, (v) => this.#patchFooter({ newsletterBackground: v }), { detail: "No box" })}
        ${this.#buttonLookPicker("Newsletter button", "The signup button in the footer.", f.newsletterButtonStyleId, (v) => this.#patchFooter({ newsletterButtonStyleId: v }), "Primary")}`;
    return html`
      ${this.#group("Footer", html`
        <p class="td-help">Click a part of the footer to change it. Layout lives on the <strong>Footer</strong> node under
          Global Configuration › Navigation; a background chosen there wins over this one.</p>
        ${footerMock(colours, region, (r) => (this._footerRegion = r), this.#mockButton(f.newsletterButtonStyleId))}
        ${this.#regionTabs<FooterRegion>(region, [["footer", "Background"], ["text", "Text"], ["links", "Links"], ["bottom", "Bottom bar"], ["newsletter", "Newsletter"]], (r) => (this._footerRegion = r))}
        <div class="td-region-fields">${fields}</div>
      `)}
    `;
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

  #colour(label: string, help: string, value: string | null | undefined, set: (v: string | null) => void, optional = true, autoKey?: string): TemplateResult {
    const hex = normalizeHex(value);
    // What Auto gives in this theme (from the last preview), so the field never shows a made-up colour.
    const auto = autoKey ? normalizeHex(this._preview?.auto?.[autoKey]) : null;
    const shown = hex ?? auto ?? "#2563EB";
    return html`<div class="td-field">
      <span class="td-label">${label}</span>
      <span class="td-help">${help}</span>
      <div class="td-colour">
        ${optional
          ? html`<button type="button" class="td-auto" aria-pressed=${hex ? "false" : "true"} @click=${() => set(null)}
              title=${auto ? `Auto: ${auto}` : "Auto"}>
              <span class="td-dot" style=${auto ? `background:${auto}` : ""} aria-hidden="true"></span>Auto
            </button>`
          : nothing}
        <input type="color" aria-label=${label} .value=${shown} @input=${(e: Event) => set((e.target as HTMLInputElement).value.toUpperCase())} />
        <input type="text" class="td-hex" aria-label=${`${label} (hex)`} placeholder=${optional ? (auto ? `Auto ${auto}` : "Auto") : "#2563EB"} .value=${hex ?? ""}
          @change=${(e: Event) => {
            const next = normalizeHex((e.target as HTMLInputElement).value);
            if (next || optional) set(next);
          }} />
      </div>
    </div>`;
  }

  #fontsSection(): TemplateResult {
    const f = this._recipe.fonts;
    const own = (role: "heading" | "body") => (f[role].id === "custom" ? f[role] : null);
    const stack = (id: string, role?: "heading" | "body") => {
      const custom = role ? own(role) : null;
      if (custom?.name) return `"${custom.name}", ${FALLBACK_SAMPLE[custom.category ?? "sans"] ?? FALLBACK_SAMPLE.sans}`;
      return this._options?.fonts.find((x) => x.id === id)?.stack ?? "system-ui, sans-serif";
    };
    const name = (id: string, role?: "heading" | "body") => {
      const custom = role ? own(role) : null;
      if (custom) return custom.name || "Your own font";
      return this._options?.fonts.find((x) => x.id === id)?.name ?? id.replace(/^[a-z]+:/, "");
    };
    const library = [
      { role: "Headings", id: f.heading.id, key: "heading" as const },
      { role: "Body", id: f.body.id, key: "body" as const },
    ];
    return html`
      ${this.#group("Font library", html`
      <p class="td-help">Fonts in use on this theme. Assign each role below, or pick a pairing.</p>
      <ul class="td-font-lib">
        ${library.map((entry) => html`<li>
          <strong>${entry.role}</strong>
          <span class="td-specimen-body" style="font-family:${stack(entry.id, entry.key)}">${name(entry.id, entry.key)}</span>
        </li>`)}
      </ul>`)}
      ${this.#loadPairingFonts()}
      ${this.#group("Pairings", html`
      <p class="td-help">One click sets headings and body text together.</p>
      <div class="td-pairings" role="list">
        ${FONT_PAIRINGS.map((p) => {
          const selected = f.heading.id === p.heading && f.body.id === p.body;
          return html`<button type="button" class="td-pairing" role="listitem" aria-pressed=${selected}
            @click=${() => this.#update((r) => ({ ...r, fonts: { ...r.fonts, heading: { id: p.heading }, body: { id: p.body } } }))}>
            <strong class="td-pairing-name">${p.name}</strong>
            <span class="td-specimen-heading" style="font-family:${stack(p.heading)}">Heading looks like this</span>
            <span class="td-specimen-body" style="font-family:${stack(p.body)}">Body text for paragraphs and UI.</span>
            <span class="td-help">${name(p.heading)}${p.heading === p.body ? "" : ` + ${name(p.body)}`}</span>
          </button>`;
        })}
      </div>`)}
      ${this.#group("Or choose each font", html`
      <p class="td-help">System fonts download nothing, Google Fonts cover most designs, and "Your own font"
        uses files from your Media library &mdash; headings and body text can differ.</p>
      ${this.#fontSelect("Headings", "heading")} ${this.#fontSelect("Body text", "body")}`)}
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

  #loadPairingFonts(): typeof nothing {
    const fonts = this._options?.fonts ?? [];
    const google = new Set(fonts.filter((f) => f.source === "google").map((f) => f.id));
    const names = FONT_PAIRINGS.flatMap((p) => [p.heading, p.body]).filter((id) => google.has(id))
      .map((id) => fonts.find((f) => f.id === id)!.name);
    loadFontSpecimens([...new Set(names)], FONT_SAMPLE.heading + FONT_SAMPLE.body);
    return nothing;
  }

  #fontSelect(label: string, role: "heading" | "body"): TemplateResult {
    const fonts = this._options?.fonts ?? [];
    const current = this._recipe.fonts[role];
    const custom = current.id === "custom";
    // Draw each Google font in itself: load just the glyphs of the samples.
    loadFontSpecimens(fonts.filter((f) => f.source === "google").map((f) => f.name), FONT_SAMPLE.heading + FONT_SAMPLE.body + fonts.map((f) => f.name).join(""));
    this.#loadCustomSpecimens();
    const customName = (custom ? current.name : null) || "Your own font";
    const items = [
      {
        value: "custom",
        label: customName,
        family: custom && current.name ? `"${current.name}", ${FALLBACK_SAMPLE[current.category ?? "sans"] ?? FALLBACK_SAMPLE.sans}` : FALLBACK_SAMPLE.sans,
        group: "custom",
        badge: "Your font",
      },
      ...fonts.map((f) => ({
        value: f.id,
        label: f.name,
        family: f.stack,
        group: f.source === "system" ? "system" : f.category,
        badge: f.source === "system" ? "No download" : undefined,
      })),
    ];
    return html`${specimenPicker({
      label, value: current.id, items, sample: FONT_SAMPLE[role],
      search: this._fontSearch[role], onSearch: (text) => (this._fontSearch = { ...this._fontSearch, [role]: text }),
      filters: FONT_FILTERS, filter: this._fontFilter[role], onFilter: (v) => (this._fontFilter = { ...this._fontFilter, [role]: v }),
      onChange: (id) => this.#update((r) => ({
        ...r,
        // Keep the files and name already uploaded when "Your own font" is picked again.
        fonts: { ...r.fonts, [role]: id === "custom" ? { ...r.fonts[role], id: "custom", category: r.fonts[role].category ?? "sans" } : { id } },
      })),
    })}
    ${custom ? this.#customFontFields(role) : nothing}`;
  }

  /**
   * SK-08.3.1: a font of the customer's own, per role. The files come from the Media library (nothing is
   * uploaded from here and nothing executable is accepted: the server takes .woff2/.woff only), and the
   * theme stores their site-relative URLs, so the website serves them itself.
   */
  #customFontFields(role: "heading" | "body"): TemplateResult {
    const font = this._recipe.fonts[role];
    const files = font.files ?? [];
    const error = this._fontError[role];
    const name = font.name ?? "";
    const category = font.category ?? "sans";
    return html`<div class="td-ownfont">
      <div class="td-field">
        <span class="td-label" id=${`fontname-${role}`}>Font name</span>
        <input type="text" placeholder="e.g. Brand Sans" aria-labelledby=${`fontname-${role}`} .value=${name}
          @change=${(e: Event) => this.#setFont(role, { name: (e.target as HTMLInputElement).value.trim() || null })} />
        <span class="td-help">The family name used in CSS. Letters, numbers, spaces and hyphens.</span>
      </div>
      <div class="td-field">
        <span class="td-label">Falls back to</span>
        ${segmented("Fallback", category, CUSTOM_FONT_CATEGORIES, (v) => this.#setFont(role, { category: v }))}
        <span class="td-help">Shown while the font downloads, and if it never arrives.</span>
      </div>
      <div class="td-field">
        <span class="td-label">Font files</span>
        <span class="td-help">Upload .woff2 (or .woff) files to the Media library, then add them here &mdash; one per weight
          you use. The file name sets the weight and italic for you (e.g. <code>brand-sans-bold.woff2</code>).</span>
        ${files.length
          ? html`<ul class="td-fontfiles">
            ${files.map((file, index) => html`<li>
              <code title=${file.url}>${file.url.split("/").pop()}</code>
              <label class="td-fontfile-weight">
                <span class="vc-visually-hidden">Weight of ${file.url.split("/").pop()}</span>
                <select @change=${(e: Event) => this.#setFontFile(role, index, { weight: Number((e.target as HTMLSelectElement).value) })}>
                  ${CUSTOM_FONT_WEIGHTS.map((w) => html`<option value=${w} ?selected=${w === file.weight}>${w}</option>`)}
                </select>
              </label>
              <label class="td-fontfile-style">
                <input type="checkbox" ?checked=${file.style === "italic"}
                  @change=${(e: Event) => this.#setFontFile(role, index, { style: (e.target as HTMLInputElement).checked ? "italic" : "normal" })} />
                Italic
              </label>
              <button type="button" class="td-link" @click=${() => this.#removeFontFile(role, index)}>Remove</button>
            </li>`)}
          </ul>`
          : html`<p class="td-help" role="status">No files yet &mdash; the fallback stack is used until one is added.</p>`}
        ${files.length < MAX_FONT_FILES
          ? html`<umb-input-media max="1" .selection=${[]}
              @change=${(e: Event) => {
                const key = ((e.target as UmbInputMediaElement).selection ?? [])[0];
                if (key) void this.#addFontFile(role, key);
              }}></umb-input-media>`
          : html`<p class="td-help">Up to ${MAX_FONT_FILES} files.</p>`}
        ${error ? html`<p class="td-fonterror" role="alert">${error}</p>` : nothing}
      </div>
      ${name && files.length
        ? html`<p class="td-ownfont-sample" style=${`font-family:"${name}", ${FALLBACK_SAMPLE[category] ?? FALLBACK_SAMPLE.sans}`}>${FONT_SAMPLE[role]}</p>`
        : nothing}
    </div>`;
  }

  #setFont(role: "heading" | "body", patch: Partial<RecipeFont>): void {
    this.#update((r) => ({ ...r, fonts: { ...r.fonts, [role]: { ...r.fonts[role], id: "custom", ...patch } } }));
  }

  #setFontFile(role: "heading" | "body", index: number, patch: Partial<RecipeFontFile>): void {
    const files = (this._recipe.fonts[role].files ?? []).map((f, i) => (i === index ? { ...f, ...patch } : f));
    this.#setFont(role, { files });
  }

  #removeFontFile(role: "heading" | "body", index: number): void {
    this.#setFont(role, { files: (this._recipe.fonts[role].files ?? []).filter((_, i) => i !== index) });
  }

  /** Asks the server what a picked Media item is: a usable font file, or why it is not. */
  async #addFontFile(role: "heading" | "body", mediaKey: string): Promise<void> {
    if (!this.#getConfig) return;
    try {
      const file = await fetchThemeFontFile(this.#getConfig, mediaKey);
      const current = this._recipe.fonts[role];
      const files = current.files ?? [];
      if (files.some((f) => f.url === file.url)) {
        this._fontError = { ...this._fontError, [role]: "That file is already on this font." };
        return;
      }

      this._fontError = { ...this._fontError, [role]: undefined };
      this.#setFont(role, {
        name: current.name || file.suggestedName,
        category: current.category ?? "sans",
        files: [...files, { url: file.url, weight: file.weight, style: file.style }].slice(0, MAX_FONT_FILES),
      });
    } catch (error) {
      this._fontError = {
        ...this._fontError,
        [role]: serverErrorMessage(error) ?? "That media item could not be used as a font file.",
      };
    }
  }

  /**
   * Makes the editor's own specimens render in an uploaded font: the theme's @font-face rules are served to
   * the website and the preview frame, not to the backoffice, so the files are declared here as well.
   */
  #loadCustomSpecimens(): void {
    for (const role of ["heading", "body"] as const) {
      const font = this._recipe.fonts[role];
      if (font.id !== "custom" || !font.name) continue;
      for (const file of font.files ?? []) {
        const id = `${font.name}|${file.url}|${file.weight}|${file.style}`;
        if (this.#loadedFontFiles.has(id)) continue;
        this.#loadedFontFiles.add(id);
        try {
          const face = new FontFace(font.name, `url("${file.url}")`, { weight: String(file.weight), style: file.style });
          void face.load().then((loaded) => document.fonts.add(loaded)).then(() => this.requestUpdate()).catch(() => undefined);
        } catch {
          // A browser without the FontFace API simply shows the fallback stack.
        }
      }
    }
  }

  #typeSection(): TemplateResult {
    const t = this._recipe.type;
    const setType = <K extends keyof ThemeRecipe["type"]>(key: K, v: ThemeRecipe["type"][K] | null) =>
      this.#update((r) => setOptional(r, "type", key as never, v as never));
    return html`
      ${this.#group("Size", html`
      ${stopSlider({
        label: "Text size", help: "Body text on desktop; headings grow from it.", value: t.baseSize, min: 15, max: 20,
        stops: [15, 16, 17, 18, 20].map((v) => ({ value: v, label: `${v}` })), format: (v) => `${v}px`,
        onInput: (v) => this.#update((r) => ({ ...r, type: { ...r.type, baseSize: v } })),
        preview: html`<span class="td-size-sample" style=${`font-size:${t.baseSize}px`}>Aa</span>`,
      })}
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
      ${this.#choice("Heading letters", t.uppercaseHeadings ? "upper" : "normal", [
        ["normal", "As typed", html`<span class="td-aa">Heading</span>`],
        ["upper", "Capitals", html`<span class="td-aa">HEADING</span>`],
      ], (v) => this.#update((r) => ({ ...r, type: { ...r.type, uppercaseHeadings: v === "upper" } })))}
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
      ${this.#group("Shadows", html`
      ${this.#choice("Shadows", s.shadows, shadows(["none", "subtle", "strong"]),
        (v) => this.#update((r) => ({ ...r, shape: { ...r.shape, shadows: v as ThemeRecipe["shape"]["shadows"] } })))}
      ${this._advanced
        ? html`
      ${this.#optional("Card shadow", "Linked cards get the next level up when hovered.", s.cardShadow, "From shadows",
          shadows(elementShadows), setShape("cardShadow"))}
      ${this.#customShadowFields()}`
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
      ${this.#buttonDefaults()}
    `;
  }

  #layoutSection(): TemplateResult {
    const l = this._recipe.layout;
    const logo = this._recipe.logo ?? {};
    const logoSize = logo.height ? null : (logo.size ?? "medium");
    const width = (pct: number) => html`<span class="td-width"><span style="width:${pct}%"></span></span>`;
    const logoPreview = (rem: string) => html`<span class="td-logo-size" style="height:${rem}" aria-hidden="true"></span>`;
    return html`
      ${this.#group("Width", html`
      ${this.#choice("Content width", l.width, (["narrow", "standard", "wide", "fluid"] as const).map((v) => [
        v, v === "fluid" ? "Full width" : title(v), width(v === "narrow" ? 50 : v === "standard" ? 70 : v === "wide" ? 85 : 100),
      ]), (v) => this.#update((r) => ({ ...r, layout: { ...r.layout, width: v as ThemeRecipe["layout"]["width"] } })))}
      ${this.#optional("Section width", "How wide sections are unless a section chooses its own width.", l.sectionWidth, "Wide",
        (["standard", "wide", "extra-wide", "full"] as const).map((v) => [
          v, title(v), width(v === "standard" ? 65 : v === "wide" ? 80 : v === "extra-wide" ? 90 : 100),
        ]), (v) => this.#update((r) => setOptional(r, "layout", "sectionWidth", v as ThemeRecipe["layout"]["sectionWidth"])))}`)}
      ${this.#group("Logo", html`
      <p class="td-help">The logo image is set under Site Settings › Company. When there is no image, the site name is shown instead.</p>
      ${this.#choice("Logo size", logoSize ?? "", LOGO_SIZES.map((s) => [
        s.id, s.name, logoPreview(s.rem),
      ]), (v) => this.#update((r) => setLogo(r, { size: v as NonNullable<ThemeRecipe["logo"]>["size"], height: null })))}
      ${this._advanced ? html`
      ${stopSlider({
        label: "Exact height", help: "Any height from 20 to 120 pixels. Picking a size above resets it.",
        value: logo.height ?? Math.round(parseFloat(LOGO_SIZES.find((s) => s.id === (logoSize ?? "medium"))?.rem ?? "2.5") * 16),
        min: 20, max: 120, stops: LOGO_SIZES.map((s) => ({ value: Math.round(parseFloat(s.rem) * 16), label: s.name.replace("Extra large", "XL") })),
        format: (v) => (logo.height != null ? `${v}px` : `${v}px (${LOGO_SIZES.find((s) => s.id === logoSize)?.name ?? "Medium"})`),
        // A labelled stop is the preset size itself; anything in between is an exact height.
        onInput: (v) => {
          const preset = LOGO_SIZES.find((s) => Math.round(parseFloat(s.rem) * 16) === v);
          this.#update((r) => setLogo(r, preset ? { size: preset.id, height: null } : { height: v, size: null }));
        },
        preview: html`<span class="td-logo-size" style=${`height:${Math.min(logo.height ?? 40, 56)}px`}></span>`,
      })}` : nothing}
      ${this.#choice("Site name", logo.showName ? "name" : "logo", [
        ["logo", "Logo only", html`<span class="td-brand-tile"><span class="td-logo-size" style="height:14px"></span></span>`],
        ["name", "Logo and name", html`<span class="td-brand-tile"><span class="td-logo-size" style="height:14px"></span><span class="td-brand-name"></span></span>`],
      ], (v) => this.#update((r) => setLogo(r, { showName: v === "name" })))}`)}
      ${this.#group("Headings", html`
      ${this.#optional("Section headings", "Alignment of section titles and intros, unless a section sets its own.", l.headingAlign, "Left", [
        ["start", "Left", html`<span class="td-align" style="align-items:flex-start"><span></span><span></span></span>`],
        ["center", "Centred", html`<span class="td-align" style="align-items:center"><span></span><span></span></span>`],
        ["end", "Right", html`<span class="td-align" style="align-items:flex-end"><span></span><span></span></span>`],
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
      <p class="td-help">Hover a tile to see it move.</p>
      ${this.#optional("Transition speed", "Menus open and cards react at this speed.", m.speed, "Normal", (["instant", "fast", "normal", "slow"] as const).map((v) => [
        v, title(v), html`<span class="td-move" style=${`--td-move-duration:${motionPreview({ ...this._recipe, motion: { ...m, speed: v } }).duration};--td-move-easing:${demo.easing}`}><span></span></span>`,
      ]), set("speed"))}
      ${this.#optional("Feel", "How a movement starts and stops.", m.easing, "Standard", (["standard", "smooth", "snappy", "gentle"] as const).map((v) => [
        v, title(v), html`<span class="td-move" style=${`--td-move-duration:600ms;--td-move-easing:${motionPreview({ ...this._recipe, motion: { ...m, easing: v } }).easing}`}><span></span></span>`,
      ]), set("easing"))}
      ${this.#optional("Hover", "How far linked cards rise when hovered.", m.hoverLift, "Normal", (["none", "subtle", "normal", "strong"] as const).map((v) => [
        v, v === "none" ? "Stay still" : title(v), html`<span class="td-lift" style=${`--td-lift:${motionPreview({ ...this._recipe, motion: { ...m, hoverLift: v } }).lift};--td-move-duration:${demo.duration}`}></span>`,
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
    return html`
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
      ${this.#group("Custom CSS", html`
      <p class="td-help">Optional CSS, loaded only on pages that use this theme. Plain declarations
        (<code>color: red;</code>) apply to the whole theme. Unsafe patterns (@import, script tags,
        <code>url()</code> to another website) reject the whole block.</p>
      <textarea rows="6" aria-label="Custom CSS" placeholder="/* e.g. .hero { … } */"
        .value=${this._recipe.customCss ?? ""}
        @change=${(e: Event) => {
          const v = (e.target as HTMLTextAreaElement).value.trim();
          this.#update((r) => ({ ...r, customCss: v || null }));
        }}></textarea>`)}
      ${this.#group("Custom JavaScript", html`
      <p class="td-help">Optional script, loaded as its own file on pages that use this theme. It only runs on the
        website when the server setting <code>UMBFY:StarterKit:AllowThemeScripts</code> is <code>true</code>
        (off by default); otherwise it is saved but not published.</p>
      <textarea rows="5" aria-label="Custom JavaScript" placeholder="// e.g. document.documentElement.classList.add('…')"
        .value=${this._recipe.customJs ?? ""}
        @change=${(e: Event) => {
          const v = (e.target as HTMLTextAreaElement).value.trim();
          this.#update((r) => ({ ...r, customJs: v || null }));
        }}></textarea>`)}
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

  /** Phase D: structured shadow → design-token override (shadow.large). */
  #customShadowFields(): TemplateResult {
    const raw = this._recipe.overrides?.["shadow.large"] ?? "";
    const parse = (value: string) => {
      const m = value.match(/^(-?\d+)px\s+(-?\d+)px\s+(\d+)px\s+rgba?\([^,]+,[^,]+,[^,]+,\s*([0-9.]+)\)/i)
        ?? value.match(/^(-?\d+)px\s+(-?\d+)px\s+(\d+)px\s+([0-9.]+)/);
      if (!m) return { x: 0, y: 8, blur: 24, opacity: 0.16 };
      return { x: Number(m[1]), y: Number(m[2]), blur: Number(m[3]), opacity: Number(m[4]) > 1 ? Number(m[4]) / 100 : Number(m[4]) };
    };
    const cur = parse(raw);
    const set = (next: { x: number; y: number; blur: number; opacity: number }) => {
      const css = `${next.x}px ${next.y}px ${next.blur}px rgba(15,23,42,${Math.min(1, Math.max(0, next.opacity)).toFixed(2)})`;
      this.#update((r) => ({
        ...r,
        overrides: { ...(r.overrides ?? {}), "shadow.large": css },
      }));
    };
    const css = `${cur.x}px ${cur.y}px ${cur.blur}px rgba(15,23,42,${cur.opacity.toFixed(2)})`;
    return html`<div class="td-field td-shadow-builder">
      <span class="td-label">Custom large shadow</span>
      <span class="td-help">The theme's large shadow (cards that lift, menus). Drag to shape it; the tile shows the result.</span>
      <div class="td-shadow-row">
        <div class="td-shadow-sliders">
          ${stopSlider({ label: "Distance", value: cur.y, min: 0, max: 40, stops: [0, 8, 16, 32].map((v) => ({ value: v, label: `${v}` })), format: (v) => `${v}px`, onInput: (v) => set({ ...cur, y: v }) })}
          ${stopSlider({ label: "Blur", value: cur.blur, min: 0, max: 80, stops: [0, 24, 48, 80].map((v) => ({ value: v, label: `${v}` })), format: (v) => `${v}px`, onInput: (v) => set({ ...cur, blur: v }) })}
          ${stopSlider({ label: "Strength", value: Math.round(cur.opacity * 100), min: 0, max: 50, stops: [0, 10, 20, 40].map((v) => ({ value: v, label: `${v}%` })), format: (v) => `${v}%`, onInput: (v) => set({ ...cur, opacity: v / 100 }) })}
          ${stopSlider({ label: "Sideways", value: cur.x, min: -20, max: 20, stops: [-10, 0, 10].map((v) => ({ value: v, label: `${v}` })), format: (v) => `${v}px`, onInput: (v) => set({ ...cur, x: v }) })}
        </div>
        <span class="td-shadow-tile" style=${`box-shadow:${raw ? css : "var(--uui-shadow-depth-3, 0 8px 24px rgba(15,23,42,.16))"}`} aria-hidden="true"></span>
      </div>
      ${raw ? html`<button type="button" class="td-link" @click=${() => this.#update((r) => {
        const next = { ...(r.overrides ?? {}) };
        delete next["shadow.large"];
        return { ...r, overrides: Object.keys(next).length ? next : null };
      })}>Clear custom shadow</button>` : nothing}
    </div>`;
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
    return optionGrid({
      label,
      value,
      options: options.map(([v, name, visual]) => ({ value: v, label: name, visual })),
      onChange: (v) => { if (v !== null) set(v); },
    });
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
    return optionGrid({
      label,
      help,
      value,
      inherit: { detail: inherited },
      options: options.map(([v, name, visual]) => ({ value: v, label: name, visual })),
      onChange: set,
    });
  }

  // ------------------------------------------------------------------ colour pickers

  #palette(): ChromePalette {
    return { schemes: this._preview?.schemes ?? [], colors: this._preview?.colors ?? [] };
  }

  /** The theme's colour schemes as swatches (background with its text, readability badge). */
  #schemeSwatches(): Swatch[] {
    return (this._preview?.schemes ?? []).map((scheme) => {
      const failing = scheme.checks.filter((c) => !c.passes && c.pair !== "border");
      const ratio = scheme.checks[0]?.ratio;
      return {
        value: scheme.id,
        label: scheme.name,
        background: scheme.background,
        foreground: scheme.foreground,
        badge: failing.length ? `⚠ ${failing.map((c) => c.pair).join(", ")}` : ratio ? `AA ${ratio.toFixed(1)}:1` : undefined,
        description: `${scheme.name}: background ${scheme.background}, text ${scheme.foreground}`,
      };
    });
  }

  /** A background field (bar, dropdown, footer…): a colour scheme, which also sets readable text. */
  #surfacePicker(label: string, help: string, value: string | null | undefined, set: (v: string | null) => void,
    inherit: InheritChoice & { background?: string; foreground?: string }, specials: Swatch[] = []): TemplateResult {
    const groups: SwatchGroup[] = [
      ...(specials.length ? [{ kind: "scheme" as const, swatches: specials }] : []),
      { title: "Colour schemes", kind: "scheme", swatches: this.#schemeSwatches() },
    ];
    return swatchPicker({ label, help, value, groups, inherit, onChange: set, custom: true,
      describeUnknown: (v) => `Current: ${v}` });
  }

  /** A text colour field (links, headings…): a theme colour or a custom colour. */
  #textPicker(label: string, help: string, value: string | null | undefined, set: (v: string | null) => void, inherit: InheritChoice & { background?: string; foreground?: string }): TemplateResult {
    const colours = (this._preview?.colors ?? []).map((c) => ({ value: c.id, label: c.name, background: c.value, description: `${c.name} (${c.value})` }));
    const schemes = this._preview?.schemes ?? [];
    return swatchPicker({
      label, help, value, inherit, onChange: set, custom: true,
      groups: [{ title: "Theme colours", kind: "colour", swatches: colours }],
      describeUnknown: (v) => {
        const scheme = schemes.find((s) => s.id === v);
        return scheme ? `Text of ${scheme.name}` : v;
      },
    });
  }

  /** A button look field: every look of the theme, drawn as a button. */
  #buttonLookPicker(label: string, help: string, value: string | null | undefined, set: (v: string | null) => void, inheritDetail: string): TemplateResult {
    const schemes = this._preview?.schemes ?? [];
    const custom = ensureDefaultButtonStyles(this._recipe.buttons).styles;
    const looks = [...BUILT_IN_BUTTONS.map((b) => ({ ...b, shape: null, size: null, case: null, weight: null })), ...custom];
    const options: VisualOption[] = looks.map((look) => ({
      value: look.id,
      label: look.name,
      visual: html`<span class="td-btn-preview td-btn-preview--small" style=${buttonLookCss(look, schemes, "normal", this._recipe.shape.buttons)}>Button</span>`,
    }));
    return optionGrid({ label, help, value, options, inherit: { detail: inheritDetail }, onChange: set, layout: "tiles" });
  }

  /** A titled card of related fields inside an open section. */
  #group(heading: string, body: unknown): TemplateResult {
    return html`<div class="td-group"><h4>${heading}</h4>${body}</div>`;
  }

  static override styles = [controlStyles, chromePreviewStyles, css`
    /* SK-08.3.1 own fonts */
    .td-ownfont { margin: 0 0 14px; padding: 12px 14px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface-alt); }
    .td-ownfont > .td-field:last-of-type { margin-bottom: 0; }
    .td-ownfont input[type="text"] { width: 100%; box-sizing: border-box; }
    .td-fontfiles { list-style: none; margin: 6px 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
    .td-fontfiles li { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; font-size: 12px; }
    .td-fontfiles code { max-width: 14rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .td-fontfile-style { display: inline-flex; align-items: center; gap: 4px; }
    .td-fonterror { color: var(--uui-color-danger, #b91c1c); font-size: 12px; margin: 6px 0 0; }
    .td-ownfont-sample { margin: 10px 0 0; font-size: 20px; line-height: 1.3; }
    /* SK-08.12 colour schemes and button styles */
    .td-schemes { display: grid; grid-template-columns: repeat(auto-fill, minmax(8.5rem, 1fr)); gap: 0.5rem; margin-bottom: 0.75rem; }
    .td-scheme { display: flex; flex-direction: column; gap: 0.1rem; padding: 0.55rem 0.65rem; border: 1px solid; border-radius: 6px; font-size: 0.8125rem; }
    .td-scheme strong { font-size: 0.875rem; }
    .td-scheme-badge { margin-top: 0.25rem; font-size: 0.7rem; opacity: 0.9; }
    .td-custom-row { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); align-items: start; gap: 12px; margin-bottom: 12px; padding: 14px; border: 1px solid var(--uui-color-border); border-radius: 8px; }
    .td-style-name { grid-column: 1 / -1; display: flex; flex-wrap: wrap; align-items: center; gap: 8px; min-width: 0; }
    .td-style-name input[type="text"] { flex: 1 1 12rem; min-width: 0; box-sizing: border-box; }
    .td-id-chip { font-family: monospace; font-size: 11px; padding: 2px 6px; border-radius: 4px; background: var(--uui-color-border); color: var(--uui-color-text-alt); }
    .td-custom-row > input[type="text"] { grid-column: 1 / -1; min-width: 0; width: 100%; box-sizing: border-box; }
    .td-custom-row .td-inline { display: flex; flex-direction: column; align-items: stretch; min-width: 0; }
    .td-custom-row select, .td-custom-row input { min-width: 0; max-width: 100%; box-sizing: border-box; }
    .td-custom-row .td-btn-preview { grid-column: 1 / -1; justify-self: start; }
    .td-inline { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8125rem; }
    .td-btn-preview { display: inline-flex; align-items: center; padding: 0.45rem 1rem; font-weight: 600; font-size: 0.8125rem; }

    :host { display: block; font-family: var(--uui-font-family), sans-serif; color: var(--uui-color-text); }
    .td { display: grid; grid-template-columns: 200px minmax(320px, 390px) minmax(0, 1fr); gap: 16px; min-height: 640px; height: calc(100vh - 220px); }
    .td-nav, .td-panel { min-width: 0; overflow-y: auto; scrollbar-gutter: stable; }
    .td-nav { padding: 0 10px 16px 0; border-right: 1px solid var(--uui-color-border); }
    .td-panel { padding: 0 8px 16px 0; display: flex; flex-direction: column; gap: 16px; }
    .td-nav-group { margin: 18px 0 0; }
    .td-nav-group h3 { font-size: 11px; text-transform: uppercase; letter-spacing: .06em; color: var(--uui-color-text-alt); margin: 0 8px 6px; }
    .td-nav-item { display: grid; gap: 4px; width: 100%; text-align: start; padding: 10px; margin: 2px 0; border: 1px solid transparent; border-radius: 6px; background: transparent; color: inherit; cursor: pointer; }
    .td-nav-item > span { font-size: 13px; font-weight: 600; }
    .td-nav-item small { font-size: 11px; line-height: 1.4; color: var(--uui-color-text-alt); overflow-wrap: anywhere; }
    .td-nav-item:hover { background: var(--uui-color-surface-alt); }
    .td-nav-item[aria-current="true"] { background: color-mix(in srgb, var(--uui-color-selected) 8%, var(--uui-color-surface)); border-color: var(--uui-color-selected); }
    .td-nav-item:focus-visible, input:focus-visible, select:focus-visible, textarea:focus-visible, .td-mode button:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .td-search { display: grid; gap: 6px; }
    .td-search input { width: 100%; min-width: 0; box-sizing: border-box; font: inherit; font-size: 12px; padding: 8px; border: 1px solid var(--uui-color-border); border-radius: 6px; background: var(--uui-color-surface); color: inherit; }
    .td-settings { display: grid; gap: 18px; }
    .td-settings-heading { border-bottom: 1px solid var(--uui-color-border); padding-bottom: 14px; }
    .td-settings-heading h2 { margin: 0; font-size: 19px; }
    .td-settings-heading .td-help { margin: 6px 0 0; }
    .td-settings-heading .td-link { margin-top: 10px; padding: 0; }
    .td-settings fieldset { display: grid; gap: 20px; }
    .td-help { line-height: 1.5; }
    @media (max-width: 1400px) {
      .td { grid-template-columns: 180px minmax(0, 1fr); height: auto; }
      .td-nav { grid-row: 1 / 3; }
      .td-preview { grid-column: 2; height: 560px; }
    }
    @media (max-width: 700px) {
      .td { display: flex; flex-direction: column; min-height: 0; }
      .td-nav { max-height: 260px; border-right: 0; border-bottom: 1px solid var(--uui-color-border); }
      .td-preview { height: 460px; flex: none; }
      .td-custom-row { grid-template-columns: 1fr; }
      .td-toolbar { align-items: stretch; }
      .td-devices { flex-wrap: wrap; }
    }
    .td-head { display: grid; gap: 8px; padding: 4px 2px 12px; background: var(--uui-color-surface); border-bottom: 1px solid var(--uui-color-border); }
    .td-head-row { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
    .td-title { font-size: 17px; letter-spacing: -0.01em; }

    /* Soft groups: less nested "card in card" noise than bordered boxes. */
    .td-group { border: 0; border-radius: 0; padding: 0 0 4px; background: transparent; border-bottom: 1px solid var(--uui-color-border); }
    .td-group:last-child { border-bottom: 0; padding-bottom: 0; }
    .td-group > h4 { margin: 0 0 10px; }
    .td-group .td-preset, .td-group select, .td-group input[type="text"], .td-group textarea { background: var(--uui-color-surface); }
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
      outline: 2px solid var(--uui-color-focus); outline-offset: 2px;
    }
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
    .td-logo-size {
      display: block; width: 2.75rem; border-radius: 4px;
      background: linear-gradient(135deg, var(--uui-color-selected), color-mix(in srgb, var(--uui-color-selected) 55%, #111));
      box-shadow: inset 0 0 0 1px color-mix(in srgb, #000 12%, transparent);
    }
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
    .td-preview { display: flex; flex-direction: column; min-height: 0; border: 1px solid var(--uui-color-border); border-radius: 14px; overflow: hidden; background: var(--uui-color-surface-alt); }
    .td-toolbar { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; padding: 10px 12px; border-bottom: 1px solid var(--uui-color-border); background: var(--uui-color-surface); }
    .td-page { flex: 1 1 200px; }
    .td-devices { display: inline-flex; gap: 4px; }
    .td-open { color: var(--uui-color-interactive); }
    .td-stage { flex: 1; position: relative; overflow: hidden; display: flex; justify-content: center; padding: 12px; min-height: 0; }
    iframe { border: 0; background: #fff; transform-origin: top center; box-shadow: 0 4px 24px rgba(0,0,0,.12); border-radius: 6px; flex: none; }
    .td-empty { align-self: center; }
    .td-visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
    .td-checklist { border: 1px solid var(--uui-color-border); border-radius: 10px; padding: 10px 12px; background: var(--uui-color-surface-alt); }
    .td-checklist-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-bottom: 6px; }
    .td-checklist ol { margin: 0; padding: 0; list-style: none; display: grid; gap: 4px; font-size: 12.5px; }
    .td-checklist li { display: flex; gap: 8px; align-items: flex-start; color: var(--uui-color-text-alt); }
    .td-checklist li.done { color: var(--uui-color-positive); }
    .td-pairings { display: grid; gap: 8px; }
    .td-pairing {
      display: grid; gap: 4px; text-align: left; padding: 12px 14px; border: 1px solid var(--uui-color-border);
      border-radius: 10px; background: var(--uui-color-surface); cursor: pointer; color: inherit;
    }
    .td-pairing:hover { border-color: var(--uui-color-border-emphasis); }
    .td-pairing[aria-pressed="true"] { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); }
    .td-pairing-name { font-size: 12px; text-transform: uppercase; letter-spacing: .06em; color: var(--uui-color-text-alt); }
    .td-specimen-heading { font-size: 22px; line-height: 1.2; font-weight: 700; }
    .td-specimen-body { font-size: 14px; line-height: 1.45; color: var(--uui-color-text-alt); }
    .td-look-card {
      display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; margin-bottom: 12px;
      padding: 14px; border: 1px solid var(--uui-color-border); border-radius: 10px; background: var(--uui-color-surface);
    }
    .td-look-card .td-style-name, .td-look-card .td-twin, .td-look-card .td-specimen-block, .td-look-card .td-section-preview { grid-column: 1 / -1; }
    .td-twin { display: flex; flex-wrap: wrap; gap: 16px; align-items: flex-end; }
    .td-twin-item { display: grid; gap: 4px; }
    .td-twin-item small { font-size: 11px; text-transform: uppercase; letter-spacing: .05em; color: var(--uui-color-text-alt); }
    .td-specimen-block, .td-section-preview {
      display: grid; gap: 4px; padding: 14px 16px; border-radius: 8px; border: 1px solid rgba(0,0,0,.06); min-height: 3.5rem;
    }
    .td-specimen-sub { display: block; font-size: 13px; font-weight: 400; opacity: .85; line-height: 1.4; }
    .td-font-lib { list-style: none; margin: 0; padding: 0; display: grid; gap: 8px; }
    .td-font-lib li { display: flex; flex-wrap: wrap; gap: 8px 14px; align-items: baseline; padding: 8px 10px; border: 1px solid var(--uui-color-border); border-radius: 8px; }
    .td-font-lib strong { font-size: 11px; text-transform: uppercase; letter-spacing: .05em; color: var(--uui-color-text-alt); min-width: 4.5rem; }
    /* 0.71 visual controls */
    .td-panel { container-type: inline-size; }
    .td-card-fields { grid-column: 1 / -1; display: grid; gap: 4px; }
    .td-region-fields { display: grid; gap: 2px; margin-top: 10px; }
    .td-auto { display: inline-flex; align-items: center; gap: 6px; font: inherit; font-size: 12px; padding: 6px 10px; border: 1px solid var(--uui-color-border); border-radius: 8px; background: var(--uui-color-surface); color: inherit; cursor: pointer; }
    .td-auto[aria-pressed="true"] { border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected); }
    .td-auto .td-dot { width: 14px; height: 14px; background: var(--uui-color-surface-alt); }
    .td-btn-preview--small { padding: 3px 9px; font-size: 11px; }
    .td-size { display: block; border-radius: 4px; background: var(--uui-color-border-emphasis); min-width: 10px; min-height: 6px; }
    .td-role-sample { font-family: Georgia, serif; font-weight: 700; line-height: 1; }
    .td-gradient-strip { display: block; height: 28px; border-radius: 6px; border: 1px solid rgba(0,0,0,.08); margin: 8px 0 4px; }
    .td-angle { display: inline-grid; place-items: center; width: 30px; height: 30px; border-radius: 50%; border: 1px solid var(--uui-color-border); font-size: 15px; }
    .td-size-sample { font-family: var(--uui-font-family), sans-serif; line-height: 1; }
    .td-brand-tile { display: flex; align-items: center; gap: 4px; }
    .td-brand-tile .td-logo-size { width: 20px; }
    .td-brand-name { display: block; width: 22px; height: 6px; border-radius: 2px; background: var(--uui-color-border-emphasis); }
    .td-logo-tile { display: grid; place-items: center; width: 46px; height: 24px; border-radius: 4px; }
    .td-logo-tile span { display: block; width: 28px; height: 9px; border-radius: 2px; background: linear-gradient(90deg, #2563eb, #0f172a); }
    .td-shadow-row { display: flex; gap: 18px; align-items: center; }
    .td-shadow-sliders { flex: 1; min-width: 0; }
    .td-shadow-tile { flex: none; width: 64px; height: 64px; border-radius: 10px; background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); }
    .td-move { display: block; width: 44px; height: 8px; border-radius: 4px; background: var(--uui-color-surface-alt); position: relative; }
    .td-move span { position: absolute; left: 0; top: 0; width: 8px; height: 8px; border-radius: 50%; background: var(--uui-color-selected); transition: left var(--td-move-duration) var(--td-move-easing); }
    .vc-option:hover .td-move span, .vc-option:focus-visible .td-move span { left: 36px; }
    .td-lift { display: block; width: 30px; height: 20px; border-radius: 4px; border: 1px solid var(--uui-color-border); background: var(--uui-color-surface); transition: transform var(--td-move-duration) ease, box-shadow var(--td-move-duration) ease; }
    .vc-option:hover .td-lift, .vc-option:focus-visible .td-lift { transform: translateY(var(--td-lift)); box-shadow: 0 4px 8px rgba(0,0,0,.14); }
    @media (prefers-reduced-motion: reduce) { .td-move span, .td-lift { transition: none; } }
    .td-ruler { position: relative; height: 46px; margin: 4px 0 12px; border-bottom: 2px solid var(--uui-color-border-emphasis); background: linear-gradient(90deg, color-mix(in srgb, var(--uui-color-selected) 6%, transparent), transparent); }
    .td-ruler-zone { position: absolute; left: 4px; bottom: 4px; font-size: 10.5px; color: var(--uui-color-text-alt); }
    .td-ruler-mark { position: absolute; bottom: -2px; transform: translateX(-50%); display: grid; justify-items: center; font-size: 10px; color: var(--uui-color-text-alt); border-left: 2px solid var(--uui-color-selected); padding-left: 3px; height: 40px; align-content: start; }
    .td-ruler-mark b { font-size: 10.5px; color: var(--uui-color-text); }
    @container (max-width: 430px) {
      .td-look-card { grid-template-columns: 1fr; }
      .td-shadow-row { flex-direction: column; align-items: stretch; }
    }
  `];
}

export default UmbfySkThemeDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-designer": UmbfySkThemeDesignerElement;
  }
}

