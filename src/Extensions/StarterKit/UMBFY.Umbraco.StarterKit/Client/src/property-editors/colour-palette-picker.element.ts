import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPalette } from "../api/theme-designer.api.js";
import { editorStyles } from "../shared/styles.js";

/** The colours a card draws, in the order a page shows them: brand, second, highlight, page, dark sections. */
export const SWATCH_ALIASES = ["colorPrimary", "colorSecondary", "colorAccent", "colorBackground", "colorDark"] as const;

/** True when the Colours tab still holds exactly what the palette wrote. */
export function matchesPalette(palette: ThemeDesignerPalette, current: Record<string, unknown>): boolean {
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
    this._selected = typeof raw === "string" ? raw : "";
  }

  public get value(): string {
    return this._selected;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _selected = "";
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
    if (!dataset || this._palettes.length === 0) return;
    const aliases = new Set(this._palettes.flatMap((p) => Object.keys(p.values)));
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

  #pick(palette: ThemeDesignerPalette): void {
    if (this.readonly) return;
    this._selected = palette.id;
    for (const [alias, value] of Object.entries(palette.values)) {
      this.#dataset?.setPropertyValue(alias, value);
    }
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._error) {
      return html`<uui-box><p class="error">${this._error}</p></uui-box>`;
    }

    const selected = this._palettes.find((p) => p.id === this._selected);
    return html`
      <div class="grid" role="radiogroup" aria-label="Ready palettes">
        ${this._palettes.map((palette) => this.#card(palette))}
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

  #card(palette: ThemeDesignerPalette) {
    const on = this._selected === palette.id;
    return html`
      <button
        type="button"
        role="radio"
        class="card ${on ? "is-selected" : ""}"
        ?disabled=${this.readonly}
        aria-checked=${on ? "true" : "false"}
        title=${palette.mood}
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
        <small>${palette.mood}</small>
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
