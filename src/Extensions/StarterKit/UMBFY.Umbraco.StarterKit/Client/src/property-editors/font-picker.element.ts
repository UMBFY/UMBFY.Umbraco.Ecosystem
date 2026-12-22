import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { serverErrorMessage } from "../api/starter-kit.api.js";
import { fetchThemeFonts, type ThemeDesignerFont } from "../api/theme-designer.api.js";
import { controlStyles, loadFontSpecimens, specimenPicker } from "../shared/visual-controls.js";
import { consumeDesignPalette } from "../shared/design-palette.js";
import type { DesignLibraryFont } from "../api/design.api.js";

/** The value an editor stores for a font of the site's own; the name, category and files are their own fields. */
const CUSTOM = "custom";

/** The group a face from this theme's own Font Library sits in. */
const LIBRARY = "library";

const SAMPLE = "Heading looks like this";

const FILTERS = [
  { value: "all", label: "All" },
  { value: "system", label: "No download" },
  { value: "sans", label: "Sans" },
  { value: "serif", label: "Serif" },
  { value: "display", label: "Display" },
  { value: "mono", label: "Mono" },
  { value: LIBRARY, label: "This theme" },
  { value: CUSTOM, label: "Your own" },
];

/** Fallbacks for the specimen of a font that has no stack yet (a site's own font). */
const FALLBACK = "system-ui, -apple-system, \"Segoe UI\", Roboto, sans-serif";

/**
 * UMBFY Font Picker (V1 issue #434): the theme's heading and body font fields.
 *
 * The field stores a catalogue id — `system:sans`, `google:inter` — or `custom` for a font of the site's own,
 * whose family name, fallback category and Media-library files are the fields beside it. The options come from
 * the package's own catalogue through the scoped API, and every web font is drawn in itself (Google serves only
 * the glyphs of the sample), so the editor chooses by looking rather than by typing an id.
 *
 * A stored id the catalogue does not know is kept and reported rather than dropped, so an upgrade that has not
 * reached this server, or a hand-written value, survives a save.
 */
@customElement("umbfy-sk-font-picker")
export class UmbfySkFontPickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._selected = typeof raw === "string" ? raw.trim() : "";
  }

  public get value(): string | undefined {
    return this._selected.length ? this._selected : undefined;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _selected = "";
  @state() private _fonts: ThemeDesignerFont[] = [];
  @state() private _library: DesignLibraryFont[] = [];
  @state() private _loaded = false;
  @state() private _error?: string;
  @state() private _search = "";
  @state() private _filter = "all";

  #getConfig?: StarterKitAuthConfigProvider;

  constructor() {
    super();
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      void this.#load();
    });
    // The theme being edited resolves to itself in the scoped design API, so the Font Library listed here is
    // the one on this theme's Fonts tab, not another site's.
    consumeDesignPalette(this, (palette) => {
      this._library = palette?.fonts ?? [];
    });
  }

  async #load(): Promise<void> {
    if (!this.#getConfig) return;
    try {
      this._fonts = await fetchThemeFonts(this.#getConfig);
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The font list could not be loaded, so only the stored value is shown.";
    } finally {
      this._loaded = true;
    }
  }

  #choose(id: string): void {
    if (this.readonly || id === this._selected) return;
    this._selected = id;
    this.dispatchEvent(new UmbChangeEvent());
  }

  /** True when a value is stored that is neither "custom" nor a font the catalogue knows. */
  #unknown(): boolean {
    return this._loaded
      && this._selected.length > 0
      && this._selected !== CUSTOM
      && !this._fonts.some((f) => f.id === this._selected)
      && !this._library.some((f) => f.id === this._selected);
  }

  override render() {
    const google = this._fonts.filter((f) => f.source === "google");
    loadFontSpecimens(google.map((f) => f.name), SAMPLE + google.map((f) => f.name).join(""));
    const items = [
      // The theme's own Font Library first: a face added there once is picked here by name, instead of its
      // name, fallback category and files being typed again beside every role (V1 issue #434).
      ...this._library.map((f) => ({
        value: f.id,
        label: f.name,
        family: f.stack,
        group: LIBRARY,
        badge: "Font Library",
      })),
      { value: CUSTOM, label: "Your own font", family: FALLBACK, group: CUSTOM, badge: "From Media" },
      ...this._fonts.map((f) => ({
        value: f.id,
        label: f.name,
        family: f.stack,
        group: f.source === "system" ? "system" : f.category,
        badge: f.source === "system" ? "No download" : undefined,
      })),
      ...(this.#unknown()
        ? [{ value: this._selected, label: this._selected, family: FALLBACK, group: "all", badge: "Stored" }]
        : []),
    ];

    return html`<div class="sk-font-picker">
      ${specimenPicker({
        label: "Font",
        value: this._selected,
        items,
        sample: SAMPLE,
        search: this._search,
        onSearch: (text) => (this._search = text),
        filters: FILTERS,
        filter: this._filter,
        onFilter: (value) => (this._filter = value),
        onChange: (id) => this.#choose(id),
      })}
      ${this._library.length === 0 && this._selected !== CUSTOM
        ? html`<p class="sk-font-note" role="status">
            Adding a face to this theme's <strong>Font Library</strong> makes it pickable here by name, for
            headings, body text and any typography role, with its weights and files described once.
          </p>`
        : nothing}
      ${this._selected === CUSTOM
        ? html`<p class="sk-font-note" role="status">
            Fill in the font name, the category it falls back to and the .woff2 files below. Until a file is
            added, the fallback stack is used.
          </p>`
        : nothing}
      ${this.#unknown()
        ? html`<p class="sk-font-note" role="status">
            <strong>${this._selected}</strong> is not in this version's font list. The value is kept until you
            choose another, so nothing is lost by saving.
          </p>`
        : nothing}
      ${this._error ? html`<p class="sk-font-note" role="status">${this._error}</p>` : nothing}
    </div>`;
  }

  static override styles = [
    controlStyles,
    css`
      :host { display: block; }
      .sk-font-picker .vc-specimen-list { max-height: 22rem; overflow-y: auto; }
      .sk-font-note {
        margin: 8px 0 0; padding: 6px 8px; font-size: 11px; line-height: 1.35;
        border-radius: 4px; border-left: 3px solid var(--uui-color-border-emphasis, #c4c4c4);
        background: var(--uui-color-surface-alt); color: var(--uui-color-text);
      }
    `,
  ];
}

export default UmbfySkFontPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-font-picker": UmbfySkFontPickerElement;
  }
}
