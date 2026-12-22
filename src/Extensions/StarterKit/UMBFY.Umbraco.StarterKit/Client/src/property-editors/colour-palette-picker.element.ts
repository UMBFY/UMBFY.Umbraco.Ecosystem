import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPalette } from "../api/theme-designer.api.js";
import { editorStyles } from "../shared/styles.js";
import { THEME_COLOUR_FIELDS } from "../shared/theme-swatches.js";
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
  @state() private _naming = false;
  @state() private _name = "";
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

  #save(): void {
    if (this.readonly) return;
    const values = cleanValues(this._current);
    if (!values.colorPrimary || this._value.custom.length >= MAX_CUSTOM_PALETTES) return;
    const palette: CustomPalette = {
      id: nextPaletteId(this._value.custom),
      name: this._name.trim().slice(0, MAX_NAME) || `My palette ${this._value.custom.length + 1}`,
      values,
    };
    this._value = { selected: palette.id, custom: [...this._value.custom, palette] };
    this._naming = false;
    this._name = "";
    this.dispatchEvent(new UmbChangeEvent());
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
      <div class="grid" role="radiogroup" aria-label="Ready palettes">
        ${this._palettes.map((palette) => this.#card(palette, palette.mood))}
      </div>
      <h4 class="own-title">Your palettes</h4>
      <div class="grid" role="radiogroup" aria-label="Your palettes">
        ${this._value.custom.map((palette) => this.#ownCard(palette))}
        ${this.#saveCard()}
      </div>
      ${selected
        ? html`<p class="hint">
            ${matchesPalette(selected, this._current)
              ? `The colours below are ${selected.name}. Change any of them, then save the theme.`
              : `Started from ${selected.name}; the colours below have been changed since. Pick it again to go back.`}
          </p>`
        : ""}
    `;
  }

  #ownCard(palette: CustomPalette) {
    const checks = paletteChecks(palette.values);
    const failing = checks.filter((c) => !c.pass);
    const detail = checks.map((c) => `${c.label}: ${c.ratio}:1${c.pass ? "" : " (below 4.5:1)"}`).join("\n");
    return html`<div class="own">
      ${this.#card(
        palette,
        failing.length ? `Check contrast: ${failing.map((c) => c.label.toLowerCase()).join(", ")}` : "Readable text (AA)",
        detail,
        failing.length > 0,
      )}
      <button
        type="button"
        class="remove"
        ?disabled=${this.readonly}
        aria-label=${`Delete palette ${palette.name}`}
        title="Delete this palette (the colours on the theme stay as they are)"
        @click=${() => this.#remove(palette)}
      >
        <uui-icon name="icon-trash"></uui-icon>
      </button>
    </div>`;
  }

  #saveCard() {
    if (this._value.custom.length >= MAX_CUSTOM_PALETTES) {
      return html`<p class="hint">A theme keeps up to ${MAX_CUSTOM_PALETTES} palettes. Delete one to save another.</p>`;
    }

    const canSave = !this.readonly && typeof this._current.colorPrimary === "string" && this._current.colorPrimary !== "";
    if (!this._naming) {
      return html`<button
        type="button"
        class="card save"
        ?disabled=${!canSave}
        title=${canSave ? "Keep the colours below as a palette of this theme" : "Set a primary colour first"}
        @click=${async () => {
          this._naming = true;
          this._name = `My palette ${this._value.custom.length + 1}`;
          // Ready to type: the name box takes focus with its suggested name selected.
          await this.updateComplete;
          const input = this.shadowRoot?.querySelector("uui-input") as (HTMLElement & { updateComplete?: Promise<unknown> }) | null;
          await input?.updateComplete;
          input?.focus();
          input?.shadowRoot?.querySelector("input")?.select();
        }}
      >
        <uui-icon name="icon-add"></uui-icon>
        <strong>Save current colours</strong>
        <small>Keep the colours below as a palette you can pick again.</small>
      </button>`;
    }

    return html`<form
      class="card save is-naming"
      @submit=${(e: Event) => {
        e.preventDefault();
        this.#save();
      }}
    >
      <label>
        <strong>Palette name</strong>
        <uui-input
          .value=${this._name}
          maxlength=${MAX_NAME}
          @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
        ></uui-input>
      </label>
      <span class="actions">
        <uui-button type="submit" look="primary" compact label="Save palette"></uui-button>
        <uui-button type="button" look="secondary" compact label="Cancel" @click=${() => (this._naming = false)}></uui-button>
      </span>
    </form>`;
  }

  #card(palette: { id: string; name: string; values: Record<string, string> }, caption: string, title = caption, warn = false) {
    const on = this._value.selected === palette.id;
    return html`
      <button
        type="button"
        role="radio"
        class="card ${on ? "is-selected" : ""}"
        ?disabled=${this.readonly}
        aria-checked=${on ? "true" : "false"}
        title=${title}
        @click=${() => this.#pick(palette)}
      >
        <span class="swatches" aria-hidden="true">
          ${SWATCH_ALIASES.map((alias) => html`<span style="background:${palette.values[alias] ?? "transparent"}"></span>`)}
        </span>
        <span class="sample" aria-hidden="true" style="background:${palette.values.colorBackground ?? "#fff"}">
          <b style="color:${palette.values.colorHeading ?? "#111"}">Aa</b>
          <i style="background:${palette.values.colorPrimary ?? "#2563eb"}"></i>
        </span>
        <strong>${palette.name}</strong>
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
      .own-title {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-3);
        font-size: var(--uui-type-default-size);
      }
      .own {
        position: relative;
        display: grid;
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
