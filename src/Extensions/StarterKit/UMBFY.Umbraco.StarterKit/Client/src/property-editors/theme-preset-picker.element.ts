import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPalette, type ThemeDesignerPreset } from "../api/theme-designer.api.js";
import {
  UMBFY_REPLACE_VALUES_MODAL,
  type ReplacedGroup,
  type ReplaceValuesModalValue,
} from "../modals/replace-values-modal.token.js";
import { readPaletteValue, writePaletteValue } from "../shared/palette-library.js";
import { designReplaced } from "../shared/theme-sources.js";
import { editorStyles } from "../shared/styles.js";

/**
 * "Based on" (ADR-0020): the theme's starting point. Picking a preset fills in the theme's own tabs — the
 * server sends each preset as the native property values it sets — so the properties stay the one owner of
 * every value and nothing is written behind their back. The values land on the open draft; they are saved with
 * the rest of the theme, and Umbraco's own Discard changes undoes them.
 *
 * Before a pick replaces a value changed since the previous design, or clears one that design left behind, the
 * picker lists them and asks whether to keep them.
 */
@customElement("umbfy-sk-theme-preset-picker")
export class UmbfySkThemePresetPickerElement extends UmbLitElement {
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
  @state() private _presets: ThemeDesignerPreset[] = [];
  @state() private _error?: string;
  @state() private _applied?: ReplaceValuesModalValue["action"] | "all";
  private _palettes: ThemeDesignerPalette[] = [];
  #picking = false;
  #getConfig?: StarterKitAuthConfigProvider;
  #dataset?: typeof UMB_PROPERTY_DATASET_CONTEXT.TYPE;

  constructor() {
    super();
    this.consumeContext(UMB_PROPERTY_DATASET_CONTEXT, (dataset) => {
      this.#dataset = dataset ?? undefined;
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
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The designs could not be loaded. Reload the page to try again.";
    }
  }

  async #pick(preset: ThemeDesignerPreset): Promise<void> {
    if (this.readonly || this.#picking) return;
    this.#picking = true;
    try {
      const properties = (await this.#dataset?.getProperties()) ?? [];
      const current: Record<string, unknown> = Object.fromEntries(properties.map((p) => [p.alias, p.value]));
      current.basedOn = this._selected;
      const groups = designReplaced(preset, current, this._presets, this._palettes);
      const answer = groups.length > 0 ? await this.#ask(preset, groups) : "all";
      if (answer && !this.readonly) this.#apply(preset, answer, groups, current.colorPalette);
    } finally {
      this.#picking = false;
    }
  }

  /** Keep or replace, or undefined when the editor closed the dialog. */
  async #ask(preset: ThemeDesignerPreset, groups: ReplacedGroup[]): Promise<ReplaceValuesModalValue["action"] | undefined> {
    const structure = (await this.getContext(UMB_CONTENT_WORKSPACE_CONTEXT).catch(() => undefined))?.structure;
    const named = await Promise.all(
      groups.map(async (group) => ({
        ...group,
        fields: await Promise.all(
          group.fields.map(async (field) => ({
            ...field,
            label: (await structure?.getPropertyStructureByAlias(field.alias))?.name || field.label,
          })),
        ),
      })),
    );
    const result = await umbOpenModal(this, UMBFY_REPLACE_VALUES_MODAL, {
      data: { name: preset.name, groups: named },
    }).catch(() => undefined);
    return result?.action;
  }

  #apply(
    preset: ThemeDesignerPreset,
    answer: ReplaceValuesModalValue["action"] | "all",
    groups: ReplacedGroup[],
    palette: unknown,
  ): void {
    const listed = new Set(groups.flatMap((group) => group.fields.map((field) => field.alias)));
    const values = new Map<string, string | string[] | null>(presetEntries(preset));
    // The dialog can also list colours only a palette sets, which this design has no value for.
    for (const alias of listed) if (!values.has(alias)) values.set(alias, null);

    this._selected = preset.id;
    this._applied = answer;
    for (const [alias, value] of values) {
      if (answer === "keep" && listed.has(alias)) continue;
      this.#dataset?.setPropertyValue(alias, value);
    }

    // The colours are the design's now, so the palette is no longer the one in use.
    const stored = readPaletteValue(palette);
    if (answer === "replace" && stored.selected) {
      this.#dataset?.setPropertyValue("colorPalette", writePaletteValue({ ...stored, selected: "" }));
    }

    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    if (this._error) {
      return html`<uui-box><p class="error">${this._error}</p></uui-box>`;
    }

    return html`
      <div class="grid">
        ${this._presets.map((preset) => this.#card(preset))}
      </div>
      ${this._selected && !this._presets.some((p) => p.id === this._selected)
        ? html`<p class="hint">This theme is based on “${this._selected}”, which this version does not ship.</p>`
        : ""}
      ${this._applied
        ? html`<p class="hint">
            The tabs above now hold this design's settings.
            ${this._applied === "keep" ? "The values you chose to keep were kept." : ""}
            What no design sets, such as your logo size and custom CSS, is kept. Change anything you like, then save
            the theme.
          </p>`
        : ""}
    `;
  }

  #card(preset: ThemeDesignerPreset) {
    const colors = preset.recipe?.colors;
    return html`
      <button
        type="button"
        class="card ${this._selected === preset.id ? "is-selected" : ""}"
        ?disabled=${this.readonly}
        aria-pressed=${this._selected === preset.id ? "true" : "false"}
        @click=${() => this.#pick(preset)}
      >
        <span class="swatches">
          <span style="background:${colors?.primary ?? "#2563eb"}"></span>
          <span style="background:${colors?.secondary ?? colors?.accent ?? "#0f172a"}"></span>
          <span style="background:${colors?.background ?? "#ffffff"}"></span>
        </span>
        <strong>${preset.name}</strong>
        <small>${preset.description}</small>
      </button>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(11rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: grid;
        gap: var(--uui-size-space-2);
        padding: var(--uui-size-space-4);
        text-align: left;
        background: var(--uui-color-surface);
        border: 2px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        cursor: pointer;
        font: inherit;
        color: inherit;
      }
      .card:hover:not([disabled]) {
        border-color: var(--uui-color-selected);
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
        gap: 2px;
        height: 1.5rem;
        border-radius: calc(var(--uui-border-radius) / 2);
        overflow: hidden;
      }
      .swatches span {
        flex: 1;
      }
      small {
        color: var(--uui-color-text-alt);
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

export default UmbfySkThemePresetPickerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-preset-picker": UmbfySkThemePresetPickerElement;
  }
}

/**
 * The native property values a preset fills in (null for a field it leaves empty), without its own "Based on" value: the
 * picker writes that one itself, as its property's value, so it is never written twice.
 */
export function presetEntries(preset: ThemeDesignerPreset): Array<[string, string | string[] | null]> {
  return Object.entries(preset.values ?? {}).filter(([alias]) => alias !== "basedOn");
}
