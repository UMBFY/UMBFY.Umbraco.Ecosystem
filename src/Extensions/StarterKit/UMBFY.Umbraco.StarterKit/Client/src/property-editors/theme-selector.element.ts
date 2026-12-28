import {
  html,
  customElement,
  property,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  SCHEMA_VERSION,
  type ThemeSelectorValue,
} from "../shared/contracts.js";
import { normalizeValue, withSchemaVersion } from "../shared/base-editor.js";
import { editorStyles } from "../shared/styles.js";
import {
  fetchThemesOrFallback,
  NEUTRAL_THEME_FALLBACK,
  type StarterKitThemeSummary,
} from "../api/starter-kit.api.js";

const DEFAULT: ThemeSelectorValue = {
  schemaVersion: SCHEMA_VERSION,
  mode: "inherit",
};

@customElement("umbfy-sk-theme-selector")
export class UmbfySkThemeSelectorElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = withSchemaVersion(
      normalizeValue<ThemeSelectorValue>(raw, DEFAULT),
    );
  }

  public get value(): ThemeSelectorValue {
    return this._value;
  }

  @state()
  private _value: ThemeSelectorValue = { ...DEFAULT };

  @state()
  private _themes: StarterKitThemeSummary[] = [NEUTRAL_THEME_FALLBACK];

  @state()
  private _search = "";

  @state()
  private _loading = false;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#loadThemes();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #loadThemes(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        this._themes = [NEUTRAL_THEME_FALLBACK];
        return;
      }
      const getConfig = async () => auth.getOpenApiConfiguration();
      this._themes = await fetchThemesOrFallback(getConfig, this.#abort.signal);
    } catch {
      this._themes = [NEUTRAL_THEME_FALLBACK];
    } finally {
      this._loading = false;
    }
  }

  #commit(next: ThemeSelectorValue): void {
    this._value = withSchemaVersion(next);
    this.dispatchEvent(new UmbChangeEvent());
  }

  #inherit(): void {
    this.#commit({ schemaVersion: SCHEMA_VERSION, mode: "inherit" });
  }

  #select(themeId: string): void {
    this.#commit({
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      themeId,
    });
  }

  get #filtered(): StarterKitThemeSummary[] {
    const q = this._search.trim().toLowerCase();
    if (!q) return this._themes;
    return this._themes.filter(
      (t) =>
        t.name.toLowerCase().includes(q) ||
        t.id.toLowerCase().includes(q) ||
        t.category.toLowerCase().includes(q),
    );
  }

  override render() {
    const selected = this._themes.find((t) => t.id === this._value.themeId);

    return html`
      <div class="sk-editor">
        <div class="sk-header">
          <span class="sk-label" id="sk-theme-label">Theme</span>
          <span class="sk-help"
            >Select a permitted theme for this content item, or inherit the
            site default.</span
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
          <input
            class="sk-input"
            type="search"
            placeholder="Search themes…"
            aria-label="Search themes"
            .value=${this._search}
            @input=${(e: Event) => {
              this._search = (e.target as HTMLInputElement).value;
            }}
          />
        </div>

        ${this._loading
          ? html`<p class="sk-help">Loading themes…</p>`
          : html`
              <div
                class="sk-list"
                role="listbox"
                aria-labelledby="sk-theme-label"
              >
                ${this.#filtered.map(
                  (theme) => html`
                    <button
                      type="button"
                      class="sk-list-item"
                      role="option"
                      aria-pressed=${this._value.mode === "preset" &&
                      this._value.themeId === theme.id
                        ? "true"
                        : "false"}
                      @click=${() => this.#select(theme.id)}
                    >
                      <strong>${theme.name}</strong>
                      <span class="sk-meta"
                        >${theme.category} · v${theme.version} ·
                        ${theme.id}</span
                      >
                    </button>
                  `,
                )}
              </div>
            `}

        <div class="sk-preview" aria-live="polite">
          <div class="sk-preview-caption">Preview</div>
          ${this._value.mode === "inherit"
            ? html`<span>Using inherited site theme</span>`
            : selected
              ? html`<span
                  >${selected.name} (${selected.category},
                  v${selected.version})</span
                >`
              : html`<span>${this._value.themeId ?? "No theme selected"}</span>`}
        </div>
      </div>
    `;
  }

  static override styles = [editorStyles];
}

export default UmbfySkThemeSelectorElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-theme-selector": UmbfySkThemeSelectorElement;
  }
}
