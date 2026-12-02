import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchContentStudioInventory,
  fetchContentStudioInventoryItem,
  fetchContentStudioOverview,
  fetchContentStudioSchema,
  type ContentInventoryItem,
  type ContentStudioInventoryPage,
  type ContentStudioOverview,
  type ContentStudioSchema,
  type ContentTypeProfile,
} from "../api/content-studio-intelligence.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";

type TabId = "overview" | "inventory" | "schema";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

const PAGE_SIZE = 25;

@customElement("umbfy-content-studio-dashboard")
export class ContentStudioDashboardElement extends UmbLitElement {
  @state()
  private _tab: TabId = "overview";

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _overview?: ContentStudioOverview;

  @state()
  private _schema?: ContentStudioSchema;

  @state()
  private _inventory?: ContentStudioInventoryPage;

  @state()
  private _search = "";

  @state()
  private _publicationStatus = "";

  @state()
  private _documentTypeAlias = "";

  @state()
  private _culture = "";

  @state()
  private _skip = 0;

  @state()
  private _detail?: ContentInventoryItem;

  @state()
  private _detailOpen = false;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#loadActiveTab();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  async #loadActiveTab(): Promise<void> {
    this.#abort?.abort();
    const abort = new AbortController();
    this.#abort = abort;
    this._loading = true;
    this._error = undefined;

    try {
      if (this._tab === "overview") {
        this._overview = await fetchContentStudioOverview(() => this.#authConfig(), abort.signal);
      } else if (this._tab === "schema") {
        this._schema = await fetchContentStudioSchema(() => this.#authConfig(), abort.signal);
      } else {
        if (!this._schema) {
          this._schema = await fetchContentStudioSchema(() => this.#authConfig(), abort.signal);
        }
        this._inventory = await fetchContentStudioInventory(
          () => this.#authConfig(),
          {
            skip: this._skip,
            take: PAGE_SIZE,
            search: this._search || undefined,
            publicationStatus: this._publicationStatus || undefined,
            documentTypeAlias: this._documentTypeAlias || undefined,
            culture: this._culture || undefined,
          },
          abort.signal,
        );
      }
    } catch (error) {
      if (abort.signal.aborted) return;
      this._error = requestErrorKind(error);
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  #selectTab(tab: TabId): void {
    if (this._tab === tab) return;
    this._tab = tab;
    this._skip = 0;
    void this.#loadActiveTab();
  }

  #applyInventoryFilters(): void {
    this._skip = 0;
    void this.#loadActiveTab();
  }

  async #openDetail(key: string): Promise<void> {
    this._detailOpen = true;
    this._detail = undefined;
    try {
      this._detail = await fetchContentStudioInventoryItem(
        () => this.#authConfig(),
        key,
        this._culture || undefined,
      );
    } catch (error) {
      this._error = requestErrorKind(error);
      this._detailOpen = false;
    }
  }

  override render() {
    return html`
      <header class="header">
        <h1>${this.localize.term("contentStudio_title")}</h1>
        <p class="tagline">${this.localize.term("contentStudio_tagline")}</p>
      </header>

      <div class="tabs" role="tablist" aria-label=${this.localize.term("contentStudio_title")}>
        ${this.#tabButton("overview", "contentStudio_tabOverview")}
        ${this.#tabButton("inventory", "contentStudio_tabInventory")}
        ${this.#tabButton("schema", "contentStudio_tabSchema")}
      </div>

      ${this.#renderBody()}
      ${this._detailOpen ? this.#renderDetailDialog() : nothing}
    `;
  }

  #tabButton(id: TabId, labelKey: string) {
    const selected = this._tab === id;
    return html`<uui-button
      role="tab"
      look=${selected ? "primary" : "secondary"}
      aria-selected=${selected ? "true" : "false"}
      @click=${() => this.#selectTab(id)}
      >${this.localize.term(labelKey)}</uui-button
    >`;
  }

  #renderBody() {
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_statusLoading")}</span>
      </div>`;
    }

    if (this._error) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
        ${this._error === "failed"
          ? html`<uui-button look="secondary" @click=${() => void this.#loadActiveTab()}>
              ${this.localize.term("contentStudio_statusRetry")}
            </uui-button>`
          : nothing}
      </div>`;
    }

    if (this._tab === "overview") return this.#renderOverview();
    if (this._tab === "schema") return this.#renderSchema();
    return this.#renderInventory();
  }

  #renderOverview() {
    const overview = this._overview;
    if (!overview) return nothing;

    if (overview.documentTypeCount === 0 && overview.elementTypeCount === 0) {
      return html`<section class="empty" aria-labelledby="cs-empty">
        <h2 id="cs-empty">${this.localize.term("contentStudio_overviewEmpty")}</h2>
      </section>`;
    }

    return html`
      <uui-box headline=${this.localize.term("contentStudio_overviewHeadline")}>
        <div class="metrics" role="list">
          ${this.#metric(this.localize.term("contentStudio_overviewDocumentTypes"), overview.documentTypeCount)}
          ${this.#metric(this.localize.term("contentStudio_overviewElementTypes"), overview.elementTypeCount)}
          ${this.#metric(this.localize.term("contentStudio_overviewBlockEditors"), overview.blockEditorCount)}
          ${this.#metric(this.localize.term("contentStudio_overviewInventory"), overview.inventoryTotal)}
          ${this.#metric(this.localize.term("contentStudio_overviewSupported"), overview.coverage.supportedCount)}
          ${this.#metric(
            this.localize.term("contentStudio_overviewUnsupported"),
            overview.coverage.unsupportedCount + overview.coverage.unknownCount,
          )}
        </div>
        <p class="meta">
          ${this.localize.term("contentStudio_statusVersion", overview.version)} ·
          ${this.localize.term("contentStudio_overviewFingerprint")}:
          <code>${overview.schemaFingerprint.slice(0, 12)}…</code>
        </p>
        ${overview.cultures.length
          ? html`<p class="meta">${this.localize.term("contentStudio_overviewCultures")}: ${overview.cultures.join(", ")}</p>`
          : nothing}
        ${overview.inventoryTruncated
          ? html`<p class="warn" role="status">${this.localize.term("contentStudio_overviewTruncated")}</p>`
          : nothing}
      </uui-box>
    `;
  }

  #metric(label: string, value: number) {
    return html`<div class="metric" role="listitem">
      <span class="metric-value">${value}</span>
      <span class="metric-label">${label}</span>
    </div>`;
  }

  #renderInventory() {
    const page = this._inventory;
    const documentTypes = this._schema?.documentTypes.map((t) => t.alias) ?? [];

    return html`
      <uui-box headline=${this.localize.term("contentStudio_tabInventory")}>
        <div class="filters">
          <uui-input
            label=${this.localize.term("contentStudio_inventorySearch")}
            .value=${this._search}
            @input=${(e: Event) => {
              this._search = (e.target as HTMLInputElement).value;
            }}
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter") this.#applyInventoryFilters();
            }}
          ></uui-input>
          <label>
            <span>${this.localize.term("contentStudio_inventoryFilterStatus")}</span>
            <select
              .value=${this._publicationStatus}
              @change=${(e: Event) => {
                this._publicationStatus = (e.target as HTMLSelectElement).value;
                this.#applyInventoryFilters();
              }}
            >
              <option value="">${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              <option value="published">${this.localize.term("contentStudio_inventoryFilterPublished")}</option>
              <option value="draft">${this.localize.term("contentStudio_inventoryFilterDraft")}</option>
            </select>
          </label>
          <label>
            <span>${this.localize.term("contentStudio_inventoryFilterType")}</span>
            <select
              .value=${this._documentTypeAlias}
              @change=${(e: Event) => {
                this._documentTypeAlias = (e.target as HTMLSelectElement).value;
                this.#applyInventoryFilters();
              }}
            >
              <option value="">${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${documentTypes.map(
                (alias) => html`<option value=${alias} ?selected=${alias === this._documentTypeAlias}>${alias}</option>`,
              )}
            </select>
          </label>
          <uui-button look="secondary" @click=${() => this.#applyInventoryFilters()}>
            ${this.localize.term("contentStudio_statusRetry")}
          </uui-button>
        </div>

        ${!page || page.items.length === 0
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_inventoryEmpty")}</p>`
          : html`
              <table class="table">
                <thead>
                  <tr>
                    <th scope="col">${this.localize.term("contentStudio_inventoryName")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryType")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryStatus")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryUpdated")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryUrl")}</th>
                    <th scope="col"><span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span></th>
                  </tr>
                </thead>
                <tbody>
                  ${page.items.map(
                    (item) => html`<tr>
                      <td>${item.name}</td>
                      <td>${item.documentTypeAlias}</td>
                      <td>${item.publicationStatus}</td>
                      <td>${new Date(item.updateDate).toLocaleString()}</td>
                      <td>${item.publishedUrl ?? "—"}</td>
                      <td>
                        <uui-button look="secondary" compact @click=${() => void this.#openDetail(item.key)}>
                          ${this.localize.term("contentStudio_inventoryDetails")}
                        </uui-button>
                      </td>
                    </tr>`,
                  )}
                </tbody>
              </table>
              ${this.#renderPager(page)}
              ${page.truncated
                ? html`<p class="warn" role="status">${this.localize.term("contentStudio_inventoryTruncated")}</p>`
                : nothing}
            `}
      </uui-box>
    `;
  }

  #renderPager(page: ContentStudioInventoryPage) {
    const pageNumber = Math.floor(page.skip / page.take) + 1;
    const pageCount = Math.max(1, Math.ceil(page.total / page.take));
    return html`<div class="pager">
      <uui-button
        look="secondary"
        ?disabled=${page.skip <= 0}
        @click=${() => {
          this._skip = Math.max(0, page.skip - page.take);
          void this.#loadActiveTab();
        }}
        >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
      >
      <span>${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}</span>
      <uui-button
        look="secondary"
        ?disabled=${page.skip + page.take >= page.total}
        @click=${() => {
          this._skip = page.skip + page.take;
          void this.#loadActiveTab();
        }}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </div>`;
  }

  #renderDetailDialog() {
    const item = this._detail;
    return html`<div class="dialog-backdrop" role="presentation" @click=${() => (this._detailOpen = false)}>
      <div
        class="dialog"
        role="dialog"
        aria-modal="true"
        aria-label=${this.localize.term("contentStudio_inventoryDetails")}
        @click=${(e: Event) => e.stopPropagation()}
      >
        <header>
          <h2>${item?.name ?? this.localize.term("contentStudio_statusLoading")}</h2>
          <uui-button look="secondary" @click=${() => (this._detailOpen = false)}>
            ${this.localize.term("contentStudio_inventoryClose")}
          </uui-button>
        </header>
        ${item
          ? html`<dl class="detail">
              <dt>${this.localize.term("contentStudio_inventoryType")}</dt>
              <dd>${item.documentTypeName ?? item.documentTypeAlias}</dd>
              <dt>${this.localize.term("contentStudio_inventoryStatus")}</dt>
              <dd>${item.publicationStatus}</dd>
              <dt>${this.localize.term("contentStudio_inventoryUpdated")}</dt>
              <dd>${new Date(item.updateDate).toLocaleString()}</dd>
              <dt>${this.localize.term("contentStudio_inventoryUrl")}</dt>
              <dd>${item.publishedUrl ?? "—"}</dd>
              <dt>${this.localize.term("contentStudio_overviewCultures")}</dt>
              <dd>${item.availableCultures.join(", ") || "—"}</dd>
              <dt>Key</dt>
              <dd><code>${item.key}</code></dd>
            </dl>`
          : html`<uui-loader-circle></uui-loader-circle>`}
      </div>
    </div>`;
  }

  #renderSchema() {
    const schema = this._schema;
    if (!schema) return nothing;
    if (schema.documentTypes.length === 0 && schema.elementTypes.length === 0) {
      return html`<p class="empty-inline">${this.localize.term("contentStudio_schemaEmpty")}</p>`;
    }

    return html`
      <uui-box headline=${this.localize.term("contentStudio_schemaDocuments")}>
        ${schema.documentTypes.map((type) => this.#renderType(type))}
      </uui-box>
      <uui-box headline=${this.localize.term("contentStudio_schemaElements")}>
        ${schema.elementTypes.map((type) => this.#renderType(type))}
      </uui-box>
      <uui-box headline=${this.localize.term("contentStudio_schemaBlocks")}>
        ${schema.blockEditors.length === 0
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_schemaNoBlocks")}</p>`
          : schema.blockEditors.map(
              (editor) => html`<article class="type-card">
                <h3>${editor.dataTypeName}</h3>
                <p class="meta">${editor.kind} · ${editor.propertyEditorAlias}</p>
                <ul>
                  ${editor.blocks.map(
                    (block) => html`<li>
                      ${block.label ?? block.contentElementTypeAlias ?? block.contentElementTypeKey}
                      ${block.areas.length
                        ? html`<ul>
                            ${block.areas.map(
                              (area) => html`<li>
                                ${this.localize.term("contentStudio_schemaAreas")}: ${area.alias}
                                (${area.allowedElementTypeAliases.join(", ") || "any"})
                              </li>`,
                            )}
                          </ul>`
                        : nothing}
                    </li>`,
                  )}
                </ul>
              </article>`,
            )}
      </uui-box>
    `;
  }

  #renderType(type: ContentTypeProfile) {
    return html`<article class="type-card">
      <h3>${type.name} <span class="alias">(${type.alias})</span></h3>
      ${type.compositions.length
        ? html`<p class="meta">
            ${this.localize.term("contentStudio_schemaCompositions")}:
            ${type.compositions.map((c) => c.alias).join(", ")}
          </p>`
        : nothing}
      ${type.allowedChildAliases.length
        ? html`<p class="meta">
            ${this.localize.term("contentStudio_schemaAllowedChildren")}: ${type.allowedChildAliases.join(", ")}
          </p>`
        : nothing}
      <h4>${this.localize.term("contentStudio_schemaProperties")}</h4>
      <ul class="props">
        ${type.properties.map(
          (property) => html`<li>
            <strong>${property.name}</strong>
            <code>${property.propertyEditorAlias}</code>
            <uui-tag color=${property.supported ? "positive" : "warning"} look="secondary">
              ${property.supported
                ? this.localize.term("contentStudio_schemaSupported")
                : property.kind === "unknown"
                  ? this.localize.term("contentStudio_schemaUnknown")
                  : this.localize.term("contentStudio_schemaUnsupported")}
            </uui-tag>
            ${property.mandatory
              ? html`<uui-tag look="secondary">${this.localize.term("contentStudio_schemaMandatory")}</uui-tag>`
              : nothing}
            ${property.unsupportedReason
              ? html`<span class="reason">${property.unsupportedReason}</span>`
              : nothing}
          </li>`,
        )}
      </ul>
    </article>`;
  }

  static override styles = [
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-layout-1);
        padding: var(--uui-size-layout-1);
        max-width: 1200px;
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .tagline {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
      }

      .tabs {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
      }

      .status {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
      }

      .metrics {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(140px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .metric {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
      }

      .metric-value {
        font-size: var(--uui-type-h3-size);
        font-weight: 600;
      }

      .metric-label {
        color: var(--uui-color-text-alt);
      }

      .meta {
        color: var(--uui-color-text-alt);
        margin: var(--uui-size-space-4) 0 0;
      }

      .warn {
        color: var(--uui-color-warning-standalone);
      }

      .filters {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-4);
        align-items: end;
      }

      .filters label {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        font-size: var(--uui-type-small-size);
      }

      .filters select,
      .filters uui-input {
        min-width: 12rem;
      }

      .table {
        width: 100%;
        border-collapse: collapse;
      }

      .table th,
      .table td {
        text-align: left;
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: top;
      }

      .pager {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      .type-card {
        padding: var(--uui-size-space-4) 0;
        border-bottom: 1px solid var(--uui-color-border);
      }

      .type-card:last-child {
        border-bottom: 0;
      }

      .type-card h3,
      .type-card h4 {
        margin: 0 0 var(--uui-size-space-2);
      }

      .alias {
        color: var(--uui-color-text-alt);
        font-weight: 400;
      }

      .props {
        list-style: none;
        padding: 0;
        margin: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .props li {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      .reason {
        color: var(--uui-color-text-alt);
        width: 100%;
      }

      .empty,
      .empty-inline {
        color: var(--uui-color-text-alt);
      }

      .dialog-backdrop {
        position: fixed;
        inset: 0;
        background: rgba(0, 0, 0, 0.4);
        display: flex;
        align-items: center;
        justify-content: center;
        z-index: 1000;
        padding: var(--uui-size-layout-1);
      }

      .dialog {
        background: var(--uui-color-surface);
        color: var(--uui-color-text);
        border-radius: var(--uui-border-radius);
        max-width: 32rem;
        width: 100%;
        padding: var(--uui-size-layout-1);
        box-shadow: var(--uui-shadow-depth-3);
      }

      .dialog header {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        align-items: start;
      }

      .detail {
        display: grid;
        grid-template-columns: 8rem 1fr;
        gap: var(--uui-size-space-2) var(--uui-size-space-3);
      }

      .sr-only {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip: rect(0 0 0 0);
      }
    `,
  ];
}

export default ContentStudioDashboardElement;
export { ContentStudioDashboardElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-dashboard": ContentStudioDashboardElement;
  }
}
