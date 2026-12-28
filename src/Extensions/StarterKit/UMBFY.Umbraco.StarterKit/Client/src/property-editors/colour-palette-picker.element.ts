import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPalette, type ThemeDesignerPreset } from "../api/theme-designer.api.js";
import { editorStyles } from "../shared/styles.js";
import { THEME_COLOUR_FIELDS, asHex } from "../shared/theme-swatches.js";
import { UMB_MODAL_MANAGER_CONTEXT, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMBFY_PALETTE_MODAL } from "../modals/palette-modal.token.js";
import { UMBFY_REPLACE_VALUES_MODAL } from "../modals/replace-values-modal.token.js";
import { COLOUR_BLOCKS, changedColours, colourSource, coloursReplaced, type ColourSource } from "../shared/theme-sources.js";
import {
  MAX_CUSTOM_PALETTES,
  MAX_NAME,
  cleanValues,
  nextPaletteId,
  paletteChecks,
  readPaletteValue,
  writePaletteValue,
  type CustomPalette,
  type PaletteFieldValue,
} from "../shared/palette-library.js";

/** The colours a card draws, in the order a page shows them: brand, second, highlight, page, dark sections. */
export const SWATCH_ALIASES = ["colorPrimary", "colorSecondary", "colorAccent", "colorBackground", "colorDark"] as const;

/**
 * What using a palette writes to a colour field: its colour, or null to leave the field alone. One of the theme's own
 * palettes lists only the colours it had; it clears the others so the theme derives them, as when it was saved.
 */
export function paletteWrites(palette: { id: string; values: Record<string, string> }, alias: string): string | null {
  return palette.values[alias] ?? (palette.id.startsWith("custom-") ? "" : null);
}

/** True when the Colours tab still holds exactly what the palette wrote. */
export function matchesPalette(palette: Pick<ThemeDesignerPalette, "values">, current: Record<string, unknown>): boolean {
  return Object.entries(palette.values).every(
    ([alias, value]) => typeof current[alias] === "string" && (current[alias] as string).toLowerCase() === value.toLowerCase(),
  );
}

/**
 * UMBFY Colour Palette (0.105): ready colour combinations for a theme's Colours tab. Picking one fills every colour
 * field on the open draft through the property dataset, as the "Based on" picker does, so the colour fields stay
 * the one owner of each value: Save and Publish save them, Discard changes undoes them. This property only keeps
 * the id of the palette last applied, and says when the colours have since been changed by hand.
 */
@customElement("umbfy-sk-colour-palette-picker")
export class UmbfySkColourPalettePickerElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = readPaletteValue(raw);
  }

  /** A bare id, or (once the theme has palettes of its own) JSON holding them as well. */
  public get value(): string {
    return writePaletteValue(this._value);
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: PaletteFieldValue = { selected: "", custom: [] };
  @state() private _palettes: ThemeDesignerPalette[] = [];
  @state() private _presets: ThemeDesignerPreset[] = [];
  @state() private _current: Record<string, unknown> = {};
  @state() private _error?: string;
  #getConfig?: StarterKitAuthConfigProvider;
  #dataset?: typeof UMB_PROPERTY_DATASET_CONTEXT.TYPE;

  constructor() {
    super();
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, (dataset) => {
      this.#dataset = dataset ?? undefined;
      void this.#watchColours();
    });
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      void this.#load();
    });
  }

  async #load(): Promise<void> {
    if (!this.#getConfig) return;
    try {
      const options = await fetchThemeDesignerOptions(this.#getConfig, undefined);
      this._palettes = options.palettes ?? [];
      this._presets = options.presets ?? [];
      void this.#watchColours();
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The palettes could not be loaded. Reload the page to try again.";
    }
  }

  /** Follows the colour fields, so the card can say whether the colours still are the palette's. */
  async #watchColours(): Promise<void> {
    const dataset = this.#dataset;
    if (!dataset) return;
    const aliases = new Set<string>(["basedOn", ...THEME_COLOUR_FIELDS.map(([alias]) => alias), ...this._palettes.flatMap((p) => Object.keys(p.values))]);
    for (const alias of aliases) {
      this.observe(
        await dataset.propertyValueByAlias(alias),
        (value) => {
          this._current = { ...this._current, [alias]: value };
        },
        `umbfy-palette-${alias}`,
      );
    }
  }

  /** The palette or design the colours started from, once every colour of the draft is known. */
  get #source(): ColourSource | undefined {
    if (!THEME_COLOUR_FIELDS.every(([alias]) => alias in this._current)) return undefined;
    return colourSource({ ...this._current, colorPalette: this.value }, this._palettes, this._presets);
  }

  /** Uses a palette on the theme. Asks first when that replaces colours changed since `source`. */
  async #use(palette: { id: string; name: string; values: Record<string, string> }, source: ColourSource | undefined): Promise<void> {
    const groups = coloursReplaced(this._current, source, (alias) => paletteWrites(palette, alias));
    let keep: ReadonlySet<string> = new Set();
    if (groups.length > 0) {
      const result = await umbOpenModal(this, UMBFY_REPLACE_VALUES_MODAL, { data: { name: palette.name, groups } }).catch(() => undefined);
      if (!result) return;
      if (result.action === "keep") keep = new Set(groups.flatMap((g) => g.fields.map((f) => f.alias)));
    }

    this.#pick(palette, keep);
  }

  #reset(colours: ReadonlyArray<{ alias: string; original: string }>): void {
    if (this.readonly) return;
    for (const { alias, original } of colours) this.#dataset?.setPropertyValue(alias, original);
  }

  #pick(palette: { id: string; values: Record<string, string> }, keep: ReadonlySet<string>): void {
    if (this.readonly) return;
    this._value = { ...this._value, selected: palette.id };
    for (const [alias] of THEME_COLOUR_FIELDS) {
      const value = paletteWrites(palette, alias);
      if (value !== null && !keep.has(alias)) this.#dataset?.setPropertyValue(alias, value);
    }
    this.dispatchEvent(new UmbChangeEvent());
  }

  /** Opens a palette in the sidebar; what the editor chooses there is applied here, to the draft. */
  async #open(palette: { id?: string; name: string; mood?: string; values: Record<string, string> }, builtIn: boolean, isNew = false): Promise<void> {
    const manager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    if (!manager) return;
    const inUse = !!palette.id && palette.id === this._value.selected && matchesPalette(palette, this._current);
    const modal = manager.open(this, UMBFY_PALETTE_MODAL, {
      data: { palette, builtIn, isNew, inUse, readonly: this.readonly },
    });
    const result = await modal.onSubmit().catch(() => undefined);
    if (!result || this.readonly) return;

    if (result.action === "use") {
      await this.#use(palette as { id: string; name: string; values: Record<string, string> }, this.#source);
      return;
    }

    if (result.action === "delete" && palette.id) {
      this.#remove(palette as CustomPalette);
      return;
    }

    if (result.action === "copy") {
      const copy = this.#store(undefined, `${palette.name} (copy)`, { ...palette.values });
      if (copy) void this.#open(copy, false);
      return;
    }

    // save / save-use: an existing palette of the theme's own is updated in place, a new one is added.
    // Saving can change the palette the colours started from, so what was changed is read first.
    const source = this.#source;
    const saved = this.#store(isNew ? undefined : palette.id, result.name, result.values);
    if (saved && result.action === "save-use") await this.#use(saved, source);
  }

  /** Adds a palette (no id) or updates one of the theme's own. Returns it, or undefined when the theme is full. */
  #store(id: string | undefined, name: string, values: Record<string, string>): CustomPalette | undefined {
    const clean = cleanValues(values);
    if (!clean.colorPrimary) return undefined;
    if (id && this._value.custom.some((p) => p.id === id)) {
      const updated: CustomPalette = { id, name: name.trim().slice(0, MAX_NAME) || "My palette", values: clean };
      this._value = { ...this._value, custom: this._value.custom.map((p) => (p.id === id ? updated : p)) };
      this.dispatchEvent(new UmbChangeEvent());
      return updated;
    }

    if (this._value.custom.length >= MAX_CUSTOM_PALETTES) return undefined;
    const added: CustomPalette = {
      id: nextPaletteId(this._value.custom),
      name: name.trim().slice(0, MAX_NAME) || `My palette ${this._value.custom.length + 1}`,
      values: clean,
    };
    this._value = { ...this._value, custom: [...this._value.custom, added] };
    this.dispatchEvent(new UmbChangeEvent());
    return added;
  }

  #remove(palette: CustomPalette): void {
    if (this.readonly) return;
    this._value = {
      selected: this._value.selected === palette.id ? "" : this._value.selected,
      custom: this._value.custom.filter((p) => p.id !== palette.id),
    };
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._error) {
      return html`<uui-box><p class="error">${this._error}</p></uui-box>`;
    }

    const all = [...this._palettes, ...this._value.custom];
    const selected = all.find((p) => p.id === this._value.selected);
    return html`
      <h4 class="title">Ready palettes</h4>
      <div class="grid" role="list" aria-label="Ready palettes">
        ${this._palettes.map((palette) => this.#card(palette, palette.mood, () => this.#open(palette, true)))}
      </div>
      <h4 class="title">Your palettes</h4>
      <div class="grid" role="list" aria-label="Your palettes">
        ${this._value.custom.map((palette) => {
          const failing = paletteChecks(palette.values).filter((c) => !c.pass);
          return this.#card(
            palette,
            failing.length ? `Check contrast: ${failing.map((c) => c.label.toLowerCase()).join(", ")}` : "Readable text (AA)",
            () => this.#open(palette, false),
            failing.length > 0,
          );
        })}
        ${this.#newCard()}
      </div>
      <p class="hint">
        ${selected
          ? matchesPalette(selected, this._current)
            ? html`This theme uses <strong>${selected.name}</strong>. Open a palette to see it, use it or change it.`
            : html`Started from <strong>${selected.name}</strong>; a colour has been changed since. Reset it below, or change it in Advanced › Colour values.`
          : "Open a palette to see it and use it. The theme's colours come from the palette in use."}
      </p>
      ${this.#changes()}
    `;
  }

  /** The colours changed by hand, by block, each with a way back to the palette's or design's own. */
  #changes() {
    const source = this.#source;
    const changed = source ? changedColours(this._current, source) : [];
    if (!source || changed.length === 0) return "";
    const value = (text: string) =>
      html`<span class="dot" style=${`background:${asHex(text) ?? "transparent"}`} aria-hidden="true"></span>${text || "empty"}`;
    return html`<section class="changes" aria-label="Changed colours">
      <header>
        <h4 class="title">Changed since ${source.name}</h4>
        <uui-button compact look="secondary" id="reset-all" label="Reset all colours" ?disabled=${this.readonly} @click=${() => this.#reset(changed)}></uui-button>
      </header>
      ${COLOUR_BLOCKS.map((block) => {
        const colours = changed.filter((c) => block.aliases.includes(c.alias));
        if (colours.length === 0) return "";
        return html`<div class="block">
          <header>
            <strong>${block.title}</strong>
            <uui-button compact look="secondary" label=${`Reset ${block.title} colours`} ?disabled=${this.readonly} @click=${() => this.#reset(colours)}>Reset block</uui-button>
          </header>
          ${colours.map((c) => html`<div class="change">
            <span>${c.label}</span>
            <span>${value(c.value)}</span>
            <span class="was">was ${value(c.original)}</span>
            <uui-button compact look="secondary" label=${`Reset ${c.label}`} ?disabled=${this.readonly} @click=${() => this.#reset([c])}>Reset</uui-button>
          </div>`)}
        </div>`;
      })}
    </section>`;
  }

  #newCard() {
    if (this._value.custom.length >= MAX_CUSTOM_PALETTES) {
      return html`<p class="hint">A theme keeps up to ${MAX_CUSTOM_PALETTES} palettes. Delete one to add another.</p>`;
    }

    return html`<button
      type="button"
      class="card save"
      ?disabled=${this.readonly}
      title="Start a palette from the theme's current colours"
      @click=${() => this.#open({ name: `My palette ${this._value.custom.length + 1}`, values: cleanValues(this._current) }, false, true)}
    >
      <uui-icon name="icon-add"></uui-icon>
      <strong>New palette</strong>
      <small>Starts from the theme's current colours.</small>
    </button>`;
  }

  #card(
    palette: { id: string; name: string; values: Record<string, string> },
    caption: string,
    onOpen: () => void,
    warn = false,
  ) {
    const on = this._value.selected === palette.id;
    const v = (alias: string) => asHex(palette.values[alias]);
    return html`
      <button
        type="button"
        role="listitem"
        class="card ${on ? "is-selected" : ""}"
        aria-current=${on ? "true" : "false"}
        title=${`Open ${palette.name}`}
        @click=${onOpen}
      >
        <span class="swatches" aria-hidden="true">
          ${SWATCH_ALIASES.map((alias) => html`<span style="background:${v(alias) ?? "transparent"}"></span>`)}
        </span>
        <span class="sample" aria-hidden="true" style="background:${v("colorBackground") ?? "#fff"}">
          <b style="color:${v("colorHeading") ?? v("colorText") ?? "#111"}">Aa</b>
          <i style="background:${v("colorPrimary") ?? "#2563eb"}"></i>
        </span>
        <strong>${palette.name}${on ? html` <span class="badge">In use</span>` : ""}</strong>
        <small class=${warn ? "warn" : ""}>${caption}</small>
      </button>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(10.5rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: grid;
        gap: var(--uui-size-space-2);
        padding: var(--uui-size-space-3);
        text-align: left;
        background: var(--uui-color-surface);
        border: 2px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        cursor: pointer;
        font: inherit;
        color: inherit;
      }
      .card:hover:not([disabled]),
      .card:focus-visible {
        border-color: var(--uui-color-selected);
        outline: none;
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: inset 0 0 0 1px var(--uui-color-selected);
      }
      .card[disabled] {
        cursor: default;
        opacity: 0.6;
      }
      .swatches {
        display: flex;
        height: 1.75rem;
        border-radius: calc(var(--uui-border-radius) / 2);
        overflow: hidden;
        box-shadow: inset 0 0 0 1px rgb(0 0 0 / 0.08);
      }
      .swatches span {
        flex: 1;
      }
      .sample {
        display: flex;
        align-items: center;
        justify-content: space-between;
        padding: 0.35rem 0.6rem;
        border-radius: calc(var(--uui-border-radius) / 2);
        box-shadow: inset 0 0 0 1px rgb(0 0 0 / 0.08);
      }
      .sample b {
        font-size: 1.1rem;
      }
      .sample i {
        width: 2.75rem;
        height: 0.9rem;
        border-radius: 999px;
      }
      small {
        color: var(--uui-color-text-alt);
        line-height: 1.35;
      }
      .title {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-3);
        font-size: var(--uui-type-default-size);
      }
      .changes {
        margin-top: var(--uui-size-space-5);
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }
      .changes header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
      }
      .changes .title {
        margin: 0;
      }
      .block {
        margin-top: var(--uui-size-space-4);
      }
      .change {
        display: grid;
        grid-template-columns: 1fr 1fr 1fr auto;
        gap: var(--uui-size-space-3);
        align-items: center;
        padding: var(--uui-size-space-2) 0;
        border-top: 1px solid var(--uui-color-divider);
      }
      .change .was {
        color: var(--uui-color-text-alt);
      }
      .dot {
        display: inline-block;
        width: 0.9em;
        height: 0.9em;
        margin-right: 5px;
        border-radius: 50%;
        vertical-align: -0.1em;
        box-shadow: inset 0 0 0 1px rgb(0 0 0 / 0.25);
      }
      .own {
        position: relative;
        display: grid;
      }
      .badge {
        margin-left: 4px;
        padding: 1px 6px;
        border-radius: 999px;
        background: var(--uui-color-selected);
        color: var(--uui-color-selected-contrast, #fff);
        font-size: 10px;
        font-weight: 600;
        vertical-align: middle;
      }
      .remove {
        position: absolute;
        bottom: 8px;
        right: 8px;
        display: grid;
        place-items: center;
        width: 28px;
        height: 28px;
        padding: 0;
        border: 1px solid var(--uui-color-border);
        border-radius: 50%;
        background: var(--uui-color-surface);
        color: var(--uui-color-text-alt);
        cursor: pointer;
      }
      .remove:hover:not([disabled]),
      .remove:focus-visible {
        color: var(--uui-color-danger);
        border-color: var(--uui-color-danger);
      }
      .save {
        place-content: center;
        justify-items: center;
        text-align: center;
        border-style: dashed;
        min-height: 9rem;
      }
      .save.is-naming {
        justify-items: stretch;
        text-align: left;
        border-style: solid;
        cursor: default;
      }
      .save label {
        display: grid;
        gap: var(--uui-size-space-2);
      }
      .actions {
        display: flex;
        gap: var(--uui-size-space-2);
      }
      small.warn {
        color: var(--uui-color-warning-standalone, #a15c00);
      }
      .hint {
        margin: var(--uui-size-space-3) 0 0 0;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }
      .error {
        margin: 0;
        color: var(--uui-color-danger);
      }
    `,
  ];
}

export default UmbfySkColourPalettePickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-colour-palette-picker": UmbfySkColourPalettePickerElement;
  }
}
