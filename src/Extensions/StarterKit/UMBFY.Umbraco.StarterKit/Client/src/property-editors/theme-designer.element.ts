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
  type RecipeScheme,
  type RecipeTextStyle,
  SOFT_STYLE_LIMIT,
  MAX_CUSTOM_SCHEMES,
  allocateButtonStyleId,
  allocateContentStyleId,
  allocateSectionStyleId,
  BUTTON_DEFAULT_ID,
  CONTENT_DEFAULT_ID,
  ensureDefaultButtonStyles,
  ensureDefaultContentStyles,
  ensureDefaultSectionStyles,
  SECTION_DEFAULT_ID,
  idFromName,
  type RecipeFooterAppearance,
  type RecipeHeaderAppearance,
  type RecipeSectionStyle,
  type ResettableSection,
  type Spacing,
  type ThemeRecipe,
} from "../shared/theme-designer.js";
import {
  checklistProgress,
  trackThemeDesigner,
} from "../shared/theme-designer-telemetry.js";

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
  backgrounds: "Page feel",
  buttons: "Button Styles",
  textStyles: "Content Styles",
  headerChrome: "Header look",
  footerChrome: "Footer look",
  sections: "Section Styles",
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
  buttons: "Default button look and reusable Button Styles",
  textStyles: "Reusable Content Styles (named text surfaces)",
  headerChrome: "Header bar colours, navigation and CTA button style",
  footerChrome: "Footer colours, links and newsletter button style",
  sections: "Reusable Section Styles (backgrounds, padding and shadows)",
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
    || section === "headerChrome" || section === "footerChrome" || section === "sections"
    ? "colors"
  : section;

/** THEME-R02/R03/R04 Theme Designer navigation. */
const SECTION_GROUPS: ReadonlyArray<{ title: string; sections: Section[] }> = [
  { title: "01. General", sections: ["start"] },
  { title: "02. Colors", sections: ["colors", "schemes", "backgrounds"] },
  { title: "03. Typography", sections: ["fonts", "type"] },
  { title: "04. Content Styles", sections: ["textStyles"] },
  { title: "05. Button Styles", sections: ["buttons"] },
  { title: "06. Header Styles", sections: ["headerChrome"] },
  { title: "07. Footer Styles", sections: ["footerChrome"] },
  { title: "08. Section Styles", sections: ["sections", "shape", "motion"] },
  { title: "09. Layout & Responsive", sections: ["layout", "spacing", "breakpoints"] },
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
  sections: "section background padding radius shadow gradient",
  motion: "animation transition speed easing hover lift",
  advanced: "token variable override custom font import export json",
  locks: "lock permission administrator access",
};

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
    if (section === "sections") {
      const n = ensureDefaultSectionStyles(this._recipe.sections).styles.filter((s) => s.id !== SECTION_DEFAULT_ID).length;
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
      "layout", "spacing", "buttons", "headerChrome", "footerChrome", "sections",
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
          ${locked("shape") ? lockedNote : nothing}
          <fieldset ?disabled=${locked("shape")} aria-label="Default button appearance">${this.#buttonDefaults()}</fieldset>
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
          : section === "sections" ? this.#sectionStylesGroup()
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
      ${this.#colour("Second colour", "Optional. Leave on Auto to derive it from the main colour.", c.secondary, (v) => this.#setColour("secondary", v))}
      ${this.#colour("Accent", "Optional. Small highlights such as eyebrows and icons.", c.accent, (v) => this.#setColour("accent", v))}
      ${this.#colour("Main colour hover", "Optional. Leave on Auto for a slightly darker (or lighter) shade of the main colour.", c.primaryHover, (v) => this.#setColour("primaryHover", v))}`)}
      ${this.#group("Text & links", html`
      ${this.#colour("Headings", "Optional. Leave on Auto to match body text.", c.heading, (v) => this.#setColour("heading", v))}
      ${this._advanced
        ? html`
            ${this.#colour("Text", "Leave on Auto: we pick the most readable near-black for your brand.", c.text, (v) => this.#setColour("text", v))}
            ${this.#colour("Link hover", "Optional. Colour of links when hovered.", c.linkHover, (v) => this.#setColour("linkHover", v))}`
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
    const custom = c.background.startsWith("#");
    return html`
      ${this.#group("Page background", html`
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
      </div>`)}
      ${this.#group("Dark surfaces", html`
      ${this.#colour("Dark sections & footer", "Background of dark sections and the footer. Leave on Auto to derive from the brand.", c.dark, (v) => this.#setColour("dark", v))}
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
      <ul class="td-overrides">
        <li><code>tablet</code> ≥ <code>${effective.tablet}</code></li>
        <li><code>desktop</code> ≥ <code>${effective.desktop}</code></li>
        <li><code>wide</code> ≥ <code>${effective.wide}</code></li>
      </ul>
      <p class="td-help">Preview widths (Desktop / Tablet / Phone in the toolbar) stay fixed so you can compare layouts quickly.</p>`)}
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
    return this.#group("Colour packs", html`
      <p class="td-help">Named backgrounds with matching text and links — always readable. Built-in packs follow your brand;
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
    const opt = <T extends string>(value: T | null | undefined, values: Array<[T | "", string]>, set: (v: T | null) => void, label: string) =>
      html`<label class="td-inline">${label}
        <select @change=${(e: Event) => set(((e.target as HTMLSelectElement).value || null) as T | null)}>
          ${values.map(([v, l]) => html`<option value=${v} ?selected=${(value ?? "") === v}>${l}</option>`)}
        </select></label>`;
    return this.#group("Button looks", html`
      <p class="td-help">Primary, Secondary, Outline, Ghost, Text link and Destructive are always available.
        Name your own looks below — editors pick them on buttons. <strong>Default</strong> cannot be deleted.</p>
      ${styles.map((style, index) => {
        const isDefault = style.id === BUTTON_DEFAULT_ID;
        const solid = style.base === "solid";
        const scheme = schemes.find((s) => s.id === style.scheme);
        const lookCss = (state: "normal" | "hover") => {
          const bg = solid ? (scheme?.background ?? "#2563EB") : "transparent";
          const fg = solid ? (scheme?.foreground ?? "#FFFFFF") : (schemes.find((s) => s.id === "page")?.link ?? "#2563EB");
          const hoverBg = solid ? `color-mix(in srgb, ${bg} 82%, black)` : `color-mix(in srgb, ${fg} 12%, transparent)`;
          return [
            `background:${state === "hover" ? hoverBg : bg}`,
            `color:${fg}`,
            `border:1px solid ${style.base === "outline" ? fg : solid ? bg : "transparent"}`,
            `border-radius:${style.shape === "pill" ? "999px" : style.shape === "square" ? "0" : "6px"}`,
            `text-transform:${style.case === "uppercase" ? "uppercase" : "none"}`,
            style.base === "link" ? "text-decoration:underline" : "",
          ].join(";");
        };
        return html`<div class="td-look-card">
          <div class="td-style-name">
            <input type="text" aria-label="Button look name" .value=${style.name} maxlength="40"
              @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
            ${!isDefault ? html`<span class="td-id-chip" title="Technical id">${style.id}</span>` : html`<span class="td-id-chip">Default</span>`}
          </div>
          <div class="td-twin" aria-label="Normal and hover preview">
            <span class="td-twin-item"><small>Normal</small><span class="td-btn-preview" style=${lookCss("normal")}>${style.name}</span></span>
            <span class="td-twin-item"><small>Hover</small><span class="td-btn-preview" style=${lookCss("hover")}>${style.name}</span></span>
          </div>
          ${opt(style.base, [["solid", "Filled"], ["outline", "Outline"], ["ghost", "Ghost"], ["link", "Text link"]], (v) => patch(index, { base: v ?? "solid" }), "Kind")}
          <label class="td-inline">Colour scheme
            <select @change=${(e: Event) => patch(index, { scheme: (e.target as HTMLSelectElement).value })}>
              ${schemes.map((s) => html`<option value=${s.id} ?selected=${s.id === style.scheme}>${s.name}</option>`)}
            </select></label>
          ${opt(style.shape, [["", "Theme"], ["square", "Square"], ["rounded", "Rounded"], ["pill", "Pill"]], (v) => patch(index, { shape: v }), "Shape")}
          ${opt(style.size, [["", "Theme"], ["compact", "Compact"], ["normal", "Normal"], ["roomy", "Roomy"]], (v) => patch(index, { size: v }), "Size")}
          ${opt(style.case, [["", "Theme"], ["normal", "As typed"], ["uppercase", "UPPERCASE"]], (v) => patch(index, { case: v }), "Letters")}
          ${opt(style.weight, [["", "Theme"], ["regular", "Regular"], ["semibold", "Semibold"], ["bold", "Bold"]], (v) => patch(index, { weight: v }), "Weight")}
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
    const setRegistry = (nextStyles: RecipeTextStyle[], nextId: number) =>
      this.#update((r) => ({ ...r, text: { styles: nextStyles, nextId } }));
    const patch = (index: number, change: Partial<RecipeTextStyle>) => {
      const next = styles.map((s, i) => (i === index ? { ...s, ...change } : s));
      setRegistry(next, registry.nextId);
    };
    return this.#group("Text looks", html`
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
        const size =
          style.roleId?.includes("display-xl") ? "2rem"
          : style.roleId?.includes("display") || style.roleId === "type.h1" ? "1.65rem"
          : style.roleId?.startsWith("type.h") ? "1.25rem"
          : style.roleId?.includes("caption") || style.roleId?.includes("label") ? "0.8rem"
          : "1rem";
        return html`<div class="td-look-card">
          <div class="td-style-name">
            <input type="text" aria-label="Text look name" .value=${style.name} maxlength="40"
              @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
            ${!isDefault ? html`<span class="td-id-chip" title="Technical id">${style.id}</span>` : html`<span class="td-id-chip">Default</span>`}
          </div>
          <div class="td-specimen-block" style=${`background:${bg};color:${fg};font-size:${size};font-weight:${style.weight === "bold" ? 700 : style.weight === "semibold" ? 600 : style.weight === "medium" ? 500 : 400}`}>
            ${style.name || "Sample heading"}
            <span class="td-specimen-sub">The quick brown fox jumps over the lazy dog.</span>
          </div>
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

  #schemeTokenSelect(
    label: string,
    value: string | null | undefined,
    set: (v: string | null) => void,
    extra: Array<[string, string]> = [],
  ): TemplateResult {
    const schemes = this._preview?.schemes ?? [];
    const current = value ?? "";
    return html`<label class="td-inline">${label}
      <select @change=${(e: Event) => {
        const v = (e.target as HTMLSelectElement).value;
        set(v || null);
      }}>
        <option value="" ?selected=${!current}>Inherit</option>
        ${extra.map(([v, l]) => html`<option value=${v} ?selected=${current === v}>${l}</option>`)}
        ${schemes.map((s) => html`<option value=${s.id} ?selected=${current === s.id}>${s.name}</option>`)}
      </select></label>`;
  }

  #buttonStyleSelect(label: string, value: string | null | undefined, set: (v: string | null) => void): TemplateResult {
    const styles = ensureDefaultButtonStyles(this._recipe.buttons).styles;
    const current = value ?? "";
    return html`<label class="td-inline">${label}
      <select @change=${(e: Event) => set((e.target as HTMLSelectElement).value || null)}>
        <option value="" ?selected=${!current}>Inherit</option>
        ${styles.map((s) => html`<option value=${s.id} ?selected=${current === s.id}>${s.name}</option>`)}
      </select></label>`;
  }

  #patchHeader(patch: Partial<RecipeHeaderAppearance>): void {
    this.#update((r) => ({ ...r, header: { ...(r.header ?? {}), ...patch } }));
  }

  #headerChromeSection(): TemplateResult {
    const h = this._recipe.header ?? {};
    return html`
      ${this.#group("Header look", html`
        <p class="td-help">Colours for the site header. Leave on Inherit for theme defaults.
          <strong>Transparent (over hero)</strong> also lays the header over the opening Hero (same as
          “Transparent Over Hero” on the Header node). Other layout cards (sticky, floating, mega menus) live on
          the <strong>Header</strong> node under Global Configuration › Navigation.</p>
        ${this.#schemeTokenSelect("Bar background", h.background, (v) => this.#patchHeader({ background: v }), [
          ["transparent", "Transparent (over hero)"],
          ["solid", "Solid (page background)"],
        ])}
        ${this.#schemeTokenSelect("Link colour", h.navText, (v) => this.#patchHeader({ navText: v }))}
        ${this.#schemeTokenSelect("Link hover", h.navHover, (v) => this.#patchHeader({ navHover: v }))}
        ${this.#schemeTokenSelect("Active link", h.navActive, (v) => this.#patchHeader({ navActive: v }))}
        ${this.#buttonStyleSelect("Header button look", h.ctaButtonStyleId, (v) => this.#patchHeader({ ctaButtonStyleId: v }))}
      `)}
      ${this.#group("Menus", html`
        ${this.#schemeTokenSelect("Dropdown background", h.dropdownBackground, (v) => this.#patchHeader({ dropdownBackground: v }))}
        ${this.#schemeTokenSelect("Dropdown text", h.dropdownText, (v) => this.#patchHeader({ dropdownText: v }))}
      `)}
      ${this.#group("When scrolled (sticky)", html`
        <p class="td-help">Optional colours while the header sticks to the top. Leave on Inherit to keep the bar look.</p>
        ${this.#schemeTokenSelect("Sticky background", h.stickyBackground, (v) => this.#patchHeader({ stickyBackground: v }))}
        ${this.#schemeTokenSelect("Sticky links", h.stickyNavText, (v) => this.#patchHeader({ stickyNavText: v }))}
        <label class="td-inline">Logo on dark bars
          <select @change=${(e: Event) => {
            const v = (e.target as HTMLSelectElement).value;
            this.#patchHeader({ logoVariant: (v || null) as RecipeHeaderAppearance["logoVariant"] });
          }}>
            <option value="" ?selected=${!h.logoVariant}>Inherit</option>
            <option value="light" ?selected=${h.logoVariant === "light"}>Light logo</option>
            <option value="dark" ?selected=${h.logoVariant === "dark"}>Dark logo</option>
          </select></label>
      `)}
    `;
  }

  #patchFooter(patch: Partial<RecipeFooterAppearance>): void {
    this.#update((r) => ({ ...r, footer: { ...(r.footer ?? {}), ...patch } }));
  }

  #footerChromeSection(): TemplateResult {
    const f = this._recipe.footer ?? {};
    return html`
      ${this.#group("Footer look", html`
        <p class="td-help">Footer colours and newsletter button. Layout cards live on the <strong>Footer</strong> node
          under Global Configuration › Navigation.</p>
        ${this.#schemeTokenSelect("Background", f.background, (v) => this.#patchFooter({ background: v }), [
          ["transparent", "Transparent"],
          ["inherit", "Same as page"],
        ])}
        ${this.#schemeTokenSelect("Headings", f.headingText, (v) => this.#patchFooter({ headingText: v }))}
        ${this.#schemeTokenSelect("Body text", f.bodyText, (v) => this.#patchFooter({ bodyText: v }))}
        ${this.#schemeTokenSelect("Links", f.link, (v) => this.#patchFooter({ link: v }))}
        ${this.#schemeTokenSelect("Link hover", f.linkHover, (v) => this.#patchFooter({ linkHover: v }))}
        ${this.#schemeTokenSelect("Muted text", f.mutedText, (v) => this.#patchFooter({ mutedText: v }))}
      `)}
      ${this.#group("Bottom bar & newsletter", html`
        ${this.#schemeTokenSelect("Bottom bar background", f.bottomBarBackground, (v) => this.#patchFooter({ bottomBarBackground: v }))}
        ${this.#schemeTokenSelect("Bottom bar text", f.bottomBarText, (v) => this.#patchFooter({ bottomBarText: v }))}
        ${this.#schemeTokenSelect("Newsletter background", f.newsletterBackground, (v) => this.#patchFooter({ newsletterBackground: v }))}
        ${this.#buttonStyleSelect("Newsletter button look", f.newsletterButtonStyleId, (v) => this.#patchFooter({ newsletterButtonStyleId: v }))}
      `)}
    `;
  }

  #sectionStylesGroup(): TemplateResult {
    const registry = ensureDefaultSectionStyles(this._recipe.sections);
    const styles = registry.styles;
    const customCount = styles.filter((s) => s.id !== SECTION_DEFAULT_ID).length;
    const schemes = this._preview?.schemes ?? [];
    const setRegistry = (nextStyles: RecipeSectionStyle[], nextId: number) =>
      this.#update((r) => ({ ...r, sections: { styles: nextStyles, nextId } }));
    const patch = (index: number, change: Partial<RecipeSectionStyle>) => {
      const next = styles.map((s, i) => (i === index ? { ...s, ...change } : s));
      setRegistry(next, registry.nextId);
    };
    const opt = <T extends string>(value: T | null | undefined, values: Array<[T | "", string]>, set: (v: T | null) => void, label: string) =>
      html`<label class="td-inline">${label}
        <select @change=${(e: Event) => set(((e.target as HTMLSelectElement).value || null) as T | null)}>
          ${values.map(([v, l]) => html`<option value=${v} ?selected=${(value ?? "") === v}>${l}</option>`)}
        </select></label>`;
    return this.#group("Section looks", html`
      <p class="td-help">Reusable section backgrounds, padding and shadow. Editors pick a look on each section.
        <strong>Default</strong> cannot be deleted.</p>
      ${styles.map((style, index) => {
        const isDefault = style.id === SECTION_DEFAULT_ID;
        const scheme = schemes.find((s) => s.id === (style.gradientFrom || style.scheme));
        const end = schemes.find((s) => s.id === style.gradientTo);
        const bg = style.gradientFrom && style.gradientTo
          ? `linear-gradient(${style.gradientAngle ?? 180}deg, ${scheme?.background ?? "#2563EB"}, ${end?.background ?? "#0F172A"})`
          : scheme?.background ?? "var(--uui-color-surface-alt)";
        const fg = scheme?.foreground ?? "inherit";
        const pad = style.padding === "compact" ? "10px" : style.padding === "spacious" ? "28px" : "18px";
        const radius = style.radius === "large" ? "16px" : style.radius === "medium" ? "10px" : style.radius === "small" ? "6px" : "0";
        const shadow =
          style.shadow === "elevated" ? "0 10px 24px rgba(15,23,42,.16)"
          : style.shadow === "soft" ? "0 4px 14px rgba(15,23,42,.1)"
          : style.shadow === "subtle" ? "0 1px 3px rgba(15,23,42,.1)"
          : "none";
        return html`<div class="td-look-card">
          <div class="td-style-name">
            <input type="text" aria-label="Section look name" .value=${style.name} maxlength="40"
              @change=${(e: Event) => patch(index, { name: (e.target as HTMLInputElement).value.trim() || style.name })} />
            ${!isDefault ? html`<span class="td-id-chip" title="Technical id">${style.id}</span>` : html`<span class="td-id-chip">Default</span>`}
          </div>
          <div class="td-section-preview" style=${`background:${bg};color:${fg};padding:${pad};border-radius:${radius};box-shadow:${shadow}`}>
            <strong>${style.name || "Section"}</strong>
            <span class="td-specimen-sub">Content sits inside this section look.</span>
          </div>
          <label class="td-inline">Background
            <select @change=${(e: Event) => {
              const value = (e.target as HTMLSelectElement).value;
              if (!value) patch(index, { scheme: null, gradientFrom: null, gradientTo: null, gradientAngle: null });
              else if (value.startsWith("grad:")) {
                const [, from, to] = value.split(":");
                patch(index, { scheme: null, gradientFrom: from, gradientTo: to, gradientAngle: style.gradientAngle ?? 180 });
              } else patch(index, { scheme: value, gradientFrom: null, gradientTo: null, gradientAngle: null });
            }}>
              <option value="" ?selected=${!style.scheme && !style.gradientFrom}>None / inherit</option>
              ${schemes.map((s) => html`<option value=${s.id} ?selected=${s.id === style.scheme && !style.gradientFrom}>${s.name}</option>`)}
              ${schemes.length > 1
                ? html`<optgroup label="Gradients">${schemes.flatMap((a, i) => schemes.filter((_, j) => j !== i).map((b) => {
                    const id = `grad:${a.id}:${b.id}`;
                    const selected = style.gradientFrom === a.id && style.gradientTo === b.id;
                    return html`<option value=${id} ?selected=${selected}>${a.name} → ${b.name}</option>`;
                  }))}</optgroup>`
                : nothing}
            </select></label>
          ${opt(style.shadow, [["", "Theme"], ["none", "None"], ["subtle", "Subtle"], ["soft", "Soft"], ["elevated", "Elevated"]], (v) => patch(index, { shadow: v }), "Shadow")}
          ${opt(style.radius, [["", "Theme"], ["none", "None"], ["small", "Small"], ["medium", "Medium"], ["large", "Large"]], (v) => patch(index, { radius: v }), "Radius")}
          ${opt(style.padding, [["", "Theme"], ["compact", "Compact"], ["normal", "Normal"], ["spacious", "Spacious"]], (v) => patch(index, { padding: v }), "Padding")}
          ${isDefault ? nothing : html`<button type="button" class="td-link" @click=${() => {
            setRegistry(styles.filter((_, i) => i !== index), registry.nextId);
          }}>Remove</button>`}
        </div>`;
      })}
      ${styles.length < SOFT_STYLE_LIMIT
        ? html`<button type="button" class="td-pill" @click=${() => {
            const taken = styles.map((s) => s.id);
            const { id, nextId } = allocateSectionStyleId(registry.nextId, taken);
            const def = styles.find((s) => s.id === SECTION_DEFAULT_ID)!;
            const name = `Section ${customCount + 1}`;
            const { id: _drop, name: _n, ...clone } = def;
            setRegistry([...styles, { ...clone, id, name }], nextId);
          }}>+ Add a section style</button>`
        : html`<p class="td-help">Soft limit of ${SOFT_STYLE_LIMIT} styles in this registry (including Default).</p>`}`);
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
    const stack = (id: string) => this._options?.fonts.find((x) => x.id === id)?.stack ?? "system-ui, sans-serif";
    const name = (id: string) => this._options?.fonts.find((x) => x.id === id)?.name ?? id.replace(/^[a-z]+:/, "");
    const library = [
      { role: "Headings", id: f.heading.id },
      { role: "Body", id: f.body.id },
    ];
    return html`
      ${this.#group("Font library", html`
      <p class="td-help">Fonts in use on this theme. Assign each role below, or pick a pairing.</p>
      <ul class="td-font-lib">
        ${library.map((entry) => html`<li>
          <strong>${entry.role}</strong>
          <span class="td-specimen-body" style="font-family:${stack(entry.id)}">${name(entry.id)}</span>
        </li>`)}
      </ul>`)}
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
      ${this.#group("Or choose each font", html`${this.#fontSelect("Headings", "heading")} ${this.#fontSelect("Body text", "body")}`)}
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
      <div class="td-field">
        <label class="td-label" for="td-logo-h">Custom height (px)</label>
        <input id="td-logo-h" type="number" min="20" max="120" step="1" placeholder="e.g. 40"
          .value=${logo.height != null ? String(logo.height) : ""}
          @change=${(e: Event) => {
            const raw = (e.target as HTMLInputElement).value.trim();
            const n = raw === "" ? null : Number(raw);
            this.#update((r) => setLogo(r, Number.isFinite(n) && n != null ? { height: n, size: null } : { height: null }));
          }} />
      </div>` : nothing}
      <label class="td-check">
        <input type="checkbox" .checked=${!!logo.showName}
          @change=${(e: Event) => this.#update((r) => setLogo(r, { showName: (e.target as HTMLInputElement).checked }))} />
        Show site name beside the logo
      </label>`)}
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

  #setCustomFont(name: string, url: string): void {
    const clean = name.trim();
    if (!clean) return;
    this.#update((r) => {
      const font = { id: "custom", name: clean, category: "sans", files: url.trim() ? [{ url: url.trim(), weight: 400, style: "normal" as const }] : [] };
      return { ...r, fonts: { ...r.fonts, heading: font, body: font } };
    });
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
    return html`<div class="td-field">
      <span class="td-label">Custom large shadow</span>
      <span class="td-help">Offset, blur and opacity for the theme's large shadow token.</span>
      <div class="td-shadow-grid">
        <label>X <input type="number" .value=${String(cur.x)} @change=${(e: Event) => set({ ...cur, x: Number((e.target as HTMLInputElement).value) || 0 })} /></label>
        <label>Y <input type="number" .value=${String(cur.y)} @change=${(e: Event) => set({ ...cur, y: Number((e.target as HTMLInputElement).value) || 0 })} /></label>
        <label>Blur <input type="number" min="0" .value=${String(cur.blur)} @change=${(e: Event) => set({ ...cur, blur: Math.max(0, Number((e.target as HTMLInputElement).value) || 0) })} /></label>
        <label>Opacity <input type="number" min="0" max="1" step="0.01" .value=${String(cur.opacity)} @change=${(e: Event) => set({ ...cur, opacity: Number((e.target as HTMLInputElement).value) || 0 })} /></label>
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
    .td-group .td-tile, .td-group .td-preset, .td-group select, .td-group input[type="text"], .td-group textarea { background: var(--uui-color-surface); }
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
    .td-shadow-grid { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 8px; }
    .td-shadow-grid label { display: grid; gap: 4px; font-size: 12px; }
    .td-shadow-grid input { width: 100%; box-sizing: border-box; }
  `;
}

export default UmbfySkThemeDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-designer": UmbfySkThemeDesignerElement;
  }
}

