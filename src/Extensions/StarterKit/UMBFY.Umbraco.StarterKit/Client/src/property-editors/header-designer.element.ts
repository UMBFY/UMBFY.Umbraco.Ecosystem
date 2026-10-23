import { css, html, customElement, state, nothing, type CSSResultGroup } from "@umbraco-cms/backoffice/external/lit";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import {
  APPEARANCE_EDITOR_CHOICES,
  glassSettings,
  hasDock,
  isGlassAppearance,
  presetDefault,
  toHeaderDesign,
  type HeaderAppearance,
  type HeaderDesign,
  HEADER_CHOICES,
} from "../shared/header-design.js";
import { UmbfyChoiceDesignerElement, type ChoiceGroup, type ChoiceOption } from "./choice-designer.base.js";
import { controlStyles, optionGrid, stopSlider } from "../shared/visual-controls.js";
import "./layout-builder-panel.element.js";

type PreviewDevice = "desktop" | "tablet" | "mobile";
type PreviewScroll = "top" | "scrolled";
type PreviewMode = "light" | "dark";

/**
 * Header Design (SK-08.4.3): fine-tunes the chosen Header Style with fixed, validated choices. Every
 * option starts on "Default", which keeps the style exactly as designed. Appearance is separate from
 * layout (Header Style) and sticky; scroll behaviour only changes paint when configured.
 */
@customElement("umbfy-sk-header-designer")
export class UmbfySkHeaderDesignerElement extends UmbfyChoiceDesignerElement {
  protected readonly catalog = HEADER_CHOICES;
  protected readonly intro = html`Choices refine the <strong>Header Style</strong>. Layout stays on the style;
    appearance, sticky and scroll behaviour are independent. <em>Default</em> keeps the style as designed.`;
  protected readonly groups: ChoiceGroup[] = [
    {
      title: "Layout",
      options: [
        { option: "logoPosition", label: "Logo", help: "Centre splits the menu around the logo." },
        { option: "menuAlign", label: "Menu" },
        { option: "ctaPosition", label: "Buttons" },
        { option: "width", label: "Width" },
      ],
    },
    {
      title: "Size & spacing",
      options: [
        { option: "height", label: "Height" },
        { option: "paddingX", label: "Side padding" },
        { option: "paddingY", label: "Top & bottom padding" },
        { option: "menuGap", label: "Space between menu items" },
      ],
    },
    {
      title: "Appearance",
      help: "Independent of Header Style (layout) and sticky.",
      options: [
        { option: "background", label: "Initial appearance", help: "Transparent only overlays an opening Hero. Glass stays readable when blur is unsupported." },
        { option: "borderPosition", label: "Border" },
        { option: "borderWidth", label: "Border width" },
        { option: "radius", label: "Corners", help: "Most visible on the Floating style." },
        { option: "shadow", label: "Shadow" },
        { option: "offset", label: "Distance from the top", help: "Floating style only." },
      ],
    },
    {
      title: "Scrolling",
      help: "Sticky is set on the Header node. Scroll behaviour only changes appearance when you ask for it.",
      options: [
        { option: "scrollBackground", label: "Scroll behaviour" },
        { option: "scrolledAppearance", label: "Scrolled appearance", help: "Used when behaviour is Change appearance (or Solid on scroll)." },
        { option: "hideOnScroll", label: "Hide while scrolling down", help: "It comes back as soon as the visitor scrolls up.", toggle: true },
      ],
    },
    { title: "Phones", options: [{ option: "mobileLayout", label: "Menu on phones" }] },
    {
      title: "Bottom dock",
      help: "A bar of this header's own menu entries fixed to the bottom of the screen. Tick \"Show in Bottom Dock\" on menu entries to choose them; otherwise the first ones are used.",
      options: [
        { option: "dock", label: "Show the dock on", help: "Phones: below 48rem. Phones & tablets: wherever the menu button shows." },
        { option: "dockMenu", label: "Menu button", help: "In the dock: a Menu entry opens this header's menu and the header's own button is hidden where the dock shows." },
        { option: "dockItems", label: "Most menu entries", help: "The Menu and highlighted entries come on top." },
        { option: "dockAction", label: "Highlighted entry", help: "In the middle: the header's first button, or Call with the site's phone number." },
        { option: "dockLabels", label: "Labels" },
        { option: "dockStyle", label: "Shape" },
        { option: "dockBackground", label: "Colours" },
        { option: "dockHideOnScroll", label: "Hide while scrolling down", help: "It comes back when the visitor scrolls up or reaches the end of the page.", toggle: true },
      ],
    },
  ];

  @state() private _variant?: string;
  @state() private _previewDevice: PreviewDevice = "desktop";
  @state() private _previewScroll: PreviewScroll = "top";
  @state() private _previewMode: PreviewMode = "light";

  constructor() {
    super();
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, async (dataset) => {
      if (!dataset) return;
      this.observe(await dataset.propertyValueByAlias<unknown>("headerVariant"), (v) => {
        const id = Array.isArray(v) ? v[0] : v;
        this._variant = typeof id === "string" && id ? id : "standard";
      });
    });
  }

  public override set value(raw: unknown) {
    this._value = toHeaderDesign(raw) as import("../shared/choices.js").ChoiceValue;
  }

  public override get value(): import("../shared/choices.js").ChoiceValue | undefined {
    const design = this.#design();
    return Object.keys(design).length ? (design as import("../shared/choices.js").ChoiceValue) : undefined;
  }

  protected defaultLabel(option: string): string {
    return presetDefault(this._variant, option as keyof HeaderDesign);
  }

  protected override optionVisible(option: ChoiceOption, _group: ChoiceGroup): boolean {
    if (option.option === "scrolledAppearance") {
      const scroll = this._value.scrollBackground;
      return scroll === "change" || scroll === "solid";
    }
    // Appearance cards replace the plain background tiles.
    if (option.option === "background") return false;
    // The other dock options only matter once the dock is on.
    if (option.option.startsWith("dock") && option.option !== "dock") return hasDock(this.#design());
    return true;
  }

  protected override renderGroupBody(group: ChoiceGroup, options: ChoiceOption[]) {
    if (group.title === "Appearance") {
      return html`
        ${this.#appearanceCards()}
        ${this.#glassSliders()}
        ${super.renderGroupBody(group, options)}
      `;
    }
    return super.renderGroupBody(group, options);
  }

  override render() {
    return html`
      ${this.#preview()}
      ${super.render()}
      <umbfy-sk-layout-builder-panel kind="header"></umbfy-sk-layout-builder-panel>
    `;
  }

  #design(): HeaderDesign {
    return this._value as HeaderDesign;
  }

  #setAppearance(value: string | null) {
    // Prefer glass over legacy translucent for new picks; keep translucent if already stored.
    this.set("background", value);
  }

  #setGlass(key: "glassOpacity" | "glassBlur" | "glassSaturation" | "glassBorderOpacity", value: number) {
    this.set(key, value);
  }

  #appearanceCards() {
    const design = this.#design();
    const current = design.background ?? null;
    // Map translucent → glass for the pressed card so existing frosted designs highlight Frosted Glass.
    const pressed = current === "translucent" ? "glass" : current;
    return optionGrid({
      label: "Initial appearance",
      help: "Layout (Header Style) and sticky stay independent. Transparent never becomes Glass or Solid unless you choose that.",
      value: pressed,
      layout: "cards",
      inherit: { detail: this.defaultLabel("background") },
      onChange: (v) => this.#setAppearance(v),
      options: APPEARANCE_EDITOR_CHOICES.map(([value, label]) => ({
        value,
        label,
        help: this.#appearanceHelp(value),
        visual: this.#appearanceSwatch(value),
      })),
    });
  }

  #appearanceHelp(value: HeaderAppearance): string {
    switch (value) {
      case "transparent": return "Clear over an opening Hero.";
      case "solid": return "Opaque theme surface.";
      case "gradient": return "Soft fade from the surface colour.";
      case "glass": return "Frosted light glass with blur.";
      case "dark-glass": return "Frosted dark glass with blur.";
      case "brand": return "Primary colour bar.";
      case "dark": return "Inverse surface bar.";
      default: return "";
    }
  }

  #appearanceSwatch(value: HeaderAppearance) {
    const style = this.#swatchStyle(value, false);
    return html`<span class="hd-swatch" style=${style} aria-hidden="true"><span class="hd-swatch-bar"></span></span>`;
  }

  #swatchStyle(appearance: HeaderAppearance | null | undefined, scrolled: boolean): string {
    const g = glassSettings(this.#design());
    const dark = this._previewMode === "dark";
    const page = dark ? "#0f172a" : "#e2e8f0";
    const surface = dark ? "#1e293b" : "#ffffff";
    const inverse = "#0f172a";
    const brand = "#2563eb";
    const a = scrolled
      ? (this.#design().scrolledAppearance
        ?? (this.#design().scrollBackground === "solid" ? "solid" : appearance))
      : appearance;
    switch (a) {
      case "transparent":
        return `background:repeating-conic-gradient(${page} 0% 25%, ${surface} 0% 50%) 50%/12px 12px;`;
      case "gradient":
        return `background:linear-gradient(180deg,${surface},${page});`;
      case "glass":
      case "translucent":
        return `background:color-mix(in srgb, ${surface} ${g.opacity}%, transparent);backdrop-filter:saturate(${g.saturation}%) blur(${g.blur}px);border:1px solid color-mix(in srgb, #94a3b8 ${g.borderOpacity}%, transparent);`;
      case "dark-glass":
        return `background:color-mix(in srgb, ${inverse} ${g.opacity}%, transparent);color:#f8fafc;backdrop-filter:saturate(${g.saturation}%) blur(${g.blur}px);border:1px solid color-mix(in srgb, #fff ${g.borderOpacity}%, transparent);`;
      case "brand":
        return `background:${brand};color:#fff;`;
      case "dark":
        return `background:${inverse};color:#f8fafc;`;
      case "solid":
      default:
        return `background:${surface};color:${dark ? "#f8fafc" : "#0f172a"};`;
    }
  }

  #glassSliders() {
    const design = this.#design();
    if (!isGlassAppearance(design.background) && !isGlassAppearance(design.scrolledAppearance)) {
      return nothing;
    }
    const g = glassSettings(design);
    return html`<div class="hd-glass">
      <p class="cd-help">Glass fine-tuning. Blur uses <code>backdrop-filter</code>; without it the bar keeps a stronger tint so it stays readable.</p>
      ${stopSlider({
        label: "Opacity",
        value: g.opacity,
        min: 20,
        max: 100,
        stops: [40, 60, 78, 92].map((v) => ({ value: v, label: `${v}%` })),
        format: (v) => `${v}%`,
        onInput: (v) => this.#setGlass("glassOpacity", v),
        preview: html`<span class="hd-glass-preview" style=${`background:color-mix(in srgb, #fff ${g.opacity}%, transparent)`}></span>`,
      })}
      ${stopSlider({
        label: "Blur",
        value: g.blur,
        min: 0,
        max: 40,
        stops: [0, 8, 12, 24].map((v) => ({ value: v, label: `${v}` })),
        format: (v) => `${v}px`,
        onInput: (v) => this.#setGlass("glassBlur", v),
      })}
      ${stopSlider({
        label: "Saturation",
        value: g.saturation,
        min: 50,
        max: 200,
        stops: [100, 140, 180].map((v) => ({ value: v, label: `${v}%` })),
        format: (v) => `${v}%`,
        onInput: (v) => this.#setGlass("glassSaturation", v),
      })}
      ${stopSlider({
        label: "Border opacity",
        value: g.borderOpacity,
        min: 0,
        max: 100,
        stops: [0, 35, 70].map((v) => ({ value: v, label: `${v}%` })),
        format: (v) => `${v}%`,
        onInput: (v) => this.#setGlass("glassBorderOpacity", v),
      })}
      <label class="cd-check">
        <input type="checkbox" .checked=${design.glassTransition === true}
          @change=${(e: Event) => this.set("glassTransition", (e.target as HTMLInputElement).checked ? true : null)} />
        <span><span class="cd-label">Subtle transition</span><span class="cd-help">Ease between initial and scrolled appearances.</span></span>
      </label>
    </div>`;
  }

  #preview() {
    const design = this.#design();
    const floating = this._variant === "floating";
    const scrolled = this._previewScroll === "scrolled";
    const mode = this._previewMode;
    const device = this._previewDevice;
    const barStyle = this.#swatchStyle(design.background, scrolled);
    const heroDark = mode === "dark" || design.background === "transparent" || design.background === "dark-glass" || design.background === "dark";
    return html`<div class="hd-preview" data-device=${device} data-mode=${mode} data-scroll=${this._previewScroll}>
      <div class="hd-preview-toolbar" role="toolbar" aria-label="Header preview">
        ${this.#seg("Scroll", this._previewScroll, [["top", "At top"], ["scrolled", "Scrolled"]], (v) => { this._previewScroll = v as PreviewScroll; })}
        ${this.#seg("Device", device, [["desktop", "Desktop"], ["tablet", "Tablet"], ["mobile", "Mobile"]], (v) => { this._previewDevice = v as PreviewDevice; })}
        ${this.#seg("Mode", mode, [["light", "Light"], ["dark", "Dark"]], (v) => { this._previewMode = v as PreviewMode; })}
      </div>
      <div class="hd-preview-stage" style=${`background:${heroDark ? "linear-gradient(160deg,#0f172a,#334155)" : "linear-gradient(160deg,#dbeafe,#f8fafc)"}`}>
        <div class=${`hd-preview-header${floating ? " hd-preview-header--floating" : ""}${scrolled ? " is-scrolled" : ""}`}>
          <div class="hd-preview-bar" style=${barStyle}>
            <span class="hd-preview-logo"></span>
            ${device === "mobile" ? html`<span class="hd-preview-burger">☰</span>` : html`
              <span class="hd-preview-nav">Home</span>
              <span class="hd-preview-nav">About</span>
              <span class="hd-preview-nav">Services</span>
              <span class="hd-preview-cta">Contact</span>
            `}
          </div>
        </div>
        <div class="hd-preview-hero">
          <span class="hd-preview-hero-title">Hero</span>
          <span class="hd-preview-hero-copy">Header sits ${floating ? "as a floating panel" : "over the page"}.</span>
        </div>
        ${this.#previewDock()}
      </div>
    </div>`;
  }

  /** The bottom dock on the screen sizes it shows on. */
  #previewDock() {
    const design = this.#design();
    const device = this._previewDevice;
    const shows = design.dock === "always" || (design.dock === "tablet" && device !== "desktop") || (design.dock === "phone" && device === "mobile");
    if (!shows) return nothing;
    const labels = design.dockLabels ?? "below";
    const entries = ["Home", "About", "Services", "Contact"].slice(0, Number(design.dockItems ?? 4));
    const action = design.dockAction === "phone" ? "Call" : design.dockAction === "button" ? "Book" : null;
    const items = [...entries];
    if (action) items.splice(Math.floor(entries.length / 2), 0, action);
    if (design.dockMenu !== "header") items.push("Menu");
    return html`<div class=${`hd-preview-dock hd-preview-dock--${design.dockStyle ?? "bar"} hd-preview-dock--${design.dockBackground ?? "solid"}`} aria-hidden="true">
      ${items.map((label, i) => html`<span class=${`hd-preview-dock-item${label === action ? " is-action" : ""}${i === 0 ? " is-active" : ""}`}>
        ${labels !== "text" ? html`<span class="hd-preview-dock-icon"></span>` : nothing}
        ${labels !== "icons" ? html`<span>${label}</span>` : nothing}
      </span>`)}
    </div>`;
  }

  #seg(label: string, value: string, options: ReadonlyArray<[string, string]>, onChange: (v: string) => void) {
    return html`<div class="hd-seg" role="radiogroup" aria-label=${label}>
      ${options.map(([id, name]) => html`<button type="button" role="radio" aria-checked=${value === id ? "true" : "false"}
        @click=${() => onChange(id)}>${name}</button>`)}
    </div>`;
  }

  static override styles: CSSResultGroup = [
    UmbfyChoiceDesignerElement.styles,
    controlStyles,
    css`
      .hd-preview { margin-bottom: 14px; border: 1px solid var(--uui-color-border); border-radius: 12px; overflow: hidden; background: var(--uui-color-surface); }
      .hd-preview-toolbar { display: flex; flex-wrap: wrap; gap: 8px; padding: 10px 12px; border-bottom: 1px solid var(--uui-color-border); }
      .hd-seg { display: inline-flex; border: 1px solid var(--uui-color-border); border-radius: 8px; overflow: hidden; }
      .hd-seg button {
        font: inherit; font-size: 12px; padding: 5px 10px; border: 0; background: var(--uui-color-surface); color: inherit; cursor: pointer;
      }
      .hd-seg button[aria-checked="true"] { background: var(--uui-color-selected); color: var(--uui-color-selected-contrast); }
      .hd-preview-stage { position: relative; min-height: 148px; padding-top: 8px; }
      .hd-preview[data-device="tablet"] .hd-preview-stage { max-width: 420px; margin-inline: auto; }
      .hd-preview[data-device="mobile"] .hd-preview-stage { max-width: 280px; margin-inline: auto; }
      .hd-preview-header { position: absolute; inset-inline: 0; top: 0; z-index: 2; padding: 8px 10px 0; }
      .hd-preview-header--floating { padding-inline: 16px; }
      .hd-preview-bar {
        display: flex; align-items: center; gap: 12px; min-height: 40px; padding: 0 12px;
        border-radius: 0; font-size: 11px; font-weight: 600; color: inherit;
        box-shadow: 0 1px 0 color-mix(in srgb, currentColor 12%, transparent);
      }
      .hd-preview-header--floating .hd-preview-bar { border-radius: 12px; box-shadow: 0 4px 14px rgba(15,23,42,.12); }
      .hd-preview-logo { width: 48px; height: 10px; border-radius: 3px; background: linear-gradient(90deg, currentColor, color-mix(in srgb, currentColor 40%, transparent)); opacity: .85; }
      .hd-preview-nav { opacity: .9; }
      .hd-preview-cta { margin-inline-start: auto; padding: 4px 8px; border-radius: 6px; background: color-mix(in srgb, currentColor 14%, transparent); }
      .hd-preview-burger { margin-inline-start: auto; }
      .hd-preview-hero { padding: 56px 16px 20px; color: #f8fafc; display: grid; gap: 4px; }
      .hd-preview[data-mode="light"] .hd-preview-hero { color: #0f172a; }
      .hd-preview-hero-title { font-weight: 800; font-size: 18px; letter-spacing: -.02em; }
      .hd-preview-hero-copy { font-size: 12px; opacity: .85; }
      .hd-preview-dock {
        position: absolute; inset-inline: 0; bottom: 0; z-index: 3; display: flex; padding: 4px 6px;
        background: #fff; color: #475569; border-top: 1px solid #e2e8f0; font-size: 9px; font-weight: 600;
      }
      .hd-preview-dock--floating { inset-inline: 10px; bottom: 8px; border: 1px solid #e2e8f0; border-radius: 12px; box-shadow: 0 6px 16px rgba(15,23,42,.18); }
      .hd-preview-dock--glass { background: rgba(255,255,255,.78); backdrop-filter: blur(8px); }
      .hd-preview-dock--brand { background: #2563eb; color: rgba(255,255,255,.8); border-color: transparent; }
      .hd-preview-dock--dark { background: #0f172a; color: rgba(255,255,255,.72); border-color: transparent; }
      .hd-preview-dock-item { flex: 1; display: grid; justify-items: center; gap: 2px; padding: 4px 2px; border-radius: 999px; }
      .hd-preview-dock-item.is-active { color: #2563eb; }
      .hd-preview-dock--brand .hd-preview-dock-item.is-active, .hd-preview-dock--dark .hd-preview-dock-item.is-active { color: #fff; }
      .hd-preview-dock-item.is-action { background: #2563eb; color: #fff; }
      .hd-preview-dock--brand .hd-preview-dock-item.is-action { background: #fff; color: #2563eb; }
      .hd-preview-dock-icon { width: 12px; height: 12px; border-radius: 3px; background: currentColor; opacity: .8; }
      .hd-preview-stage:has(.hd-preview-dock) { padding-bottom: 44px; }
      .hd-swatch {
        display: block; width: 100%; height: 36px; border-radius: 8px; overflow: hidden;
        background: repeating-conic-gradient(#e4e4e7 0% 25%, #fff 0% 50%) 50% / 10px 10px;
      }
      .hd-swatch-bar { display: block; height: 100%; }
      .hd-glass { border-top: 1px solid var(--uui-color-border); margin-top: 8px; padding-top: 4px; }
      .hd-glass-preview { display: block; width: 40px; height: 28px; border-radius: 6px; background: #fff; box-shadow: inset 0 0 0 1px #cbd5e1; }
      code { font-size: 11px; }
    `,
  ];
}

export default UmbfySkHeaderDesignerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-header-designer": UmbfySkHeaderDesignerElement;
  }
}
