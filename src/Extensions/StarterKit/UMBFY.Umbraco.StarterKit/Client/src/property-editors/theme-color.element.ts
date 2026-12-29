import { html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_CONTEXT } from "@umbraco-cms/backoffice/property";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignPalette } from "../api/design.api.js";
import { controlStyles } from "../shared/visual-controls.js";
import { colourDots, colourFieldStyles, colourValueRow } from "../shared/colour-field.js";
import { observeDocumentDraft } from "../shared/theme-draft.js";
import { loadThemeSources, type ThemeSources } from "../api/theme-designer.api.js";
import { colourSource, sameValue } from "../shared/theme-sources.js";
import { paletteSwatches, readPaletteValue } from "../shared/palette-library.js";
import { THEME_COLOUR_FIELDS, themeSwatches, type Swatch } from "../shared/theme-swatches.js";

/** The words the page background accepts beside a hex value; the theme turns each into a tinted surface. */
const BACKGROUND_WORDS = [
  { value: "white", label: "White", swatch: "#ffffff" },
  { value: "warm", label: "Warm", swatch: "#fdf8f3" },
  { value: "cool", label: "Cool", swatch: "#f4f7fb" },
  { value: "tinted", label: "Tinted", swatch: "#f3f2fb" },
];

const HEX = /^#(?:[0-9a-f]{3}|[0-9a-f]{6})$/i;

/** A colour the theme already uses, offered as a one-click choice. */
interface Suggestion {
  value: string;
  label: string;
}

const expand = (hex: string): string =>
  hex.length === 4 ? `#${hex[1]}${hex[1]}${hex[2]}${hex[2]}${hex[3]}${hex[3]}` : hex.toLowerCase();

/**
 * UMBFY Theme Colour (V1 issue #434): one colour field of a theme.
 *
 * The core eye-dropper showed a bare swatch: an editor could not read the value, could not reuse a colour the
 * theme already has, and an empty field looked broken rather than derived. This field shows the value, offers
 * the colours of the theme's own schemes, and says in words what an empty field means, which is what most of
 * these properties want — "leave empty to derive it from the primary colour".
 *
 * The stored value is unchanged: a hex string, or for the page background one of the words above. Anything
 * else the server knows is kept as typed and shown, so a hand-written or newer value survives a save.
 */
@customElement("umbfy-sk-theme-color")
export class UmbfySkThemeColorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = typeof raw === "string" ? raw.trim() : "";
  }

  public get value(): string | undefined {
    return this._value.length ? this._value : undefined;
  }

  /** Editor settings: `words` set to `backgrounds` turns on the page-background words. */
  @property({ attribute: false })
  public set config(config: UmbPropertyEditorConfigCollection | undefined) {
    this._words = (config?.getValueByAlias<string>("words") ?? "") === "backgrounds";
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value = "";
  @state() private _words = false;
  @state() private _palette?: DesignPalette;
  @state() private _draft: Record<string, unknown> = {};
  @state() private _alias = "";
  @state() private _sources?: ThemeSources;

  constructor() {
    super();
    // The suggestions are a convenience: without a palette the field still edits its own value.
    consumeDesignPalette(this, (palette) => {
      this._palette = palette;
    });
    // 0.105: the theme's own colour fields as they stand on the open draft, so the choices follow a ready palette
    // or any colour change at once, before a save. The document's workspace (not a block's) holds the draft; a
    // Button or Section style block reaches it through its block manager, so its colours follow the theme too.
    observeDocumentDraft(
      this,
      [...THEME_COLOUR_FIELDS.map(([alias]) => alias), "colorPalette", "basedOn"],
      (alias, value) => {
        this._draft = { ...this._draft, [alias]: value };
      },
    );
    this.consumeContext(UMB_PROPERTY_CONTEXT, (property) => {
      this._alias = property?.getAlias() ?? "";
    });
    // Reset is a convenience too: without the designs and palettes the field simply does not offer it.
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      loadThemeSources(async () => auth.getOpenApiConfiguration()).then(
        (sources) => (this._sources = sources),
        () => undefined,
      );
    });
  }

  /** Back to the palette's or design's colour, on one of the theme's own colour fields that differs from it. */
  get #reset(): { title: string; onReset: () => void } | undefined {
    if (!this._sources || !THEME_COLOUR_FIELDS.every(([alias]) => alias in this._draft)) return undefined;
    if (!THEME_COLOUR_FIELDS.some(([alias]) => alias === this._alias)) return undefined;
    const source = colourSource(this._draft, this._sources.palettes, this._sources.presets);
    const original = source?.values[this._alias] ?? "";
    if (!source || sameValue(this._value, original)) return undefined;
    return { title: `Reset to ${source.name}: ${original || "empty"}`, onReset: () => this.#commit(original) };
  }

  /** The draft's colours and their variations; empty outside a theme or before it has colours. */
  get #live(): { colours: Swatch[]; variations: Swatch[] } {
    return themeSwatches(this._draft);
  }

  get #wordsAllowed(): boolean {
    return this._words;
  }

  /** Every distinct colour the theme's schemes use, named by where it comes from. */
  get #suggestions(): Suggestion[] {
    const seen = new Set<string>();
    const out: Suggestion[] = [];
    for (const scheme of this._palette?.schemes ?? []) {
      for (const [role, value] of [
        ["background", scheme.background],
        ["text", scheme.foreground],
        ["link", scheme.link],
        ["border", scheme.border],
      ] as const) {
        if (!HEX.test(value ?? "")) continue;
        const hex = expand(value);
        if (seen.has(hex)) continue;
        seen.add(hex);
        out.push({ value: hex, label: `${scheme.name} ${role}` });
      }
    }

    return out.slice(0, 12);
  }

  #commit(next: string): void {
    this._value = next;
    this.dispatchEvent(new UmbChangeEvent());
  }

  #typed(event: Event): void {
    const raw = (event.target as HTMLInputElement).value.trim();
    this.#commit(raw.length && !raw.startsWith("#") && HEX.test(`#${raw}`) ? `#${raw}` : raw);
  }

  /** What the swatch and the colour input show: the stored hex, a word's colour, or nothing. */
  get #shown(): string | undefined {
    if (HEX.test(this._value)) return expand(this._value);
    return BACKGROUND_WORDS.find((w) => w.value === this._value)?.swatch;
  }

  override render() {
    const shown = this.#shown;
    const unknown = this._value.length > 0 && !shown;
    return html`
      ${colourValueRow({
        value: this._value, shown, readonly: this.readonly,
        placeholder: this.#wordsAllowed ? "#1e3a5f, or white / warm / cool / tinted" : "Derived from the theme",
        onPick: (value) => this.#commit(expand(value)),
        onText: (event) => this.#typed(event),
        onClear: () => this.#commit(""),
        reset: this.#reset,
      })}
      ${unknown
        ? html`<p class="note">This value is kept as it is: the backoffice does not recognise it as a colour.</p>`
        : nothing}
      ${this._value.length ? nothing : html`<p class="note">Empty: the theme derives this colour.</p>`}
      ${this.#wordsAllowed
        ? html`<div class="chips">
            ${BACKGROUND_WORDS.map(
              (w) => html`<button
                type="button"
                class="chip ${this._value === w.value ? "on" : ""}"
                ?disabled=${this.readonly}
                @click=${() => this.#commit(w.value)}>
                <span class="dot" style="--c:${w.swatch}"></span>${w.label}
              </button>`,
            )}
          </div>`
        : nothing}
      ${this.#renderSuggestions()}
    `;
  }

  #dots(swatches: Swatch[]) {
    return colourDots(swatches.map((swatch) => ({
      value: swatch.value, colour: swatch.value, label: swatch.label,
    })), expand(this._value), (value) => this.#commit(value), this.readonly);
  }

  #renderSuggestions() {
    const live = this.#live;
    // 0.105: the colours of the palettes this theme saved, each once and none already offered above.
    const own = paletteSwatches(
      readPaletteValue(this._draft.colorPalette).custom,
      new Set([...live.colours, ...live.variations].map((s) => s.value)),
    );
    const ownRow = own.length
      ? html`<div class="suggestions">
          <span class="caption">Your palettes</span>
          ${this.#dots(own)}
        </div>`
      : nothing;
    if (live.colours.length) {
      return html`<div class="suggestions">
          <span class="caption">This theme's colours</span>
          ${this.#dots(live.colours)}
        </div>
        ${live.variations.length
          ? html`<div class="suggestions">
              <span class="caption">Lighter and darker</span>
              ${this.#dots(live.variations)}
            </div>`
          : nothing}
        ${ownRow}`;
    }

    return this.#suggestions.length
      ? html`<div class="suggestions">
          <span class="caption">From this theme</span>
          ${this.#dots(this.#suggestions)}
        </div>`
      : nothing;
  }

  static override styles = [
    controlStyles,
    colourFieldStyles,
  ];
}

export default UmbfySkThemeColorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-color": UmbfySkThemeColorElement;
  }
}
