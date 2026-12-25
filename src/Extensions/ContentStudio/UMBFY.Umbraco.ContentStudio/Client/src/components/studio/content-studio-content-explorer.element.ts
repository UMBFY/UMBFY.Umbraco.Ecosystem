import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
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
import "../../ui/content-studio-sidebar.element.js";
import "../content-studio-health-detail.element.js";
import {
  DestinationRequestGate,
  STUDIO_PAGE_SIZE,
  documentAiStudioHref,
  documentEditorHref,
  documentHealthHref,
  resolveCultureSelectionState,
  resolveDocumentWorkspaceVariant,
  studioScopeKey,
} from "./studio-destination.shared.js";
import "./content-studio-translation.element.js";
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import { contentStudioSelectStyles } from "../../ui/select.js";
import "../../ui/content-studio-pager.element.js";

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

  /** The page whose check is shown in the sidebar. */
  @state()
  private _openKey?: string;

  @state()
  private _search = "";

  @state()
  private _publicationStatus = "";

  @state()
  private _documentTypeAlias = "";

  @state()
  private _skip = 0;

  /** The page whose translation panel is open. */
  @state()
  private _translating?: ContentInventoryItem;

  #loadKey = "";
  #studio?: ContentStudioStudioContext;
  #gate = new DestinationRequestGate();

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
        this._skip = 0;
        // Never show the previous site/culture under a new selection.
        this.#clearScopeResults();
        this._translating = undefined;
        this._loading = true;
        void this.#load();
      });
    });
  }

  override disconnectedCallback(): void {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  #clearScopeResults(): void {
    this._inventory = undefined;
    this._healthByKey = {};
    this._error = undefined;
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
    const snap = this._snapshot;
    const req = this.#gate.begin(studio?.createScopeSignal());

    if (snap?.websitesFailed || !snap?.selectedSiteRootKey) {
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    this._loading = true;
    this._error = undefined;

    const siteRootKey = snap.selectedSiteRootKey;
    const culture = snap.selectedCulture || undefined;

    try {
      const getConfig = () => this.#authConfig();

      if (!this._schema) {
        const schema = await fetchContentStudioSchema(getConfig, req.signal);
        if (!req.isCurrent()) return;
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
          req.signal,
        ),
        // Sideload must match the current inventory page (same skip/take/filters/scope).
        fetchContentHealthPage(
          getConfig,
          {
            skip: this._skip,
            take: STUDIO_PAGE_SIZE,
            assessmentScope: "draft",
            search: this._search.trim() || undefined,
            documentTypeAlias: this._documentTypeAlias || undefined,
            culture,
            siteRootKey,
          },
          req.signal,
        ).catch(() => undefined),
      ]);

      if (!req.isCurrent()) return;

      this._inventory = inventory;
      const byKey: Record<string, ContentHealthAssessment> = {};
      for (const item of healthPage?.items ?? []) {
        byKey[item.contentKey] = item;
      }
      this._healthByKey = byKey;
      this._loading = false;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      this._inventory = undefined;
      this._healthByKey = {};
      this._loading = false;
    }
  }

  async #openTranslation(item: ContentInventoryItem) {
    this._translating = item;
    await this.updateComplete;
    this.renderRoot.querySelector("umbfy-content-studio-translation")?.scrollIntoView({ block: "start" });
  }

  #status(status: string): string {
    if (status.toLowerCase() === "published") return this.localize.term("contentStudio_inventoryFilterPublished");
    if (status.toLowerCase() === "draft") return this.localize.term("contentStudio_inventoryFilterDraft");
    return this.localize.term("contentStudio_inventoryFilterUnpublished");
  }

  #score(health: ContentHealthAssessment | undefined) {
    const score = health && formatScore(health.overallScore);
    return score ?? html`<span class="muted">${this.localize.term("contentStudio_healthNoScore")}</span>`;
  }

  #findings(health: ContentHealthAssessment | undefined) {
    if (!health) return html`<span class="muted">—</span>`;
    if (!health.findingCount) return html`<span class="muted">${this.localize.term("contentStudio_explorerNoFindings")}</span>`;
    return html`<uui-tag look="secondary" color=${priorityColor(health.priority)}
      >${health.findingCount} · ${this.localize.term(PRIORITY_TERMS[health.priority] ?? "contentStudio_priorityLow")}</uui-tag
    >`;
  }

  #renderActionLink(href: string | undefined, label: string, page: string) {
    return html`<uui-button
      look="secondary"
      compact
      label=${`${label}: ${page}`}
      title=${href ? nothing : this.localize.term("contentStudio_explorerCultureUnauthorized")}
      ?disabled=${!href}
      href=${href ?? nothing}
      >${label}</uui-button
    >`;
  }

  override render() {
    if (this._snapshot?.loading || (this._loading && !this._inventory && !this._error)) {
      return html`<div class="page"><uui-loader></uui-loader></div>`;
    }

    if (this._snapshot?.websitesFailed) {
      return html`
        <div class="page" data-testid="cs-content-explorer">
          <uui-box>
            <p>${this.localize.term("contentStudio_explorerWebsiteFailed")}</p>
          </uui-box>
        </div>
      `;
    }

    if (!this._snapshot?.selectedSiteRootKey) {
      return html`
        <div class="page" data-testid="cs-content-explorer">
          <uui-box>
            <p>${this.localize.term("contentStudio_explorerNeedsWebsite")}</p>
          </uui-box>
        </div>
      `;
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
        ${pageHeader(
          this.localize.term("contentStudio_explorerTitle"),
          this.localize.term("contentStudio_explorerTagline"),
        )}

        <div class="filters">
          <uui-input
            label=${this.localize.term("contentStudio_inventorySearch")}
            placeholder=${this.localize.term("contentStudio_inventorySearch")}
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
              @change=${(e: Event) => {
                this._publicationStatus = (e.target as HTMLSelectElement).value;
                this.#applyFilters();
              }}
            >
              <option value="" .selected=${this._publicationStatus === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              <option value="published" .selected=${this._publicationStatus === "published"}>${this.localize.term("contentStudio_inventoryFilterPublished")}</option>
              <option value="draft" .selected=${this._publicationStatus === "draft"}>${this.localize.term("contentStudio_inventoryFilterDraft")}</option>
            </select>
          </label>
          <label>
            <span>${this.localize.term("contentStudio_inventoryFilterType")}</span>
            <select
              @change=${(e: Event) => {
                this._documentTypeAlias = (e.target as HTMLSelectElement).value;
                this.#applyFilters();
              }}
            >
              <option value="" .selected=${this._documentTypeAlias === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${documentTypes.map(
                (type) => html`<option
                  value=${type.alias}
                  .selected=${type.alias === this._documentTypeAlias}
                  >${type.name}</option
                >`,
              )}
            </select>
          </label>
          <uui-button look="secondary" @click=${() => this.#applyFilters()}>
            ${this.localize.term("contentStudio_refresh")}
          </uui-button>
        </div>

        <uui-box>
          ${this._loading
            ? html`<uui-loader></uui-loader>`
            : !page || page.items.length === 0
              ? html`<p class="empty">${this.localize.term("contentStudio_inventoryEmpty")}</p>`
              : html`
                  <div class="scroll"><table class="table">
                    <thead>
                      <tr>
                        <th scope="col">${this.localize.term("contentStudio_healthColContent")}</th>
                        <th scope="col">${this.localize.term("contentStudio_inventoryStatus")}</th>
                        <th scope="col">${this.localize.term("contentStudio_healthColScore")}</th>
                        <th scope="col">${this.localize.term("contentStudio_healthColFindings")}</th>
                        <th scope="col">
                          <span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span>
                        </th>
                      </tr>
                    </thead>
                    <tbody>
                      ${page.items.map((item) => this.#renderRow(item))}
                    </tbody>
                  </table></div>
                  <umbfy-content-studio-pager
                    .list=${page}
                    @skip=${(e: CustomEvent<number>) => {
                      this._skip = e.detail;
                      void this.#load();
                    }}
                  ></umbfy-content-studio-pager>
                  ${page.truncated
                    ? html`<p class="warn" role="status">
                        ${this.localize.term("contentStudio_inventoryTruncated")}
                      </p>`
                    : nothing}
                `}
        </uui-box>
        ${this._translating
          ? html`<umbfy-content-studio-translation
              .siteRootKey=${this._snapshot.selectedSiteRootKey}
              .contentKey=${this._translating.key}
              .pageName=${this._translating.name}
              .sourceCulture=${culture ?? ""}
            ></umbfy-content-studio-translation>`
          : nothing}
      </div>
    `;
  }

  #renderRow(item: ContentInventoryItem) {
    const health = this._healthByKey[item.key];
    const snap = this._snapshot;
    const selectedCulture = snap?.selectedCulture;
    const cultureSelection = resolveCultureSelectionState(snap ?? { culturesFailed: true, cultures: [] });
    const variant = resolveDocumentWorkspaceVariant({
      contentKey: item.key,
      availableCultures: item.availableCultures,
      selectedCulture,
      cultureSelection,
    });
    const editorHref = documentEditorHref(
      item.key,
      variant.kind === "unauthorized" ? undefined : variant,
    );
    const healthHref = documentHealthHref(item.key, item.availableCultures, selectedCulture, cultureSelection);
    const aiHref = documentAiStudioHref(item.key, item.availableCultures, selectedCulture, cultureSelection);

    return html`<tr>
      <td class="name">
        <a href=${editorHref}>${item.name}</a>
        <span class="sub-line">${item.documentTypeName || item.documentTypeAlias}${item.publishedUrl ? ` · ${item.publishedUrl}` : ""}</span>
      </td>
      <td>
        <uui-tag look="secondary" color=${item.publicationStatus.toLowerCase() === "published" ? "positive" : "default"}
          >${this.#status(item.publicationStatus)}</uui-tag
        >
      </td>
      <td>${this.#score(health)}</td>
      <td>${this.#findings(health)}</td>
      <td class="actions">
        <div class="row-buttons">
          ${this.#renderActionLink(aiHref, this.localize.term("contentStudio_explorerOpenAi"), item.name)}
          ${item.availableCultures?.length
            ? html`<uui-button
                look="secondary"
                compact
                label=${`${this.localize.term("contentStudio_explorerTranslate")}: ${item.name}`}
                @click=${() => void this.#openTranslation(item)}
                >${this.localize.term("contentStudio_explorerTranslate")}</uui-button
              >`
            : nothing}
          ${health
            ? html`<uui-button
                look="secondary"
                compact
                label=${`${this.localize.term("contentStudio_explorerOpenHealth")}: ${item.name}`}
                aria-haspopup="dialog"
                @click=${() => (this._openKey = item.key)}
                >${this.localize.term("contentStudio_explorerOpenHealth")}</uui-button
              >`
            : this.#renderActionLink(healthHref, this.localize.term("contentStudio_explorerOpenHealth"), item.name)}
        </div>
      </td>
    </tr>
    ${health && this._openKey === item.key
      ? html`<umbfy-content-studio-sidebar .headline=${item.name} @sidebar-close=${() => (this._openKey = undefined)}>
          <uui-box><umbfy-content-studio-health-detail .assessment=${health}></umbfy-content-studio-health-detail></uui-box>
          <uui-button slot="actions" look="secondary" label=${this.localize.term("contentStudio_explorerOpenPage")} href=${editorHref}></uui-button>
        </umbfy-content-studio-sidebar>`
      : nothing}`;
  }

  static override styles = [UmbTextStyles, contentStudioPageStyles, contentStudioSelectStyles];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-content-explorer": ContentStudioContentExplorerElement;
  }
}

export default ContentStudioContentExplorerElement;
export { ContentStudioContentExplorerElement as element };
