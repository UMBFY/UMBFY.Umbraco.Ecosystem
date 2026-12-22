import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPalette } from "../api/theme-designer.api.js";
import { editorStyles } from "../shared/styles.js";
import { THEME_COLOUR_FIELDS, asHex } from "../shared/theme-swatches.js";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UMBFY_PALETTE_MODAL } from "../modals/palette-modal.token.js";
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
      void this.#watchColours();
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The palettes could not be loaded. Reload the page to try again.";
    }
  }

  /** Follows the colour fields, so the card can say whether the colours still are the palette's. */
  async #watchColours(): Promise<void> {
    const dataset = this.#dataset;
    if (!dataset) return;
    const aliases = new Set<string>([...THEME_COLOUR_FIELDS.map(([alias]) => alias), ...this._palettes.flatMap((p) => Object.keys(p.values))]);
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

  #pick(palette: { id: string; values: Record<string, string> }): void {
    if (this.readonly) return;
    this._value = { ...this._value, selected: palette.id };
    // A saved palette lists only the colours it had; the others are cleared so the theme derives them, as it did
    // when the palette was saved.
    const own = palette.id.startsWith("custom-");
    for (const [alias] of THEME_COLOUR_FIELDS) {
      if (alias in palette.values) this.#dataset?.setPropertyValue(alias, palette.values[alias]);
      else if (own) this.#dataset?.setPropertyValue(alias, "");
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
      this.#pick(palette as { id: string; values: Record<string, string> });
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
    const saved = this.#store(isNew ? undefined : palette.id, result.name, result.values);
    if (saved && result.action === "save-use") this.#pick(saved);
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
            : html`Started from <strong>${selected.name}</strong>; a colour has been changed since (Advanced › Colour values). Open it and choose "Use" to go back.`
          : "Open a palette to see it and use it. The theme's colours come from the palette in use."}
      </p>
    `;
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
