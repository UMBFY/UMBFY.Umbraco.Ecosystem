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
  ImpactRiskReason,
  ImpactSourceKind,
} from "../api/impact.api.js";
import { fetchDependencyImpact } from "../api/impact.api.js";
import { contentGuardRealtimeClient } from "../services/content-guard-realtime.client.js";
import { resolveEditorDisplayName } from "../ui/display-name.js";
import { resolveReferenceLabel } from "../ui/path-display.js";
import "../ui/umbfy-package-header.element.js";
import "../ui/umbfy-feature-shell.element.js";
import "../ui/umbfy-filter-bar.element.js";
import "../ui/umbfy-filter-select.element.js";
import "../ui/umbfy-status-badge.element.js";
import "../ui/umbfy-health-metric.element.js";
import "../ui/umbfy-empty-state.element.js";
import "../ui/umbfy-relationship-row.element.js";
import "../ui/umbfy-status-alert.element.js";
import "../ui/umbfy-list-pager.element.js";
import type { UmbfyListPagerChange } from "../ui/umbfy-list-pager.element.js";
import { UMBFY_DEFAULT_PAGE_SIZE, resolvePaging, type UmbfyPageSize } from "@umbfy/umbraco-shared-backoffice";
import { isLicenceDenied, type ContentGuardLicenceDenied } from "../api/licence-denied.js";

const DEFAULT_DIRECTION: ImpactDirection = "both";
const DEFAULT_DEPTH = 1;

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
  private _take: UmbfyPageSize = UMBFY_DEFAULT_PAGE_SIZE;

  @state()
  private _licenceDenied?: ContentGuardLicenceDenied;

  @state()
  private _direction: ImpactDirection = DEFAULT_DIRECTION;

  @state()
  private _depth = DEFAULT_DEPTH;

  @state()
  private _healthFilter = "";

  @state()
  private _cultureFilter = "";

  #unique?: string;
  #abort?: AbortController;
  #loadGeneration = 0;
  #unsubInvalidation?: () => void;

  constructor() {
    super();

    this.#unsubInvalidation = contentGuardRealtimeClient.onInvalidationDebounced(() => {
      if (!this.#unique) {
        return;
      }
      void this.#load({ background: true });
    });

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
    this.#unsubInvalidation?.();
    this.#unsubInvalidation = undefined;
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(options?: { background?: boolean }): Promise<void> {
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
    if (!options?.background) {
      this._loading = true;
    }
    this._error = false;
    let reloadClamped = false;

    try {
      const response = await fetchDependencyImpact(
        async () => auth.getOpenApiConfiguration(),
        {
          rootKey: this.#unique,
          rootKind: this.rootKind,
          direction: this._direction,
          depth: this._depth,
          skip: this._skip,
          take: this._take,
          culture: this._cultureFilter || undefined,
          health: this._healthFilter || undefined,
          signal: this.#abort.signal,
        },
      );
      if (generation !== this.#loadGeneration) {
        return;
      }
      this._response = response;

      // Depth/filter changes can shrink the total under the page in view; land
      // the editor on the last page that exists rather than on an empty one.
      const clamped = resolvePaging({
        skip: this._skip,
        take: this._take,
        total: response.visibleTotal,
        itemsOnPage: response.items.length,
      });
      if (clamped.skip !== this._skip) {
        this._skip = clamped.skip;
        reloadClamped = true;
      }
    } catch (error) {
      if (generation !== this.#loadGeneration || (error as Error)?.name === "AbortError") {
        return;
      }

      // A licensing refusal is not a fault: show what it needs, not "unable to load".
      if (isLicenceDenied(error)) {
        this._licenceDenied = error.licence;
        this._response = undefined;
        return;
      }

      this._error = true;
      this._response = undefined;
    } finally {
      if (generation === this.#loadGeneration) {
        this._loading = reloadClamped;
      }
    }

    if (reloadClamped && generation === this.#loadGeneration) {
      await this.#load();
    }
  }

  #reloadFromStart(): void {
    this._skip = 0;
    void this.#load();
  }

  #resetFilters(): void {
    this._direction = DEFAULT_DIRECTION;
    this._depth = DEFAULT_DEPTH;
    this._healthFilter = "";
    this._cultureFilter = "";
    this.#reloadFromStart();
  }

  #onPageChange(event: CustomEvent<UmbfyListPagerChange>): void {
    const { skip, take } = event.detail;
    this._skip = skip;
    this._take = take;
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

  #riskReasonLabel(reason: ImpactRiskReason | undefined): string {
    switch (reason) {
      case "lowNoSignificantInbound":
        return this.localize.term("contentGuard_impact_riskReasonLow");
      case "mediumReferencedByContent":
        return this.localize.term("contentGuard_impact_riskReasonMediumReferenced");
      case "mediumRestrictedImpact":
        return this.localize.term("contentGuard_impact_riskReasonMediumRestricted");
      case "mediumMultipleCultures":
        return this.localize.term("contentGuard_impact_riskReasonMediumCultures");
      case "highReferencedByPublishedContent":
        return this.localize.term("contentGuard_impact_riskReasonHighPublished");
      case "highUnhealthyRelationships":
        return this.localize.term("contentGuard_impact_riskReasonHighUnhealthy");
      case "highRestrictedPublishedInbound":
        return this.localize.term("contentGuard_impact_riskReasonHighRestricted");
      case "indeterminateTruncated":
        return this.localize.term("contentGuard_impact_riskReasonIndeterminateTruncated");
      case "indeterminateIndex":
      default:
        return this.localize.term("contentGuard_impact_riskReasonIndeterminateIndex");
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

  #filtersAreDefault(): boolean {
    return (
      this._direction === DEFAULT_DIRECTION &&
      this._depth === DEFAULT_DEPTH &&
      !this._healthFilter &&
      !this._cultureFilter
    );
  }

  override render() {
    return html`
      <umbfy-feature-shell>
        <umbfy-package-header
          mode="page"
          .title=${this.localize.term("contentGuard_brand_packageName")}
          .feature=${this.localize.term("contentGuard_impact_title")}
          .subtitle=${this.localize.term("contentGuard_impact_intro")}
        ></umbfy-package-header>
        ${!this._response ? this.#renderFilters() : nothing}
        ${this.#renderBody()}
      </umbfy-feature-shell>
    `;
  }

  #renderFilters() {
    const cultureOptions = this.#cultureOptions();
    return html`
      <umbfy-filter-bar>
        <umbfy-filter-select
          label=${this.localize.term("contentGuard_impact_filterDirection")}
          .value=${this._direction}
          .options=${[
            { value: "both", label: this.localize.term("contentGuard_impact_filterAll") },
            { value: "inbound", label: this.localize.term("contentGuard_impact_inbound") },
            { value: "outbound", label: this.localize.term("contentGuard_impact_outbound") },
          ]}
          @umbfy-change=${(e: CustomEvent<{ value: string }>) => {
            this._direction = e.detail.value as ImpactDirection;
            this.#reloadFromStart();
          }}
        ></umbfy-filter-select>
        <umbfy-filter-select
          label=${this.localize.term("contentGuard_impact_filterDepth")}
          .value=${String(this._depth)}
          .options=${[
            { value: "1", label: this.localize.term("contentGuard_impact_depthDirect") },
            { value: "2", label: this.localize.term("contentGuard_impact_depthIndirect") },
          ]}
          @umbfy-change=${(e: CustomEvent<{ value: string }>) => {
            this._depth = Number(e.detail.value);
            this.#reloadFromStart();
          }}
        ></umbfy-filter-select>
        <umbfy-filter-select
          label=${this.localize.term("contentGuard_impact_filterHealth")}
          .value=${this._healthFilter}
          .options=${[
            { value: "", label: this.localize.term("contentGuard_impact_filterAll") },
            { value: "Healthy", label: this.localize.term("contentGuard_impact_healthHealthy") },
            { value: "Missing", label: this.localize.term("contentGuard_impact_healthMissing") },
            { value: "Trashed", label: this.localize.term("contentGuard_impact_healthTrashed") },
            {
              value: "Unpublished",
              label: this.localize.term("contentGuard_impact_healthUnpublished"),
            },
            {
              value: "CultureInvalid",
              label: this.localize.term("contentGuard_impact_healthCultureInvalid"),
            },
            {
              value: "Unresolvable",
              label: this.localize.term("contentGuard_impact_healthUnresolvable"),
            },
            {
              value: "Indeterminate",
              label: this.localize.term("contentGuard_impact_healthIndeterminate"),
            },
          ]}
          @umbfy-change=${(e: CustomEvent<{ value: string }>) => {
            this._healthFilter = e.detail.value;
            this.#reloadFromStart();
          }}
        ></umbfy-filter-select>
        ${cultureOptions.length > 1
          ? html`<umbfy-filter-select
              label=${this.localize.term("contentGuard_impact_filterCulture")}
              .value=${this._cultureFilter}
              .options=${cultureOptions}
              @umbfy-change=${(e: CustomEvent<{ value: string }>) => {
                this._cultureFilter = e.detail.value;
                this.#reloadFromStart();
              }}
            ></umbfy-filter-select>`
          : html`<label class="culture-field">
              <span>${this.localize.term("contentGuard_impact_filterCulture")}</span>
              <uui-input
                label=${this.localize.term("contentGuard_impact_filterCulture")}
                .value=${this._cultureFilter}
                placeholder=${this.localize.term("contentGuard_impact_filterAll")}
                @change=${(e: Event) => {
                  this._cultureFilter = (e.target as HTMLInputElement).value.trim();
                  this.#reloadFromStart();
                }}
              ></uui-input>
            </label>`}
        <uui-button
          look="secondary"
          label=${this.localize.term("contentGuard_impact_resetFilters")}
          ?disabled=${this.#filtersAreDefault() || this._loading}
          @click=${() => this.#resetFilters()}
          >${this.localize.term("contentGuard_impact_resetFilters")}</uui-button
        >
      </umbfy-filter-bar>
    `;
  }

  #cultureOptions() {
    const cultures = this._response?.summary.culturesAffected ?? [];
    if (!cultures.length) {
      return [];
    }
    return [
      { value: "", label: this.localize.term("contentGuard_impact_filterAll") },
      ...cultures.map((culture) => ({ value: culture, label: culture })),
    ];
  }

  #renderBody() {
    if (this._loading && !this._response) {
      return html`<uui-loader-bar></uui-loader-bar>
        <p>${this.localize.term("contentGuard_impact_loading")}</p>`;
    }

    if (this._licenceDenied) {
      return html`<umbfy-status-alert
        tone="default"
        .title=${this._licenceDenied.title ?? this.localize.term("contentGuard_licence_requiredTitle")}
        .message=${this._licenceDenied.detail ?? this.localize.term("contentGuard_licence_requiredDetail")}
      >
        ${this._licenceDenied.manageSubscriptionUrl
          ? html`<uui-button
              slot="actions"
              look="primary"
              href=${this._licenceDenied.manageSubscriptionUrl}
              target="_blank"
              rel="noopener"
              label=${this.localize.term("contentGuard_licence_manage")}
            ></uui-button>`
          : nothing}
      </umbfy-status-alert>`;
    }

    if (this._error) {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_impact_error")}
      ></umbfy-empty-state>`;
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
      ${this.#renderFilters()}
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
      <section class="summary" aria-label=${this.localize.term("contentGuard_impact_summary")}>
        <h3 class="section-title">
          ${this.localize.term("contentGuard_impact_summary")}
        </h3>
        <div class="summary-header">
          <umbfy-status-badge
            .label=${this.#riskLabel(response.risk)}
            .color=${this.#riskColor(response.risk)}
          ></umbfy-status-badge>
          <span class="risk-reason"
            >${this.#riskReasonLabel(response.riskReason ?? summary.riskReason)}</span
          >
        </div>
        <div class="metric-grid">
          <umbfy-health-metric
            .label=${this.localize.term("contentGuard_impact_directInbound")}
            .value=${summary.directInboundCount}
            .tone=${summary.directInboundCount > 0 ? "default" : "muted"}
          ></umbfy-health-metric>
          <umbfy-health-metric
            .label=${this.localize.term("contentGuard_impact_directOutbound")}
            .value=${summary.directOutboundCount}
            .tone=${summary.directOutboundCount > 0 ? "default" : "muted"}
          ></umbfy-health-metric>
          <umbfy-health-metric
            .label=${this.localize.term("contentGuard_impact_unhealthy")}
            .value=${summary.unhealthyRelationshipCount}
            .tone=${summary.unhealthyRelationshipCount > 0 ? "danger" : "muted"}
          ></umbfy-health-metric>
        </div>
        ${summary.culturesAffected.length ||
        summary.hasRestrictedImpact ||
        response.indexStatus !== "healthy"
          ? html`<div class="summary-notes">
              ${summary.culturesAffected.length
                ? html`<span
                    >${this.localize.term("contentGuard_impact_culturesAffected")}:
                    ${summary.culturesAffected.join(", ")}</span
                  >`
                : nothing}
              ${summary.hasRestrictedImpact
                ? html`<span>${this.localize.term("contentGuard_impact_restricted")}</span>`
                : nothing}
              ${response.indexStatus !== "healthy"
                ? html`<span>${this.#indexWarning(response)}</span>`
                : nothing}
            </div>`
          : nothing}
      </section>
    `;
  }

  #renderEmpty(response: DependencyImpactResponseDto) {
    if (response.status === "indeterminate") {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_impact_emptyIndeterminate")}
      ></umbfy-empty-state>`;
    }

    if (response.summary.hasRestrictedImpact) {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_impact_emptyRestricted")}
      ></umbfy-empty-state>`;
    }

    if (!this.#filtersAreDefault()) {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_impact_emptyFiltered")}
      ></umbfy-empty-state>`;
    }

    return html`<umbfy-empty-state
      .title=${this.localize.term("contentGuard_impact_emptyTitle")}
      .detail=${this.localize.term("contentGuard_impact_emptyDetail")}
    ></umbfy-empty-state>`;
  }

  #renderItem(item: DependencyImpactItemDto) {
    const isInbound = item.direction === "inbound";
    const displayName = resolveEditorDisplayName(
      [
        isInbound ? item.sourceName : item.isRestricted ? null : item.targetName,
        this.localize.term("contentGuard_impact_restrictedItem"),
      ],
      this.localize.term("contentGuard_displayName_thisItem"),
    );
    const navigateKind = isInbound ? item.sourceKind : item.targetKind;
    const navigateKey = isInbound ? item.sourceKey : item.targetKey;
    const canNavigate = isInbound ? item.canNavigateSource : item.canNavigateTarget;
    const propertyLabel = item.propertyName
      ? `${item.propertyName} (${item.propertyAlias})`
      : item.propertyAlias;

    const reference = resolveReferenceLabel(item.dependencyPathDisplay);
    const meta = [
      {
        label: this.localize.term("contentGuard_impact_dependencyType"),
        value: item.dependencyType,
      },
    ];
    if (propertyLabel) {
      meta.push({
        label: this.localize.term("contentGuard_impact_property"),
        value: propertyLabel,
      });
    }
    if (reference) {
      meta.push({
        label: this.localize.term("contentGuard_impact_reference"),
        value: reference,
      });
    }
    if (item.culture) {
      meta.push({
        label: this.localize.term("contentGuard_impact_culture"),
        value: item.culture,
      });
    }
    if (item.effectiveCulture) {
      meta.push({
        label: this.localize.term("contentGuard_impact_effectiveCulture"),
        value: item.effectiveCulture,
      });
    }

    return html`
      <umbfy-relationship-row
        .name=${displayName}
        .path=${""}
        .openLabel=${this.localize.term("contentGuard_impact_open")}
        .canOpen=${canNavigate}
        .badges=${[
          {
            label: isInbound
              ? this.localize.term("contentGuard_impact_inbound")
              : this.localize.term("contentGuard_impact_outbound"),
          },
          {
            label:
              item.depth === 1
                ? this.localize.term("contentGuard_impact_direct")
                : this.localize.term("contentGuard_impact_indirect"),
          },
          {
            label: this.#healthLabel(item.health),
            color: item.health === "healthy" ? "positive" : "warning",
          },
        ]}
        .meta=${meta}
        @umbfy-open=${() => this.#openItem(navigateKind, navigateKey, canNavigate)}
      ></umbfy-relationship-row>
    `;
  }

  #renderPagination(response: DependencyImpactResponseDto) {
    return html`
      <umbfy-list-pager
        .skip=${response.skip}
        .take=${this._take}
        .total=${response.visibleTotal}
        .itemsOnPage=${response.items.length}
        ?disabled=${this._loading}
        @umbfy-page-change=${this.#onPageChange}
      ></umbfy-list-pager>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      min-height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    h2 {
      margin: 0;
    }

    .intro,
    .root-name {
      margin: 0;
      color: var(--uui-color-text-alt);
    }

    .warning {
      border-left: 3px solid var(--uui-color-warning);
    }

    .culture-field {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      min-width: 10rem;
    }

    .summary {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .section-title {
      margin: 0;
      font-size: var(--uui-type-h5-size, 1.1rem);
      font-weight: 600;
      color: var(--uui-color-text);
    }

    .summary-header {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
    }

    .risk-reason {
      color: var(--uui-color-text-alt);
    }

    .metric-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
      gap: var(--uui-size-space-3);
    }

    .summary-notes {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .list {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .pagination {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
    }
  `;
}

export default ContentGuardImpactElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-impact": ContentGuardImpactElement;
  }
}
