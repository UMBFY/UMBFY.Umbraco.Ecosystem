import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { UmbModalToken, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import {
  fetchHubConfiguration,
  fetchHubConfigurationList,
  fetchHubSummary,
  fetchHubUsageStatistics,
  saveHubConfiguration,
  saveHubUsageStatistics,
  type HubUsageStatisticsDto,
  type HubSummaryDto,
  type HubConfigurationDetailDto,
  type HubConfigurationFieldDto,
  type HubConfigurationListItemDto,
} from "../api/hub.api.js";
import { packageInitials } from "../api/dashboard.js";
import "../ui/umbfy-hub-header.element.js";
import { hubPageStyles } from "../ui/page.js";

/** Optional package-owned, personal settings actions. The modal owns authorization and persistence. */
interface PackageSettingsAction {
  alias: string;
  meta: { packageId: string; label: string; description?: string; modalAlias: string };
}

@customElement("umbfy-hub-configuration")
export class UmbfyHubConfigurationElement extends UmbLitElement {
  @state()
  private _loading = true;

  @state()
  private _error = false;

  @state()
  private _saving = false;

  @state()
  private _saveError?: string;

  @state()
  private _items: HubConfigurationListItemDto[] = [];

  @state()
  private _selectedId?: string;

  @state()
  private _detail?: HubConfigurationDetailDto;

  @state()
  private _draft: Record<string, unknown> = {};

  @state()
  private _summary?: HubSummaryDto;

  @state()
  private _usage?: HubUsageStatisticsDto;

  @state()
  private _usageSaving = false;

  @state()
  private _settingsActions: PackageSettingsAction[] = [];

  #abort?: AbortController;

  constructor() {
    super();
    // Like package navigation, this is an additive UMBFY extension type.
    this.observe(umbExtensionsRegistry.byType("umbfyPackageSettingsAction" as "section"), (manifests) => {
      this._settingsActions = manifests as unknown as PackageSettingsAction[];
    });
  }

  async #openSettingsAction(action: PackageSettingsAction): Promise<void> {
    const token = new UmbModalToken<Record<string, never>, unknown>(
      action.meta.modalAlias, { modal: { type: "sidebar", size: "small" } });
    try {
      await umbOpenModal(this, token, { data: {} });
    } catch {
      // Closing/cancelling is normal; the package modal handles its own API errors.
    }
  }

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#loadList();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #loadList(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const getConfig = async () => auth.getOpenApiConfiguration();
      const [response, summary] = await Promise.all([
        fetchHubConfigurationList(getConfig, this.#abort.signal),
        fetchHubSummary(getConfig, this.#abort.signal).catch(() => undefined),
      ]);
      this._usage = await fetchHubUsageStatistics(getConfig, this.#abort.signal).catch(() => undefined);
      // Packages with settings first, then by name.
      this._items = [...response.items].sort(
        (a, b) => Number(b.canConfigure) - Number(a.canConfigure) || a.name.localeCompare(b.name),
      );
      this._summary = summary;
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._items = [];
    } finally {
      this._loading = false;
    }
  }

  async #openPackage(packageId: string): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._selectedId = packageId;
    this._detail = undefined;
    this._saveError = undefined;
    this._loading = true;
    this._error = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const detail = await fetchHubConfiguration(
        async () => auth.getOpenApiConfiguration(),
        packageId,
        this.#abort.signal,
      );
      this._detail = detail;
      this._draft = { ...detail.values };
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  async #save(): Promise<void> {
    if (!this._selectedId || !this._detail?.canConfigure) {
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
        this._selectedId,
        this._draft,
      );
      this._detail = detail;
      this._draft = { ...detail.values };
    } catch (error) {
      this._saveError = this.localize.term("umbfyHub_configSaveError");
      console.error(error);
    } finally {
      this._saving = false;
    }
  }

  override render() {
    return html`
      <div class="page">
        <umbfy-hub-header
          heading=${this._detail?.title ?? this.localize.term("umbfyHub_navConfiguration")}
          subtitle=${this._detail ? (this._detail.description ?? "") : this.localize.term("umbfyHub_configurationSubtitle")}
        >
          ${this._selectedId
            ? html`<uui-button
                slot="actions"
                look="outline"
                label=${this.localize.term("umbfyHub_back")}
                @click=${() => {
                  this._selectedId = undefined;
                  this._detail = undefined;
                }}
              ></uui-button>`
            : nothing}
        </umbfy-hub-header>

        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${this._error
          ? html`<uui-box>
              <p role="alert">${this.localize.term("umbfyHub_loadError")}</p>
            </uui-box>`
          : nothing}

        ${!this._loading && !this._error
          ? this._selectedId
            ? this.#renderDetail()
            : this.#renderList()
          : nothing}

      </div>
    `;
  }

  #renderList() {
    if (this._items.length === 0) {
      return html`
        <uui-box>
          <p><strong>${this.localize.term("umbfyHub_configurationEmpty")}</strong></p>
          <p>${this.localize.term("umbfyHub_configurationFoundation")}</p>
        </uui-box>
      `;
    }

    return html`
      <uui-box class="list-box">
        <ul class="list" aria-label=${this.localize.term("umbfyHub_navConfiguration")}>
          ${this._items.map((item) => {
            const icon = html`<span class="item-icon item-icon--initials" aria-hidden="true">${packageInitials(item.name)}</span>`;
            const text = html`<span class="text"><span class="name">${item.name}</span><span class="desc">${item.description ?? ""}</span></span>`;
            return html`<li>
              ${item.canConfigure
                ? html`<button class="row" type="button" @click=${() => void this.#openPackage(item.packageId)}>
                    ${icon}${text}
                    <span class="go">${this.localize.term("umbfyHub_settingsAvailable")}<uui-icon name="icon-navigation-right" aria-hidden="true"></uui-icon></span>
                  </button>`
                : html`<div class="row row--static">${icon}${text}<span class="none">${this.localize.term("umbfyHub_settingsNone")}</span></div>`}
            </li>`;
          })}
        </ul>
      </uui-box>
      ${this.#renderUsage()}
      ${this.#renderAbout()}
    `;
  }

  async #setUsage(enabled: boolean): Promise<void> {
    this._usageSaving = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) return;
      this._usage = await saveHubUsageStatistics(async () => auth.getOpenApiConfiguration(), enabled);
    } catch {
      // The toggle shows the stored state; a failed save leaves it unchanged.
    } finally {
      this._usageSaving = false;
    }
  }

  #renderUsage() {
    const u = this._usage;
    if (!u) return nothing;
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_usageTitle")}>
        <p class="about">${this.localize.term("umbfyHub_usageBody")}</p>
        ${!u.allowed
          ? html`<p class="about">${this.localize.term("umbfyHub_usageNotAllowed")}</p>`
          : u.connected
            ? html`<p class="about">${this.localize.term("umbfyHub_usageConnected")}</p>`
            : html`
                <uui-toggle
                  label=${u.enabled ? this.localize.term("umbfyHub_usageOn") : this.localize.term("umbfyHub_usageOff")}
                  .checked=${u.enabled}
                  ?disabled=${!u.canChange || this._usageSaving}
                  @change=${(e: Event) => void this.#setUsage((e.target as HTMLInputElement).checked)}
                ></uui-toggle>
                ${!u.canChange ? html`<p class="about">${this.localize.term("umbfyHub_usageAdminsOnly")}</p>` : nothing}
                ${u.lastSentUtc
                  ? html`<p class="about">${this.localize.term("umbfyHub_usageLastSent")}: ${new Date(u.lastSentUtc).toLocaleString()}</p>`
                  : nothing}
              `}
        <details class="preview">
          <summary>${this.localize.term("umbfyHub_usagePreview")}</summary>
          <pre>${JSON.stringify(u.preview, null, 2)}</pre>
        </details>
      </uui-box>
    `;
  }

  #renderAbout() {
    const s = this._summary;
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_aboutTitle")}>
        <p class="about">${this.localize.term("umbfyHub_aboutBody")}</p>
        ${s
          ? html`<dl class="about-facts">
              <dt>${this.localize.term("umbfyHub_summaryHubVersion")}</dt><dd>${s.hubVersion}</dd>
              <dt>${this.localize.term("umbfyHub_summaryInstalled")}</dt><dd>${s.installedPackageCount}</dd>
              <dt>${this.localize.term("umbfyHub_accountTitle")}</dt><dd>${s.isConnected ? this.localize.term("umbfyHub_portalConnected") : this.localize.term("umbfyHub_portalNotConnected")}</dd>
              ${s.installationId ? html`<dt>${this.localize.term("umbfyHub_installationId")}</dt><dd class="mono">${s.installationId}</dd>` : nothing}
            </dl>`
          : nothing}
      </uui-box>
    `;
  }

  #renderDetail() {
    const detail = this._detail;
    if (!detail) {
      return nothing;
    }

    return html`
      <section class="detail">
        ${this._settingsActions.filter(action => action.meta.packageId === detail.packageId).map(action => html`
          <uui-box headline=${action.meta.label}>
            ${action.meta.description ? html`<p class="cat-desc">${action.meta.description}</p>` : nothing}
            <uui-button look="outline" label=${action.meta.label}
              @click=${() => void this.#openSettingsAction(action)}></uui-button>
          </uui-box>
        `)}
        ${detail.categories.map(
          (category) => html`
            <uui-box headline=${category.name}>
              ${category.description ? html`<p class="cat-desc">${category.description}</p>` : nothing}
              <div class="fields">
                ${category.fields.map((field) => this.#renderField(field))}
              </div>
            </uui-box>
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
      </section>
    `;
  }

  #renderField(field: HubConfigurationFieldDto) {
    const value = this._draft[field.key];
    const disabled = field.readOnly || !this._detail?.canConfigure;
    const type = field.type.toLowerCase();

    if (type === "boolean") {
      return html`
        <label class="field">
          <span>${field.label}</span>
          <uui-toggle
            label=${field.label}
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
            label=${field.label}
            .value=${value == null ? "" : String(value)}
            .disabled=${disabled}
            min=${field.min ?? nothing}
            max=${field.max ?? nothing}
            @input=${(event: Event) => {
              const target = event.target as HTMLInputElement;
              const parsed = target.value.trim() === "" ? NaN : Number(target.value);
              this._draft = {
                ...this._draft,
                [field.key]: Number.isSafeInteger(parsed) ? parsed : target.value,
              };
            }}
          ></uui-input>
        </label>
      `;
    }

    const inputType = type === "secret" ? "password" : "text";
    return html`
      <label class="field">
        <span>${field.label}</span>
        <uui-input
          type=${inputType}
          .value=${value == null ? "" : String(value)}
          .disabled=${disabled}
          placeholder=${field.sensitive ? this.localize.term("umbfyHub_secretPlaceholder") : ""}
          @input=${(event: Event) => {
            const target = event.target as HTMLInputElement;
            this._draft = { ...this._draft, [field.key]: target.value };
          }}
        ></uui-input>
        ${field.description ? html`<small>${field.description}</small>` : nothing}
      </label>
    `;
  }

  static override styles = [
    hubPageStyles,
    css`

    .list {
      list-style: none;
      margin: 0;
      padding: 0;
    }

    .list li + li {
      border-top: 1px solid var(--uui-color-divider, var(--uui-color-border));
    }

    .row {
      all: unset;
      box-sizing: border-box;
      display: grid;
      grid-template-columns: auto 1fr auto;
      gap: var(--uui-size-space-4);
      align-items: center;
      width: 100%;
      padding: var(--uui-size-space-4) var(--uui-size-space-2);
      cursor: pointer;
    }

    .row:hover {
      background: var(--uui-color-surface-alt);
    }

    .row:focus-visible {
      outline: 2px solid var(--uui-color-focus);
      outline-offset: -2px;
    }

    .row--static {
      cursor: default;
    }

    .row--static:hover {
      background: none;
    }

    .item-icon {
      width: 32px;
      height: 32px;
      border-radius: 6px;
      object-fit: cover;
    }

    .item-icon--initials {
      display: grid;
      place-items: center;
      font-size: 12px;
      font-weight: 700;
      color: var(--uui-color-interactive);
      background: var(--uui-color-surface-alt);
      border: 1px solid var(--uui-color-border);
      box-sizing: border-box;
    }

    .text {
      display: grid;
      gap: 2px;
      min-width: 0;
    }

    .row .name {
      font-weight: 600;
    }

    .row .desc {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .go {
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      color: var(--uui-color-interactive);
      white-space: nowrap;
    }

    .none {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      white-space: nowrap;
    }

    .about {
      margin: 0 0 var(--uui-size-space-4);
      color: var(--uui-color-text-alt);
      max-width: 60ch;
      line-height: 1.45;
    }

    .about-facts {
      display: grid;
      grid-template-columns: max-content 1fr;
      gap: var(--uui-size-space-2) var(--uui-size-space-5);
      margin: 0;
    }

    .about-facts dt {
      color: var(--uui-color-text-alt);
    }

    .about-facts dd {
      margin: 0;
    }

    .mono {
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: var(--uui-type-small-size);
      overflow-wrap: anywhere;
    }

    .detail {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
    }

    .cat-desc {
      margin: 0 0 var(--uui-size-space-3);
      color: var(--uui-color-text-alt);
    }

    .fields {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
    }

    .field {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    .field small {
      color: var(--uui-color-text-alt);
    }

    select {
      max-width: 24rem;
    }

    .preview summary {
      cursor: pointer;
      color: var(--uui-color-interactive);
      margin-top: var(--uui-size-space-3);
    }

    .preview pre {
      background: var(--uui-color-surface-alt);
      padding: var(--uui-size-space-3);
      border-radius: var(--uui-border-radius);
      overflow: auto;
      font-size: var(--uui-type-small-size);
    }
  `,
  ];
}

export default UmbfyHubConfigurationElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-configuration": UmbfyHubConfigurationElement;
  }
}
