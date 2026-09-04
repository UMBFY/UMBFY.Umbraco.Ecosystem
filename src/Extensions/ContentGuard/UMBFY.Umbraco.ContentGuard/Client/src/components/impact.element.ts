import {
  css,
  html,
  nothing,
  customElement,
  state,
  property,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_DOCUMENT_ENTITY_TYPE } from "@umbraco-cms/backoffice/document";
import { UMB_MEDIA_ENTITY_TYPE } from "@umbraco-cms/backoffice/media";
import { UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/document";
import { UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/media";
import type {
  DependencyImpactItemDto,
  DependencyImpactResponseDto,
  ImpactDirection,
  ImpactRelationshipHealth,
  ImpactRisk,
  ImpactSourceKind,
} from "../api/impact.api.js";
import { fetchDependencyImpact } from "../api/impact.api.js";

const PAGE_SIZE = 25;

@customElement("umbfy-content-guard-impact")
export class ContentGuardImpactElement extends UmbLitElement {
  @property({ type: String })
  rootKind: ImpactSourceKind = "content";

  @state()
  private _loading = false;

  @state()
  private _error = false;

  @state()
  private _response?: DependencyImpactResponseDto;

  @state()
  private _skip = 0;

  @state()
  private _direction: ImpactDirection = "both";

  @state()
  private _depth = 1;

  @state()
  private _healthFilter = "";

  @state()
  private _cultureFilter = "";

  #unique?: string;
  #abort?: AbortController;
  #loadGeneration = 0;

  constructor() {
    super();

    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (entity) => {
      if (!entity) {
        return;
      }

      this.#applyEntityType(entity.getEntityType());

      this.observe(entity.unique, (unique) => {
        const next = unique ? String(unique) : undefined;
        this.#applyEntityType(entity.getEntityType());
        if (next === this.#unique) {
          return;
        }
        this.#unique = next;
        this._skip = 0;
        void this.#load();
      });
    });
  }

  #applyEntityType(entityType: string | undefined): void {
    if (entityType === UMB_MEDIA_ENTITY_TYPE) {
      this.rootKind = "media";
    } else if (entityType === UMB_DOCUMENT_ENTITY_TYPE) {
      this.rootKind = "content";
    }
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    if (!this.#unique) {
      this._response = undefined;
      return;
    }

    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      this._error = true;
      return;
    }

    const generation = ++this.#loadGeneration;
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;

    try {
      const response = await fetchDependencyImpact(
        async () => auth.getOpenApiConfiguration(),
        {
          rootKey: this.#unique,
          rootKind: this.rootKind,
          direction: this._direction,
          depth: this._depth,
          skip: this._skip,
          take: PAGE_SIZE,
          culture: this._cultureFilter || undefined,
          health: this._healthFilter || undefined,
          signal: this.#abort.signal,
        },
      );
      if (generation !== this.#loadGeneration) {
        return;
      }
      this._response = response;
    } catch (error) {
      if (generation !== this.#loadGeneration || (error as Error)?.name === "AbortError") {
        return;
      }
      this._error = true;
      this._response = undefined;
    } finally {
      if (generation === this.#loadGeneration) {
        this._loading = false;
      }
    }
  }

  #reloadFromStart(): void {
    this._skip = 0;
    void this.#load();
  }

  #previous(): void {
    this._skip = Math.max(0, this._skip - PAGE_SIZE);
    void this.#load();
  }

  #next(): void {
    if (!this._response) {
      return;
    }
    if (this._skip + PAGE_SIZE >= this._response.visibleTotal) {
      return;
    }
    this._skip += PAGE_SIZE;
    void this.#load();
  }

  #openItem(kind: ImpactSourceKind, key: string | null | undefined, canNavigate: boolean): void {
    if (!canNavigate || !key) {
      return;
    }

    const path =
      kind === "media"
        ? UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: key })
        : UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: key });

    history.pushState(null, "", path);
  }

  #riskLabel(risk: ImpactRisk): string {
    switch (risk) {
      case "low":
        return this.localize.term("contentGuard_impact_riskLow");
      case "medium":
        return this.localize.term("contentGuard_impact_riskMedium");
      case "high":
        return this.localize.term("contentGuard_impact_riskHigh");
      default:
        return this.localize.term("contentGuard_impact_riskIndeterminate");
    }
  }

  #riskColor(risk: ImpactRisk): "positive" | "warning" | "danger" | "default" {
    switch (risk) {
      case "low":
        return "positive";
      case "medium":
        return "warning";
      case "high":
        return "danger";
      default:
        return "default";
    }
  }

  #healthLabel(health: ImpactRelationshipHealth): string {
    switch (health) {
      case "healthy":
        return this.localize.term("contentGuard_impact_healthHealthy");
      case "missing":
        return this.localize.term("contentGuard_impact_healthMissing");
      case "trashed":
        return this.localize.term("contentGuard_impact_healthTrashed");
      case "unpublished":
        return this.localize.term("contentGuard_impact_healthUnpublished");
      case "cultureInvalid":
        return this.localize.term("contentGuard_impact_healthCultureInvalid");
      case "unresolvable":
        return this.localize.term("contentGuard_impact_healthUnresolvable");
      default:
        return this.localize.term("contentGuard_impact_healthIndeterminate");
    }
  }

  #indexWarning(response: DependencyImpactResponseDto): string | null {
    switch (response.indexStatus) {
      case "rebuilding":
        return this.localize.term("contentGuard_impact_indexRebuilding");
      case "unhealthy":
        return this.localize.term("contentGuard_impact_indexUnhealthy");
      case "unavailable":
        return this.localize.term("contentGuard_impact_indexUnavailable");
      default:
        return response.status === "indeterminate"
          ? this.localize.term("contentGuard_impact_emptyIndeterminate")
          : null;
    }
  }

  override render() {
    return html`
      <div class="root">
        <h2>${this.localize.term("contentGuard_impact_title")}</h2>
        <p class="intro">${this.localize.term("contentGuard_impact_intro")}</p>
        ${this.#renderFilters()}
        ${this.#renderBody()}
      </div>
    `;
  }

  #renderFilters() {
    return html`
      <div class="filters">
        <label>
          ${this.localize.term("contentGuard_impact_filterDirection")}
          <select
            .value=${this._direction}
            @change=${(e: Event) => {
              this._direction = (e.target as HTMLSelectElement).value as ImpactDirection;
              this.#reloadFromStart();
            }}
          >
            <option value="both">${this.localize.term("contentGuard_impact_filterAll")}</option>
            <option value="inbound">${this.localize.term("contentGuard_impact_inbound")}</option>
            <option value="outbound">${this.localize.term("contentGuard_impact_outbound")}</option>
          </select>
        </label>
        <label>
          ${this.localize.term("contentGuard_impact_filterDepth")}
          <select
            .value=${String(this._depth)}
            @change=${(e: Event) => {
              this._depth = Number((e.target as HTMLSelectElement).value);
              this.#reloadFromStart();
            }}
          >
            <option value="1">${this.localize.term("contentGuard_impact_depthDirect")}</option>
            <option value="2">${this.localize.term("contentGuard_impact_depthIndirect")}</option>
          </select>
        </label>
        <label>
          ${this.localize.term("contentGuard_impact_filterHealth")}
          <select
            .value=${this._healthFilter}
            @change=${(e: Event) => {
              this._healthFilter = (e.target as HTMLSelectElement).value;
              this.#reloadFromStart();
            }}
          >
            <option value="">${this.localize.term("contentGuard_impact_filterAll")}</option>
            <option value="Healthy">${this.localize.term("contentGuard_impact_healthHealthy")}</option>
            <option value="Missing">${this.localize.term("contentGuard_impact_healthMissing")}</option>
            <option value="Trashed">${this.localize.term("contentGuard_impact_healthTrashed")}</option>
            <option value="Unpublished">${this.localize.term("contentGuard_impact_healthUnpublished")}</option>
            <option value="CultureInvalid">${this.localize.term("contentGuard_impact_healthCultureInvalid")}</option>
            <option value="Unresolvable">${this.localize.term("contentGuard_impact_healthUnresolvable")}</option>
            <option value="Indeterminate">${this.localize.term("contentGuard_impact_healthIndeterminate")}</option>
          </select>
        </label>
        <label>
          ${this.localize.term("contentGuard_impact_filterCulture")}
          <input
            type="text"
            .value=${this._cultureFilter}
            placeholder=${this.localize.term("contentGuard_impact_filterAll")}
            @change=${(e: Event) => {
              this._cultureFilter = (e.target as HTMLInputElement).value.trim();
              this.#reloadFromStart();
            }}
          />
        </label>
      </div>
    `;
  }

  #renderBody() {
    if (this._loading && !this._response) {
      return html`<p>${this.localize.term("contentGuard_impact_loading")}</p>`;
    }

    if (this._error) {
      return html`<uui-box>
        <p>${this.localize.term("contentGuard_impact_error")}</p>
      </uui-box>`;
    }

    if (!this._response) {
      return nothing;
    }

    const warning = this.#indexWarning(this._response);
    return html`
      ${warning
        ? html`<uui-box class="warning"><p>${warning}</p></uui-box>`
        : nothing}
      ${this._response.summary.isTruncated || this._response.isTruncated
        ? html`<uui-box class="warning">
            <p>${this.localize.term("contentGuard_impact_truncated")}</p>
          </uui-box>`
        : nothing}
      ${this._response.summary.hasRestrictedImpact
        ? html`<uui-box class="warning">
            <p>${this.localize.term("contentGuard_impact_restricted")}</p>
          </uui-box>`
        : nothing}
      ${this.#renderSummary(this._response)}
      ${this._response.visibleTotal === 0
        ? this.#renderEmpty(this._response)
        : html`
            <div class="list">
              ${this._response.items.map((item) => this.#renderItem(item))}
            </div>
            ${this.#renderPagination(this._response)}
          `}
    `;
  }

  #renderSummary(response: DependencyImpactResponseDto) {
    const summary = response.summary;
    return html`
      <uui-box>
        <div class="summary-header">
          <uui-tag .color=${this.#riskColor(response.risk)}
            >${this.#riskLabel(response.risk)}</uui-tag
          >
          <strong>${this.localize.term("contentGuard_impact_dependencies")}</strong>
        </div>
        <div class="meta">
          <span
            >${this.localize.term("contentGuard_impact_directInbound")}:
            ${summary.directInboundCount}</span
          >
          <span
            >${this.localize.term("contentGuard_impact_directOutbound")}:
            ${summary.directOutboundCount}</span
          >
          <span
            >${this.localize.term("contentGuard_impact_unhealthy")}:
            ${summary.unhealthyRelationshipCount}</span
          >
          ${summary.culturesAffected.length
            ? html`<span
                >${this.localize.term("contentGuard_impact_culturesAffected")}:
                ${summary.culturesAffected.join(", ")}</span
              >`
            : nothing}
        </div>
      </uui-box>
    `;
  }

  #renderEmpty(response: DependencyImpactResponseDto) {
    if (response.status === "indeterminate") {
      return html`<uui-box>
        <p><strong>${this.localize.term("contentGuard_impact_emptyIndeterminate")}</strong></p>
      </uui-box>`;
    }

    if (response.summary.hasRestrictedImpact) {
      return html`<uui-box>
        <p><strong>${this.localize.term("contentGuard_impact_emptyRestricted")}</strong></p>
      </uui-box>`;
    }

    if (this._healthFilter || this._cultureFilter || this._direction !== "both") {
      return html`<uui-box>
        <p><strong>${this.localize.term("contentGuard_impact_emptyFiltered")}</strong></p>
      </uui-box>`;
    }

    return html`<uui-box>
      <p><strong>${this.localize.term("contentGuard_impact_emptyTitle")}</strong></p>
      <p>${this.localize.term("contentGuard_impact_emptyDetail")}</p>
    </uui-box>`;
  }

  #renderItem(item: DependencyImpactItemDto) {
    const isInbound = item.direction === "inbound";
    const displayName = isInbound
      ? item.sourceName || this.localize.term("contentGuard_impact_restrictedItem")
      : item.isRestricted
        ? this.localize.term("contentGuard_impact_restrictedItem")
        : item.targetName || this.localize.term("contentGuard_impact_restrictedItem");
    const navigateKind = isInbound ? item.sourceKind : item.targetKind;
    const navigateKey = isInbound ? item.sourceKey : item.targetKey;
    const canNavigate = isInbound ? item.canNavigateSource : item.canNavigateTarget;
    const propertyLabel = item.propertyName
      ? `${item.propertyName} (${item.propertyAlias})`
      : item.propertyAlias;

    return html`
      <uui-box class="item">
        <div class="item-header">
          <uui-tag
            >${isInbound
              ? this.localize.term("contentGuard_impact_inbound")
              : this.localize.term("contentGuard_impact_outbound")}</uui-tag
          >
          <uui-tag
            >${item.depth === 1
              ? this.localize.term("contentGuard_impact_direct")
              : this.localize.term("contentGuard_impact_indirect")}</uui-tag
          >
          <uui-tag .color=${item.health === "healthy" ? "positive" : "warning"}
            >${this.#healthLabel(item.health)}</uui-tag
          >
          <strong class="name">${displayName}</strong>
          ${canNavigate
            ? html`<uui-button
                look="secondary"
                label=${this.localize.term("contentGuard_impact_open")}
                @click=${() => this.#openItem(navigateKind, navigateKey, canNavigate)}
                >${this.localize.term("contentGuard_impact_open")}</uui-button
              >`
            : nothing}
        </div>
        <div class="meta">
          <span
            >${this.localize.term("contentGuard_impact_dependencyType")}:
            ${item.dependencyType}</span
          >
          ${propertyLabel
            ? html`<span
                >${this.localize.term("contentGuard_impact_property")}:
                ${propertyLabel}</span
              >`
            : nothing}
          ${item.culture
            ? html`<span
                >${this.localize.term("contentGuard_impact_culture")}:
                ${item.culture}</span
              >`
            : nothing}
          ${item.effectiveCulture
            ? html`<span
                >${this.localize.term("contentGuard_impact_effectiveCulture")}:
                ${item.effectiveCulture}</span
              >`
            : nothing}
        </div>
        ${item.dependencyPathDisplay || item.dependencyPath
          ? html`<p class="path">${item.dependencyPathDisplay || item.dependencyPath}</p>`
          : nothing}
      </uui-box>
    `;
  }

  #renderPagination(response: DependencyImpactResponseDto) {
    if (response.visibleTotal <= PAGE_SIZE) {
      return nothing;
    }

    const from = response.skip + 1;
    const to = Math.min(response.skip + response.items.length, response.visibleTotal);
    return html`
      <div class="pagination">
        <uui-button
          look="secondary"
          ?disabled=${response.skip === 0 || this._loading}
          @click=${() => this.#previous()}
          >${this.localize.term("contentGuard_impact_previous")}</uui-button
        >
        <span
          >${this.localize.term(
            "contentGuard_impact_pageStatus",
            from,
            to,
            response.visibleTotal,
          )}</span
        >
        <uui-button
          look="secondary"
          ?disabled=${response.skip + PAGE_SIZE >= response.visibleTotal || this._loading}
          @click=${() => this.#next()}
          >${this.localize.term("contentGuard_impact_next")}</uui-button
        >
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }

    .root {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
    }

    h2 {
      margin: 0;
    }

    .intro {
      margin: 0;
      color: var(--uui-color-text-alt);
    }

    .warning {
      border-left: 3px solid var(--uui-color-warning);
    }

    .filters {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
    }

    .filters label {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
    }

    .summary-header {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      margin-bottom: var(--uui-size-space-2);
    }

    .list {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .item-header {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
      margin-bottom: var(--uui-size-space-2);
    }

    .name {
      flex: 1;
    }

    .meta {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .path {
      margin: var(--uui-size-space-2) 0 0;
    }

    .pagination {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
    }
  `;
}

export default ContentGuardImpactElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-impact": ContentGuardImpactElement;
  }
}
