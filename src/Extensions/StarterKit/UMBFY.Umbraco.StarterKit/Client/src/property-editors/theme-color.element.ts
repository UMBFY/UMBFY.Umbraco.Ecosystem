import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorConfigCollection } from "@umbraco-cms/backoffice/property-editor";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignPalette } from "../api/design.api.js";
import { controlStyles } from "../shared/visual-controls.js";
import { observeDocumentDraft } from "../shared/theme-draft.js";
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
      [...THEME_COLOUR_FIELDS.map(([alias]) => alias), "colorPalette"],
      (alias, value) => {
        this._draft = { ...this._draft, [alias]: value };
      },
    );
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
      <div class="row">
        <label class="swatch ${shown ? "" : "empty"}" style=${shown ? `--c:${shown}` : ""}>
          <input
            type="color"
            .value=${shown ?? "#ffffff"}
            ?disabled=${this.readonly}
            @input=${(e: Event) => this.#commit(expand((e.target as HTMLInputElement).value))} />
        </label>
        <input
          class="hex"
          type="text"
          spellcheck="false"
          placeholder=${this.#wordsAllowed ? "#1e3a5f, or white / warm / cool / tinted" : "Derived from the theme"}
          .value=${this._value}
          ?disabled=${this.readonly}
          @change=${(e: Event) => this.#typed(e)} />
        ${this._value.length
          ? html`<button type="button" class="clear" ?disabled=${this.readonly} @click=${() => this.#commit("")}>
              Clear
            </button>`
          : nothing}
      </div>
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
    return html`<div class="dots">
      ${swatches.map(
        (s) => html`<button
          type="button"
          class="pick ${expand(this._value) === s.value ? "on" : ""}"
          title=${`${s.label} · ${s.value}`}
          aria-label=${`${s.label} ${s.value}`}
          ?disabled=${this.readonly}
          style="--c:${s.value}"
          @click=${() => this.#commit(s.value)}></button>`,
      )}
    </div>`;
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
    css`
      :host {
        display: block;
      }
      .row {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3, 9px);
      }
      .swatch {
        position: relative;
        width: 38px;
        height: 38px;
        border-radius: 6px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        background: var(--c, transparent);
        cursor: pointer;
        flex: 0 0 auto;
      }
      .swatch.empty {
        background-image: linear-gradient(45deg, #e9e9eb 25%, transparent 25%),
          linear-gradient(-45deg, #e9e9eb 25%, transparent 25%),
          linear-gradient(45deg, transparent 75%, #e9e9eb 75%),
          linear-gradient(-45deg, transparent 75%, #e9e9eb 75%);
        background-size: 10px 10px;
        background-position: 0 0, 0 5px, 5px -5px, -5px 0;
      }
      .swatch input {
        position: absolute;
        inset: 0;
        opacity: 0;
        width: 100%;
        height: 100%;
        cursor: pointer;
      }
      .hex {
        flex: 1 1 auto;
        min-width: 0;
        max-width: 22rem;
        height: 38px;
        padding: 0 var(--uui-size-space-3, 9px);
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 4px;
        font: inherit;
        font-variant-numeric: tabular-nums;
      }
      .hex:focus-visible,
      .swatch:focus-within {
        outline: 2px solid var(--uui-color-focus, #3879ff);
        outline-offset: 1px;
      }
      .clear {
        height: 38px;
        padding: 0 var(--uui-size-space-3, 9px);
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 4px;
        background: var(--uui-color-surface, #fff);
        cursor: pointer;
      }
      .note {
        margin: var(--uui-size-space-2, 6px) 0 0;
        color: var(--uui-color-text-alt, #68676b);
        font-size: var(--uui-type-small-size, 12px);
      }
      .chips {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2, 6px);
        margin-top: var(--uui-size-space-3, 9px);
      }
      .chip {
        display: inline-flex;
        align-items: center;
        gap: 6px;
        padding: 4px 10px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        border-radius: 999px;
        background: var(--uui-color-surface, #fff);
        cursor: pointer;
        font: inherit;
      }
      .chip.on {
        border-color: var(--uui-color-selected, #3544b1);
        box-shadow: inset 0 0 0 1px var(--uui-color-selected, #3544b1);
      }
      .dot {
        width: 12px;
        height: 12px;
        border-radius: 50%;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        background: var(--c);
      }
      .suggestions {
        margin-top: var(--uui-size-space-3, 9px);
      }
      .caption {
        display: block;
        color: var(--uui-color-text-alt, #68676b);
        font-size: var(--uui-type-small-size, 12px);
        margin-bottom: var(--uui-size-space-2, 6px);
      }
      .dots {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2, 6px);
      }
      .pick {
        width: 26px;
        height: 26px;
        padding: 0;
        border-radius: 6px;
        border: 1px solid var(--uui-color-border, #d8d7d9);
        background: var(--c);
        cursor: pointer;
      }
      .pick.on {
        box-shadow: 0 0 0 2px var(--uui-color-selected, #3544b1);
      }
      .pick:focus-visible,
      .chip:focus-visible,
      .clear:focus-visible {
        outline: 2px solid var(--uui-color-focus, #3879ff);
        outline-offset: 2px;
      }
      :host([readonly]) .swatch,
      :host([readonly]) .pick,
      :host([readonly]) .chip {
        cursor: default;
        opacity: 0.7;
      }
    `,
  ];
}

export default UmbfySkThemeColorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-color": UmbfySkThemeColorElement;
  }
}
