import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchHubConfiguration,
  fetchHubConfigurationList,
  saveHubConfiguration,
  type HubConfigurationDetailDto,
  type HubConfigurationFieldDto,
  type HubConfigurationListItemDto,
} from "../api/hub.api.js";
import "../ui/umbfy-hub-header.element.js";
import "../ui/umbfy-hub-footer.element.js";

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

  #abort?: AbortController;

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

      const response = await fetchHubConfigurationList(
        async () => auth.getOpenApiConfiguration(),
        this.#abort.signal,
      );
      this._items = response.items;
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
          title=${this.localize.term("umbfyHub_navConfiguration")}
          subtitle=${this.localize.term("umbfyHub_configurationSubtitle")}
        ></umbfy-hub-header>

        ${this._loading
          ? html`<p role="status">${this.localize.term("umbfyHub_loading")}</p>`
          : nothing}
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

        <umbfy-hub-footer></umbfy-hub-footer>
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
      <section class="list" aria-label=${this.localize.term("umbfyHub_navConfiguration")}>
        ${this._items.map(
          (item) => html`
            <button class="row" type="button" @click=${() => void this.#openPackage(item.packageId)}>
              <span class="name">${item.name}</span>
              <span class="desc">${item.description ?? ""}</span>
            </button>
          `,
        )}
      </section>
    `;
  }

  #renderDetail() {
    const detail = this._detail;
    if (!detail) {
      return nothing;
    }

    return html`
      <section class="detail">
        <div class="toolbar">
          <uui-button
            look="secondary"
            label=${this.localize.term("umbfyHub_backToConfiguration")}
            @click=${() => {
              this._selectedId = undefined;
              this._detail = undefined;
            }}
          >
            ${this.localize.term("umbfyHub_backToConfiguration")}
          </uui-button>
        </div>

        <header>
          <h2>${detail.title}</h2>
          ${detail.description ? html`<p>${detail.description}</p>` : nothing}
        </header>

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
            min=${field.min ?? nothing}
            max=${field.max ?? nothing}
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

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    .page {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-6);
      min-height: 100%;
    }

    .list {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    .row {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      cursor: pointer;
      text-align: left;
    }

    .row .name {
      font-weight: 600;
    }

    .row .desc {
      color: var(--uui-color-text-alt);
    }

    .detail {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
    }

    .detail header h2 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .detail header p,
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
      padding: var(--uui-size-space-2);
    }
  `;
}

export default UmbfyHubConfigurationElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-configuration": UmbfyHubConfigurationElement;
  }
}
