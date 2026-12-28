import { html, css, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_CONTENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/content";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_PROPERTY_DATASET_CONTEXT } from "@umbraco-cms/backoffice/property";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { fetchThemeDesignerOptions, type ThemeDesignerPreset } from "../api/theme-designer.api.js";
import {
  UMBFY_DESIGN_SWITCH_MODAL,
  type DesignSwitchField,
  type DesignSwitchModalValue,
} from "../modals/design-switch-modal.token.js";
import { editorStyles } from "../shared/styles.js";

/**
 * "Based on" (ADR-0020): the theme's starting point. Picking a preset fills in the theme's own tabs — the
 * server sends each preset as the native property values it sets — so the properties stay the one owner of
 * every value and nothing is written behind their back. The values land on the open draft; they are saved with
 * the rest of the theme, and Umbraco's own Discard changes undoes them.
 *
 * A field the picked design leaves empty may still hold a value: the editor's own, or one left over from the
 * previous design. The two cannot be told apart, so the picker asks whether to keep or clear them first.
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
  @state() private _applied?: DesignSwitchModalValue["action"] | "all";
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
      this._presets = options.presets ?? [];
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "The designs could not be loaded. Reload the page to try again.";
    }
  }

  async #pick(preset: ThemeDesignerPreset): Promise<void> {
    if (this.readonly || this.#picking) return;
    this.#picking = true;
    try {
      const held = heldFields(preset, (await this.#dataset?.getProperties()) ?? []);
      const answer = held.length > 0 ? await this.#ask(preset, held) : "all";
      if (answer && !this.readonly) this.#apply(preset, answer);
    } finally {
      this.#picking = false;
    }
  }

  /** Keep or clear, or undefined when the editor closed the dialog. */
  async #ask(
    preset: ThemeDesignerPreset,
    held: Array<Omit<DesignSwitchField, "label">>,
  ): Promise<DesignSwitchModalValue["action"] | undefined> {
    const structure = (await this.getContext(UMB_CONTENT_WORKSPACE_CONTEXT).catch(() => undefined))?.structure;
    const fields = await Promise.all(
      held.map(async (field) => ({
        ...field,
        label: (await structure?.getPropertyStructureByAlias(field.alias))?.name || field.alias,
      })),
    );
    const result = await umbOpenModal(this, UMBFY_DESIGN_SWITCH_MODAL, { data: { design: preset.name, fields } }).catch(
      () => undefined,
    );
    return result?.action;
  }

  #apply(preset: ThemeDesignerPreset, answer: DesignSwitchModalValue["action"] | "all"): void {

    this._selected = preset.id;
    this._applied = answer;
    for (const [alias, value] of presetEntries(preset)) {
      if (value === null && answer === "keep") continue;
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
            The tabs above now hold this design's settings.
            ${this._applied === "keep" ? "The values it does not set were kept." : ""}
            ${this._applied === "clear" ? "The values it does not set were cleared." : ""}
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

/** The fields a preset leaves empty that hold a value now, which picking it would clear. */
export function heldFields(
  preset: ThemeDesignerPreset,
  current: ReadonlyArray<{ alias: string; value?: unknown }>,
): Array<{ alias: string; value: string }> {
  const text = new Map(
    current.map(({ alias, value }) => [alias, (Array.isArray(value) ? value : [value ?? ""]).join(", ").trim()]),
  );
  return presetEntries(preset)
    .filter(([alias, value]) => value === null && !!text.get(alias))
    .map(([alias]) => ({ alias, value: text.get(alias)! }));
}
