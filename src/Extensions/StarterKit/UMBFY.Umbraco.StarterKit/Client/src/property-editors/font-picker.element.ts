import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_CONTEXT } from "@umbraco-cms/backoffice/property";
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
/** The body font is judged on running text, not a headline. */
const BODY_SAMPLE = "Body text reads like this, line after line.";

/** Where a font comes from: the first choice an editor makes, before the font itself. */
export type FontProvider = "google" | "system" | typeof LIBRARY | typeof CUSTOM;

const PROVIDERS: { value: FontProvider; label: string; note: string; icon: string }[] = [
  { value: "google", label: "Google Fonts", note: "Hundreds of web fonts", icon: "icon-globe" },
  { value: "system", label: "System fonts", note: "Download nothing", icon: "icon-desktop" },
  { value: LIBRARY, label: "Your fonts", note: "Uploaded under Your fonts", icon: "icon-cloud-upload" },
  { value: CUSTOM, label: "Own font (earlier)", note: "Advanced › Own font", icon: "icon-book-alt" },
];

/**
 * The sources offered (0.105). A font of the site's own is uploaded once, under Fonts › Your fonts, and picked
 * here from "Your fonts"; the earlier per-field "Your own font" stays only for a theme that still uses it, so
 * there is one way to add a font.
 */
export function providersFor(selected: string): typeof PROVIDERS {
  return PROVIDERS.filter((p) => p.value !== CUSTOM || selected === CUSTOM);
}

/** Google's categories, the only provider long enough to need them. */
const GOOGLE_FILTERS = [
  { value: "all", label: "All" },
  { value: "sans", label: "Sans" },
  { value: "serif", label: "Serif" },
  { value: "display", label: "Display" },
  { value: "mono", label: "Mono" },
];

/**
 * The provider a stored value belongs to: "custom", a library face, or the catalogue's source. A value nobody
 * knows yet opens on Google Fonts, the longest list, where the stored value is still shown.
 */
export function providerOf(value: string, libraryIds: readonly string[]): FontProvider {
  if (value === CUSTOM) return CUSTOM;
  if (libraryIds.includes(value)) return LIBRARY;
  if (value.startsWith("system:")) return "system";
  return "google";
}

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
  /** What each specimen says: a headline for heading fonts, running text for the body font. */
  @state() private _sample = SAMPLE;
  /** The provider tile the editor opened; until then, the stored value's own. */
  @state() private _provider?: FontProvider;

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
    this.consumeContext(UMB_PROPERTY_CONTEXT, (property) => {
      this.observe(property?.alias, (alias) => {
        this._sample = typeof alias === "string" && /body/i.test(alias) ? BODY_SAMPLE : SAMPLE;
      });
    });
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

  /** Opening "Your own font" is the choice itself; any other provider only shows its fonts. */
  #openProvider(provider: FontProvider): void {
    if (this.readonly) return;
    this._provider = provider;
    this._search = "";
    this._filter = "all";
    if (provider === CUSTOM) this.#choose(CUSTOM);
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
    loadFontSpecimens(google.map((f) => f.name), SAMPLE + BODY_SAMPLE + google.map((f) => f.name).join(""));
    const provider = this._provider ?? providerOf(this._selected, this._library.map((f) => f.id));
    const all = [
      // The theme's own Font Library: a face added there once is picked here by name, instead of its name,
      // fallback category and files being typed again beside every role (V1 issue #434).
      ...this._library.map((f) => ({ value: f.id, label: f.name, family: f.stack, group: LIBRARY, provider: LIBRARY })),
      ...this._fonts.map((f) => ({
        value: f.id,
        label: f.name,
        family: f.stack,
        group: f.source === "system" ? "system" : f.category,
        provider: f.source === "system" ? "system" : "google",
      })),
      ...(this.#unknown()
        ? [{ value: this._selected, label: this._selected, family: FALLBACK, group: "all", provider: providerOf(this._selected, []), badge: "Stored" }]
        : []),
    ];
    const items = all.filter((i) => i.provider === provider);
    const counts: Record<string, number> = {};
    for (const i of all) counts[i.provider] = (counts[i.provider] ?? 0) + 1;

    return html`<div class="sk-font-picker">
      <div class="sk-providers" role="radiogroup" aria-label="Where the font comes from">
        ${providersFor(this._selected).map((p) => {
          const on = p.value === provider;
          const count = p.value === CUSTOM ? undefined : counts[p.value] ?? 0;
          return html`<button
            type="button"
            role="radio"
            class="sk-provider"
            aria-checked=${on ? "true" : "false"}
            ?disabled=${this.readonly}
            @click=${() => this.#openProvider(p.value)}
          >
            <uui-icon name=${p.icon}></uui-icon>
            <strong>${p.label}</strong>
            <small>${count === undefined ? p.note : `${p.note} · ${count}`}</small>
          </button>`;
        })}
      </div>
      ${provider === CUSTOM
        ? nothing
        : provider === LIBRARY && items.length === 0
          ? nothing
          : specimenPicker({
              label: PROVIDERS.find((p) => p.value === provider)!.label,
              value: this._selected,
              items,
              sample: this._sample,
              search: this._search,
              onSearch: (text) => (this._search = text),
              filters: provider === "google" ? GOOGLE_FILTERS : [],
              filter: provider === "google" ? this._filter : "all",
              onFilter: (value) => (this._filter = value),
              onChange: (id) => this.#choose(id),
            })}
      ${provider === LIBRARY && this._library.length === 0
        ? html`<p class="sk-font-note" role="status">
            No fonts of your own yet. Upload the .woff2 files to Media, add them under
            <strong>Fonts › Your fonts</strong>, and they appear here by name.
          </p>`
        : nothing}
      ${this._selected === CUSTOM
        ? html`<p class="sk-font-note" role="status">
            This theme uses an own font set up in an earlier version; its name and files are under
            <strong>Advanced › Own font (earlier versions)</strong>. Adding it under Fonts › Your fonts and
            picking it there is simpler.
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
      .sk-providers {
        display: grid; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); gap: 8px; margin-bottom: 12px;
      }
      .sk-provider {
        display: grid; gap: 2px; justify-items: start; padding: 10px 12px; text-align: left; cursor: pointer;
        border: 1px solid var(--uui-color-border); border-radius: 6px; background: var(--uui-color-surface);
        color: var(--uui-color-text); font: inherit;
      }
      .sk-provider uui-icon { font-size: 18px; color: var(--uui-color-text-alt); }
      .sk-provider small { color: var(--uui-color-text-alt); font-size: 11px; }
      .sk-provider:hover:not([disabled]) { border-color: var(--uui-color-border-emphasis); }
      .sk-provider[aria-checked="true"] {
        border-color: var(--uui-color-selected); box-shadow: inset 0 0 0 1px var(--uui-color-selected);
      }
      .sk-provider[aria-checked="true"] uui-icon { color: var(--uui-color-selected); }
      .sk-provider:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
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
