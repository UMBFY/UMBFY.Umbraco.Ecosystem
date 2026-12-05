import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  fetchContentStudioInventory,
  fetchContentStudioSchema,
  type ContentInventoryItem,
  type ContentStudioInventoryPage,
  type ContentStudioSchema,
} from "../../api/content-studio-intelligence.api.js";
import {
  fetchContentHealthPage,
  formatScore,
  type ContentHealthAssessment,
} from "../../api/content-studio-health.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import { PRIORITY_TERMS, priorityColor } from "../health-terms.js";
import {
  STUDIO_HEALTH_SIDELOAD_TAKE,
  STUDIO_PAGE_SIZE,
  documentAiStudioHref,
  documentEditorHref,
  documentHealthHref,
  studioScopeKey,
} from "./studio-destination.shared.js";

@customElement("umbfy-content-studio-content-explorer")
export class ContentStudioContentExplorerElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _schema?: ContentStudioSchema;

  @state()
  private _inventory?: ContentStudioInventoryPage;

  @state()
  private _healthByKey: Record<string, ContentHealthAssessment> = {};

  @state()
  private _search = "";

  @state()
  private _publicationStatus = "";

  @state()
  private _documentTypeAlias = "";

  @state()
  private _skip = 0;

  #loadKey = "";
  #studio?: ContentStudioStudioContext;
  #generation = -1;

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.#studio = ctx;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        if (snapshot.loading) return;
        const key = studioScopeKey(snapshot);
        if (key === this.#loadKey) return;
        this.#loadKey = key;
        this.#generation = snapshot.generation;
        this._skip = 0;
        void this.#load();
      });
    });
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    const config = auth.getOpenApiConfiguration();
    return {
      base: config.base,
      credentials: config.credentials,
      token: config.token,
    };
  }

  #applyFilters(): void {
    this._skip = 0;
    void this.#load();
  }

  async #load(): Promise<void> {
    const studio = this.#studio;
    const signal = studio?.createScopeSignal();
    const generation = this.#generation;
    this._loading = true;
    this._error = undefined;

    try {
      const getConfig = () => this.#authConfig();
      const snap = this._snapshot;
      const culture = snap?.selectedCulture || undefined;
      const siteRootKey = snap?.selectedSiteRootKey || undefined;

      if (!this._schema) {
        const schema = await fetchContentStudioSchema(getConfig, signal);
        if (signal?.aborted || studio?.getGeneration() !== generation) return;
        this._schema = schema;
      }

      const [inventory, healthPage] = await Promise.all([
        fetchContentStudioInventory(
          getConfig,
          {
            skip: this._skip,
            take: STUDIO_PAGE_SIZE,
            search: this._search.trim() || undefined,
            publicationStatus: this._publicationStatus || undefined,
            documentTypeAlias: this._documentTypeAlias || undefined,
            culture,
            siteRootKey,
          },
          signal,
        ),
        fetchContentHealthPage(
          getConfig,
          {
            skip: 0,
            take: STUDIO_HEALTH_SIDELOAD_TAKE,
            assessmentScope: "draft",
            search: this._search.trim() || undefined,
            documentTypeAlias: this._documentTypeAlias || undefined,
            culture,
            siteRootKey,
          },
          signal,
        ).catch(() => undefined),
      ]);

      if (signal?.aborted || studio?.getGeneration() !== generation) return;

      this._inventory = inventory;
      const byKey: Record<string, ContentHealthAssessment> = {};
      for (const item of healthPage?.items ?? []) {
        byKey[item.contentKey] = item;
      }
      this._healthByKey = byKey;
      this._loading = false;
    } catch (error) {
      if (signal?.aborted || studio?.getGeneration() !== generation) return;
      this._error = requestErrorKind(error);
      this._loading = false;
    }
  }

  #typeLabel(item: ContentInventoryItem): string {
    if (item.documentTypeName && item.documentTypeName !== item.documentTypeAlias) {
      return `${item.documentTypeName} (${item.documentTypeAlias})`;
    }
    return item.documentTypeName ?? item.documentTypeAlias;
  }

  #pathLabel(item: ContentInventoryItem): string {
    return item.path || item.publishedUrl || "—";
  }

  #overallScore(health: ContentHealthAssessment | undefined): string {
    if (!health) return "—";
    return formatScore(health.overallScore) ?? this.localize.term("contentStudio_healthInsufficient");
  }

  #seoScore(health: ContentHealthAssessment | undefined): string {
    if (!health) return "—";
    return formatScore(health.seoReadinessScore) ?? "—";
  }

  override render() {
    if (this._snapshot?.loading || (this._loading && !this._inventory && !this._error)) {
      return html`<div class="page"><uui-loader></uui-loader></div>`;
    }

    if (this._error) {
      const errorTerm =
        this._error === "unauthorized"
          ? "contentStudio_statusUnauthorized"
          : this._error === "forbidden"
            ? "contentStudio_statusForbidden"
            : "contentStudio_statusFailed";
      return html`
        <div class="page" data-testid="cs-content-explorer">
          <uui-box>
            <p>${this.localize.term(errorTerm)}</p>
            <uui-button look="secondary" @click=${() => void this.#load()}
              >${this.localize.term("contentStudio_statusRetry")}</uui-button
            >
          </uui-box>
        </div>
      `;
    }

    const page = this._inventory;
    const documentTypes = this._schema?.documentTypes ?? [];
    const culture = this._snapshot?.selectedCulture;

    return html`
      <div class="page" data-testid="cs-content-explorer">
        <header class="header">
          <h1>${this.localize.term("contentStudio_explorerTitle")}</h1>
          <p>${this.localize.term("contentStudio_explorerTagline")}</p>
        </header>

        <div class="filters">
          <uui-input
            label=${this.localize.term("contentStudio_inventorySearch")}
            .value=${this._search}
            @input=${(e: Event) => {
              this._search = (e.target as HTMLInputElement).value;
            }}
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter") this.#applyFilters();
            }}
          ></uui-input>
          <label>
            <span>${this.localize.term("contentStudio_inventoryFilterStatus")}</span>
            <select
              .value=${this._publicationStatus}
              @change=${(e: Event) => {
                this._publicationStatus = (e.target as HTMLSelectElement).value;
                this.#applyFilters();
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
                this.#applyFilters();
              }}
            >
              <option value="">${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${documentTypes.map(
                (type) => html`<option
                  value=${type.alias}
                  ?selected=${type.alias === this._documentTypeAlias}
                  >${type.name} (${type.alias})</option
                >`,
              )}
            </select>
          </label>
          <div class="culture-label" aria-live="polite">
            <span>${this.localize.term("contentStudio_inventoryFilterCulture")}</span>
            <strong>${culture || this.localize.term("contentStudio_studioCultureEmpty")}</strong>
          </div>
          <uui-button look="secondary" @click=${() => this.#applyFilters()}>
            ${this.localize.term("contentStudio_statusRetry")}
          </uui-button>
        </div>

        <uui-box>
          ${this._loading
            ? html`<uui-loader></uui-loader>`
            : !page || page.items.length === 0
              ? html`<p class="empty">${this.localize.term("contentStudio_inventoryEmpty")}</p>`
              : html`
                  <table class="table">
                    <thead>
                      <tr>
                        <th scope="col">${this.localize.term("contentStudio_inventoryName")}</th>
                        <th scope="col">${this.localize.term("contentStudio_inventoryType")}</th>
                        <th scope="col">${this.localize.term("contentStudio_inventoryStatus")}</th>
                        <th scope="col">${this.localize.term("contentStudio_healthColScore")}</th>
                        <th scope="col">${this.localize.term("contentStudio_healthColSeo")}</th>
                        <th scope="col">${this.localize.term("contentStudio_healthColFindings")}</th>
                        <th scope="col">${this.localize.term("contentStudio_healthColPriority")}</th>
                        <th scope="col">${this.localize.term("contentStudio_inventoryUrl")}</th>
                        <th scope="col">
                          <span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span>
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      ${page.items.map((item) => this.#renderRow(item))}
                    </tbody>
                  </table>
                  ${this.#renderPager(page)}
                  ${page.truncated
                    ? html`<p class="warn" role="status">
                        ${this.localize.term("contentStudio_inventoryTruncated")}
                      </p>`
                    : nothing}
                `}
        </uui-box>
      </div>
    `;
  }

  #renderRow(item: ContentInventoryItem) {
    const health = this._healthByKey[item.key];
    return html`<tr>
      <td>${item.name}</td>
      <td>${this.#typeLabel(item)}</td>
      <td>${item.publicationStatus}</td>
      <td>${this.#overallScore(health)}</td>
      <td>${this.#seoScore(health)}</td>
      <td>${health ? health.findingCount : "—"}</td>
      <td>
        ${health
          ? html`<uui-tag look="primary" color=${priorityColor(health.priority)}
              >${this.localize.term(PRIORITY_TERMS[health.priority] ?? "contentStudio_priorityLow")}</uui-tag
            >`
          : "—"}
      </td>
      <td>${this.#pathLabel(item)}</td>
      <td class="actions">
        <a href=${documentEditorHref(item.key)}>${this.localize.term("contentStudio_explorerOpenEditor")}</a>
        <a href=${documentHealthHref(item.key)}>${this.localize.term("contentStudio_explorerOpenHealth")}</a>
        <a href=${documentAiStudioHref(item.key)}>${this.localize.term("contentStudio_explorerOpenAi")}</a>
      </td>
    </tr>`;
  }

  #renderPager(page: ContentStudioInventoryPage) {
    const pageNumber = Math.floor(page.skip / page.take) + 1;
    const pageCount = Math.max(1, Math.ceil(page.total / page.take));
    return html`<nav class="pager" aria-label=${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}>
      <uui-button
        look="secondary"
        ?disabled=${page.skip <= 0}
        @click=${() => {
          this._skip = Math.max(0, page.skip - page.take);
          void this.#load();
        }}
        >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
      >
      <span>${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}</span>
      <uui-button
        look="secondary"
        ?disabled=${page.skip + page.take >= page.total}
        @click=${() => {
          this._skip = page.skip + page.take;
          void this.#load();
        }}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </nav>`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .page {
        padding: var(--uui-size-space-6);
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-font-size-7);
      }

      .header p {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
      }

      .filters {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: end;
      }

      .filters label,
      .culture-label {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        font-size: var(--uui-type-small-size);
      }

      .filters select,
      .filters uui-input {
        min-width: 12rem;
      }

      .culture-label strong {
        font-size: var(--uui-type-default-size);
        font-weight: 600;
        padding: var(--uui-size-space-2) 0;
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

      .actions {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
      }

      .actions a {
        color: var(--uui-color-interactive);
        white-space: nowrap;
      }

      .pager {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      .empty {
        color: var(--uui-color-text-alt);
        margin: 0;
      }

      .warn {
        color: var(--uui-color-warning-standalone);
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

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-content-explorer": ContentStudioContentExplorerElement;
  }
}

export default ContentStudioContentExplorerElement;
export { ContentStudioContentExplorerElement as element };
