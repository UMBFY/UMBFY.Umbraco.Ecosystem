import {
  html,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import {
  SCHEMA_VERSION,
  type SectionAppearanceStyleValue,
  type StyleValueMode,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import {
  CONTAINER_WIDTHS,
  SPACING_PRESETS,
  COLOR_TOKEN_CATALOG,
} from "../shared/tokens.js";

const DEFAULT: SectionAppearanceStyleValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

type TabId = "basic" | "layout" | "responsive" | "advanced";

const TABS: { id: TabId; label: string }[] = [
  { id: "basic", label: "Basic" },
  { id: "layout", label: "Layout" },
  { id: "responsive", label: "Responsive" },
  { id: "advanced", label: "Advanced" },
];

const SURFACE_TOKENS = COLOR_TOKEN_CATALOG.filter(
  (t) => t.category === "surface" || t.category === "brand",
);
const TEXT_TOKENS = COLOR_TOKEN_CATALOG.filter((t) => t.category === "text");

@customElement("umbfy-sk-section-appearance")
export class UmbfySkSectionAppearanceElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<SectionAppearanceStyleValue>(raw, DEFAULT),
    );
  }

  public get value(): SectionAppearanceStyleValue {
    return this._value;
  }

  @state()
  private _value: SectionAppearanceStyleValue = { ...DEFAULT };

  @state()
  private _tab: TabId = "basic";

  #commit(next: SectionAppearanceStyleValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #ensurePresetMode(): StyleValueMode {
    return this._value.mode === "inherit" ? "preset" : this._value.mode;
  }

  #renderBasic() {
    return html`
      <div class="sk-field">
        <label for="sk-sec-bg">Background token</label>
        <select
          id="sk-sec-bg"
          class="sk-select"
          .value=${this._value.background?.tokenId ?? ""}
          @change=${(e: Event) => {
            const tokenId = (e.target as HTMLSelectElement).value;
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              background: tokenId
                ? {
                    schemaVersion: SCHEMA_VERSION,
                    mode: "preset",
                    tokenId,
                  }
                : { schemaVersion: SCHEMA_VERSION, mode: "inherit" },
            });
          }}
        >
          <option value="">Inherit</option>
          ${SURFACE_TOKENS.map(
            (t) => html`<option value=${t.id}>${t.label}</option>`,
          )}
        </select>
      </div>
      <div class="sk-field">
        <label for="sk-sec-text">Text color token</label>
        <select
          id="sk-sec-text"
          class="sk-select"
          .value=${this._value.textColor?.tokenId ?? ""}
          @change=${(e: Event) => {
            const tokenId = (e.target as HTMLSelectElement).value;
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              textColor: tokenId
                ? {
                    schemaVersion: SCHEMA_VERSION,
                    mode: "preset",
                    tokenId,
                  }
                : { schemaVersion: SCHEMA_VERSION, mode: "inherit" },
            });
          }}
        >
          <option value="">Inherit</option>
          ${TEXT_TOKENS.map(
            (t) => html`<option value=${t.id}>${t.label}</option>`,
          )}
        </select>
      </div>
      <div class="sk-field">
        <label for="sk-sec-align">Alignment</label>
        <select
          id="sk-sec-align"
          class="sk-select"
          .value=${this._value.alignment ?? ""}
          @change=${(e: Event) =>
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              alignment: (e.target as HTMLSelectElement).value || undefined,
            })}
        >
          <option value="">Inherit</option>
          <option value="start">Start</option>
          <option value="center">Center</option>
          <option value="end">End</option>
        </select>
      </div>
    `;
  }

  #renderLayout() {
    return html`
      <div class="sk-field">
        <label for="sk-sec-width">Container width</label>
        <select
          id="sk-sec-width"
          class="sk-select"
          .value=${this._value.layout?.containerWidth ?? ""}
          @change=${(e: Event) => {
            const containerWidth = (e.target as HTMLSelectElement).value;
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              layout: {
                schemaVersion: SCHEMA_VERSION,
                mode: containerWidth ? "preset" : "inherit",
                containerWidth: containerWidth || undefined,
              },
            });
          }}
        >
          <option value="">Inherit</option>
          ${CONTAINER_WIDTHS.map(
            (w) => html`<option value=${w.id}>${w.label}</option>`,
          )}
        </select>
      </div>
      <div class="sk-field">
        <label for="sk-sec-space">Spacing</label>
        <select
          id="sk-sec-space"
          class="sk-select"
          .value=${this._value.spacing?.preset ?? ""}
          @change=${(e: Event) => {
            const preset = (e.target as HTMLSelectElement).value;
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              spacing: {
                schemaVersion: SCHEMA_VERSION,
                mode: preset ? "preset" : "inherit",
                preset: preset || undefined,
              },
            });
          }}
        >
          <option value="">Inherit</option>
          ${SPACING_PRESETS.map(
            (p) => html`<option value=${p.id}>${p.label}</option>`,
          )}
        </select>
      </div>
    `;
  }

  #renderResponsive() {
    return html`
      <div class="sk-field">
        <label for="sk-sec-hide-mobile">Hide on mobile</label>
        <select
          id="sk-sec-hide-mobile"
          class="sk-select"
          .value=${this._value.responsive?.responsive?.mobile?.visibility ?? ""}
          @change=${(e: Event) => {
            const visibility = (e.target as HTMLSelectElement).value;
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              responsive: {
                schemaVersion: SCHEMA_VERSION,
                base: this._value.responsive?.base ?? {},
                responsive: {
                  ...(this._value.responsive?.responsive ?? {}),
                  mobile: {
                    ...(this._value.responsive?.responsive?.mobile ?? {}),
                    ...(visibility ? { visibility } : {}),
                  },
                },
              },
            });
          }}
        >
          <option value="">Visible</option>
          <option value="hidden">Hidden</option>
        </select>
      </div>
      <p class="sk-help">Additional breakpoint overrides use the Responsive editor.</p>
    `;
  }

  #renderAdvanced() {
    return html`
      <div class="sk-field">
        <label for="sk-sec-radius">Radius preset</label>
        <select
          id="sk-sec-radius"
          class="sk-select"
          .value=${this._value.radiusPreset ?? ""}
          @change=${(e: Event) =>
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              radiusPreset: (e.target as HTMLSelectElement).value || undefined,
            })}
        >
          <option value="">Inherit</option>
          <option value="none">None</option>
          <option value="small">Small</option>
          <option value="medium">Medium</option>
          <option value="large">Large</option>
          <option value="pill">Pill</option>
        </select>
      </div>
      <div class="sk-field">
        <label for="sk-sec-shadow">Shadow preset</label>
        <select
          id="sk-sec-shadow"
          class="sk-select"
          .value=${this._value.shadowPreset ?? ""}
          @change=${(e: Event) =>
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              shadowPreset: (e.target as HTMLSelectElement).value || undefined,
            })}
        >
          <option value="">Inherit</option>
          <option value="none">None</option>
          <option value="small">Small</option>
          <option value="medium">Medium</option>
          <option value="large">Large</option>
          <option value="elevated">Elevated</option>
        </select>
      </div>
      <div class="sk-field">
        <label for="sk-sec-id">Section id</label>
        <input
          id="sk-sec-id"
          class="sk-input"
          type="text"
          .value=${this._value.sectionId ?? ""}
          @change=${(e: Event) =>
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              sectionId: (e.target as HTMLInputElement).value || undefined,
            })}
        />
      </div>
      <div class="sk-field">
        <label for="sk-sec-class">Class preset</label>
        <input
          id="sk-sec-class"
          class="sk-input"
          type="text"
          .value=${this._value.classPreset ?? ""}
          @change=${(e: Event) =>
            this.#commit({
              ...this._value,
              mode: this.#ensurePresetMode(),
              classPreset: (e.target as HTMLInputElement).value || undefined,
            })}
        />
      </div>
    `;
  }

  override render() {
    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label">Section appearance</span>
          <span class="sk-help"
            >Composite appearance settings across basic, layout, responsive,
            and advanced tabs.</span
          >
        </div>

        <div class="sk-toolbar">
          <button
            type="button"
            class="sk-btn"
            aria-pressed=${this._value.mode === "inherit" ? "true" : "false"}
            @click=${() => this.#inherit()}
          >
            Inherit
          </button>
        </div>

        <div class="sk-tabs" role="tablist" aria-label="Section appearance tabs">
          ${TABS.map(
            (tab) => html`
              <button
                type="button"
                class="sk-btn ${this._tab === tab.id ? "is-active" : ""}"
                role="tab"
                aria-selected=${this._tab === tab.id ? "true" : "false"}
                @click=${() => {
                  this._tab = tab.id;
                }}
              >
                ${tab.label}
              </button>
            `,
          )}
        </div>

        <div role="tabpanel">
          ${this._tab === "basic"
            ? this.#renderBasic()
            : this._tab === "layout"
              ? this.#renderLayout()
              : this._tab === "responsive"
                ? this.#renderResponsive()
                : this.#renderAdvanced()}
        </div>

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Summary</div>
          <span
            >Mode: ${this._value.mode} · bg:
            ${this._value.background?.tokenId ?? "inherit"} · width:
            ${this._value.layout?.containerWidth ?? "inherit"}</span
          >
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkSectionAppearanceElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-section-appearance": UmbfySkSectionAppearanceElement;
  }
}
