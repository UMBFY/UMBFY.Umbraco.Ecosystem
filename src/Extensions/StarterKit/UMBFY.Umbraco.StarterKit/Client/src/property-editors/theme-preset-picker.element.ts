import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPreset } from "../api/theme-designer.api.js";
import { editorStyles } from "../shared/styles.js";

/**
 * "Based on" (ADR-0020): the theme's starting point. Picking a preset fills in the theme's own tabs — the
 * server sends each preset as the native property values it sets — so the properties stay the one owner of
 * every value and nothing is written behind their back. The values land on the open draft; they are saved with
 * the rest of the theme, and Umbraco's own Discard changes undoes them.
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
  @state() private _applied?: string;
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
      this._presets = options.presets ?? [];
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The designs could not be loaded. Reload the page to try again.";
    }
  }

  #pick(preset: ThemeDesignerPreset): void {
    if (this.readonly) return;

    this._selected = preset.id;
    this._applied = preset.id;
    for (const [alias, value] of presetEntries(preset)) {
      this.#dataset?.setPropertyValue(alias, value);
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
            The tabs above now hold this design's settings. What no design sets, such as your logo size and custom
            CSS, is kept. Change anything you like, then save the theme.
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
 * The native property values a preset fills in (null clears the field), without its own "Based on" value: the picker
 * writes that one itself, as its property's value, so it is never written twice.
 */
export function presetEntries(preset: ThemeDesignerPreset): Array<[string, string | string[] | null]> {
  return Object.entries(preset.values ?? {}).filter(([alias]) => alias !== "basedOn");
}
