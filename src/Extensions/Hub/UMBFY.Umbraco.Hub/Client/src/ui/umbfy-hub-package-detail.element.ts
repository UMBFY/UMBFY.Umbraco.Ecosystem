import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubConfiguration,
  saveHubConfiguration,
  type HubConfigurationDetailDto,
  type HubConfigurationFieldDto,
  type HubPackageDto,
} from "../api/hub.api.js";

type DetailTab = "overview" | "configuration" | "health" | "documentation" | "support";

@customElement("umbfy-hub-package-detail")
export class UmbfyHubPackageDetailElement extends UmbLitElement {
  @property({ attribute: false })
  package?: HubPackageDto;

  @state()
  private _tab: DetailTab = "overview";

  @state()
  private _configLoading = false;

  @state()
  private _configError = false;

  @state()
  private _saving = false;

  @state()
  private _saveError?: string;

  @state()
  private _config?: HubConfigurationDetailDto;

  @state()
  private _draft: Record<string, unknown> = {};

  #abort?: AbortController;

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  get #hasConfigurationCapability(): boolean {
    return (this.package?.capabilities ?? []).some(
      (cap) => cap.toLowerCase() === "configuration",
    );
  }

  override render() {
    const pkg = this.package;
    if (!pkg) {
      return nothing;
    }

    return html`
      <section class="detail" aria-labelledby="hub-detail-title">
        <div class="toolbar">
          <uui-button
            look="secondary"
            label=${this.localize.term("umbfyHub_backToPackages")}
            @click=${() => this.#back()}
          >
            ${this.localize.term("umbfyHub_backToPackages")}
          </uui-button>
        </div>

        <header class="header">
          ${pkg.icon
            ? html`<img class="icon" src=${pkg.icon} alt="" width="48" height="48" decoding="async" />`
            : html`<uui-icon name="icon-box" aria-hidden="true"></uui-icon>`}
          <div>
            <h2 id="hub-detail-title">${pkg.name}</h2>
            <p>${pkg.description}</p>
          </div>
        </header>

        <div class="tabs" role="tablist" aria-label=${pkg.name}>
          ${this.#tabButton("overview", "umbfyHub_overviewTab")}
          ${this.#hasConfigurationCapability
            ? this.#tabButton("configuration", "umbfyHub_configurationTab")
            : nothing}
          ${this.#tabButton("health", "umbfyHub_healthTab")}
          ${this.#tabButton("documentation", "umbfyHub_documentationTab")}
          ${this.#tabButton("support", "umbfyHub_supportTab")}
        </div>

        <div class="panel" role="tabpanel">
          ${this._tab === "overview" ? this.#renderOverview(pkg) : nothing}
          ${this._tab === "configuration" ? this.#renderConfiguration() : nothing}
          ${this._tab === "health"
            ? html`<p>${this.localize.term("umbfyHub_healthUnavailable")}</p>`
            : nothing}
          ${this._tab === "documentation" ? this.#renderDocs(pkg) : nothing}
          ${this._tab === "support"
            ? html`<p>${this.localize.term("umbfyHub_supportUnavailable")}</p>`
            : nothing}
        </div>
      </section>
    `;
  }

  #tabButton(tab: DetailTab, labelKey: string) {
    const selected = this._tab === tab;
    return html`
      <uui-button
        role="tab"
        look=${selected ? "primary" : "secondary"}
        aria-selected=${selected ? "true" : "false"}
        label=${this.localize.term(labelKey)}
        @click=${() => {
          this._tab = tab;
          if (tab === "configuration") {
            void this.#loadConfiguration();
          }
        }}
      >
        ${this.localize.term(labelKey)}
      </uui-button>
    `;
  }

  async #loadConfiguration(): Promise<void> {
    if (!this.package || !this.#hasConfigurationCapability) {
      return;
    }

    this.#abort?.abort();
    this.#abort = new AbortController();
    this._configLoading = true;
    this._configError = false;
    this._saveError = undefined;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const detail = await fetchHubConfiguration(
        async () => auth.getOpenApiConfiguration(),
        this.package.id,
        this.#abort.signal,
      );
      this._config = detail;
      this._draft = { ...detail.values };
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._configError = true;
      this._config = undefined;
    } finally {
      this._configLoading = false;
    }
  }

  async #save(): Promise<void> {
    if (!this.package || !this._config?.canConfigure) {
      return;
    }

    this._saving = true;
    this._saveError = undefined;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const detail = await saveHubConfiguration(
        async () => auth.getOpenApiConfiguration(),
        this.package.id,
        this._draft,
      );
      this._config = detail;
      this._draft = { ...detail.values };
    } catch {
      this._saveError = this.localize.term("umbfyHub_configSaveError");
    } finally {
      this._saving = false;
    }
  }

  #renderConfiguration() {
    if (!this.#hasConfigurationCapability) {
      return html`<p>${this.localize.term("umbfyHub_configUnavailable")}</p>`;
    }

    if (this._configLoading) {
      return html`<p role="status">${this.localize.term("umbfyHub_loading")}</p>`;
    }

    if (this._configError || !this._config) {
      return html`<p role="alert">${this.localize.term("umbfyHub_loadError")}</p>`;
    }

    const detail = this._config;
    return html`
      <div class="config">
        ${detail.categories.map(
          (category) => html`
            <section>
              <h3>${category.name}</h3>
              ${category.description ? html`<p>${category.description}</p>` : nothing}
              <div class="fields">
                ${category.fields.map((field) => this.#renderField(field))}
              </div>
            </section>
          `,
        )}
        ${this._saveError ? html`<p role="alert">${this._saveError}</p>` : nothing}
        ${detail.canConfigure
          ? html`
              <uui-button
                look="primary"
                label=${this.localize.term("umbfyHub_saveConfiguration")}
                .disabled=${this._saving}
                @click=${() => void this.#save()}
              >
                ${this.localize.term("umbfyHub_saveConfiguration")}
              </uui-button>
            `
          : html`<p>${this.localize.term("umbfyHub_configReadOnly")}</p>`}
      </div>
    `;
  }

  #renderField(field: HubConfigurationFieldDto) {
    const value = this._draft[field.key];
    const disabled = field.readOnly || !this._config?.canConfigure;
    const type = field.type.toLowerCase();

    if (type === "boolean") {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <uui-toggle
            .checked=${Boolean(value)}
            .disabled=${disabled}
            @change=${(event: Event) => {
              const target = event.target as HTMLInputElement & { checked?: boolean };
              this._draft = { ...this._draft, [field.key]: Boolean(target.checked) };
            }}
          ></uui-toggle>
        </label>
      `;
    }

    if (type === "select" && field.options?.length) {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <select
            .value=${String(value ?? "")}
            ?disabled=${disabled}
            @change=${(event: Event) => {
              const target = event.target as HTMLSelectElement;
              this._draft = { ...this._draft, [field.key]: target.value };
            }}
          >
            ${field.options.map(
              (option) => html`<option value=${option.value}>${option.label}</option>`,
            )}
          </select>
        </label>
      `;
    }

    if (type === "integer") {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <uui-input
            type="number"
            .value=${value == null ? "" : String(value)}
            .disabled=${disabled}
            @input=${(event: Event) => {
              const target = event.target as HTMLInputElement;
              const parsed = Number.parseInt(target.value, 10);
              this._draft = {
                ...this._draft,
                [field.key]: Number.isFinite(parsed) ? parsed : target.value,
              };
            }}
          ></uui-input>
        </label>
      `;
    }

    return html`
      <label class="field">
        <span>${field.label}</span>
        <uui-input
          type=${type === "secret" ? "password" : "text"}
          .value=${value == null ? "" : String(value)}
          .disabled=${disabled}
          placeholder=${field.sensitive ? this.localize.term("umbfyHub_secretPlaceholder") : ""}
          @input=${(event: Event) => {
            const target = event.target as HTMLInputElement;
            this._draft = { ...this._draft, [field.key]: target.value };
          }}
        ></uui-input>
      </label>
    `;
  }

  #renderOverview(pkg: HubPackageDto) {
    return html`
      <dl class="facts">
        <div>
          <dt>${this.localize.term("umbfyHub_version")}</dt>
          <dd>${pkg.version}</dd>
        </div>
        <div>
          <dt>${this.localize.term("umbfyHub_status")}</dt>
          <dd>${pkg.status}</dd>
        </div>
        <div class="wide">
          <dt>${this.localize.term("umbfyHub_capabilities")}</dt>
          <dd>
            ${pkg.capabilities.length
              ? html`<ul>
                  ${pkg.capabilities.map((cap) => html`<li>${cap}</li>`)}
                </ul>`
              : this.localize.term("umbfyHub_noCapabilities")}
          </dd>
        </div>
      </dl>
      ${pkg.documentationUrl
        ? html`
            <p>
              <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
                ${this.localize.term("umbfyHub_openDocs")}
              </a>
            </p>
          `
        : nothing}
    `;
  }

  #renderDocs(pkg: HubPackageDto) {
    if (!pkg.documentationUrl) {
      return html`<p>${this.localize.term("umbfyHub_docsUnavailable")}</p>`;
    }

    return html`
      <p>
        <a href=${pkg.documentationUrl} target="_blank" rel="noopener noreferrer">
          ${this.localize.term("umbfyHub_openDocs")}
        </a>
      </p>
    `;
  }

  #back() {
    this.dispatchEvent(
      new CustomEvent("umbfy-package-back", {
        bubbles: true,
        composed: true,
      }),
    );
  }

  static override styles = css`
    :host {
      display: block;
    }

    .detail {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }

    .header {
      display: flex;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }

    .header h2 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .header p {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 48rem;
    }

    .icon {
      width: 48px;
      height: 48px;
      border-radius: var(--uui-border-radius);
      object-fit: cover;
    }

    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .facts {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: var(--uui-size-space-4);
      margin: 0;
    }

    .facts .wide {
      grid-column: 1 / -1;
    }

    .facts dt {
      margin: 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .facts dd {
      margin: var(--uui-size-space-1) 0 0;
      font-weight: 600;
    }

    .facts ul {
      margin: 0;
      padding-left: 1.1rem;
      font-weight: 500;
    }

    .config {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
    }

    .config h3 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .fields {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .field {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    select {
      max-width: 24rem;
      padding: var(--uui-size-space-2);
    }

    @media (max-width: 720px) {
      .facts {
        grid-template-columns: 1fr;
      }
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-package-detail": UmbfyHubPackageDetailElement;
  }
}
