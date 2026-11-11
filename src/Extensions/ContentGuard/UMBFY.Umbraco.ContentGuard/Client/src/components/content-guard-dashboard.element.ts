import {
  css,
  html,
  nothing,
  customElement,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/document";
import { UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/media";
import type {
  ContentHealthIndexStatus,
  ContentHealthItemDto,
  ContentHealthResponseDto,
} from "../api/content-health.api.js";
import { fetchContentHealth } from "../api/content-health.api.js";
import { requestContentGuardIndexRebuild } from "../api/content-guard-index.api.js";
import { contentGuardRealtimeClient } from "../services/content-guard-realtime.client.js";
import { resolveReferenceLabel } from "../ui/path-display.js";
import { findingBadgeColor, findingLabelKey } from "../ui/finding-labels.js";
import { peekContentGuardNotification } from "../ui/content-guard-notification.js";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import type { UmbNotificationColor } from "@umbraco-cms/backoffice/notification";
import type { ContentGuardNotificationPeek } from "../ui/content-guard-notification.js";
import "../ui/umbfy-package-header.element.js";
import "../ui/umbfy-feature-shell.element.js";
import "../ui/umbfy-status-alert.element.js";
import "../ui/umbfy-summary-card.element.js";
import "../ui/umbfy-status-badge.element.js";
import "../ui/umbfy-health-metric.element.js";
import "../ui/umbfy-filter-bar.element.js";
import "../ui/umbfy-filter-select.element.js";
import "../ui/umbfy-empty-state.element.js";
import "../ui/umbfy-relationship-row.element.js";
import "../ui/umbfy-list-pager.element.js";
import type { UmbfyListPagerChange } from "../ui/umbfy-list-pager.element.js";
import { UMBFY_DEFAULT_PAGE_SIZE, resolvePaging, type UmbfyPageSize } from "@umbfy/umbraco-shared-backoffice";
import { isLicenceDenied, type ContentGuardLicenceDenied } from "../api/licence-denied.js";

@customElement("umbfy-content-guard-dashboard")
export class ContentGuardDashboardElement extends UmbLitElement {
  @state()
  private _loading = false;

  @state()
  private _error = false;

  @state()
  private _licenceDenied?: ContentGuardLicenceDenied;

  @state()
  private _response?: ContentHealthResponseDto;

  @state()
  private _skip = 0;

  @state()
  private _take: UmbfyPageSize = UMBFY_DEFAULT_PAGE_SIZE;

  @state()
  private _findingCode = "";

  @state()
  private _sourceKind = "";

  @state()
  private _culture = "";

  @state()
  private _rebuildBusy = false;

  @state()
  private _confirmRebuild = false;

  #abort?: AbortController;
  #unsubInvalidation?: () => void;
  #loadGeneration = 0;
  #notification?: ContentGuardNotificationPeek;
  #previousIndexStatus?: ContentHealthIndexStatus;
  #lifecycleToastForStatus?: ContentHealthIndexStatus;

  override connectedCallback(): void {
    super.connectedCallback();
    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notifications) => {
      this.#notification = notifications as ContentGuardNotificationPeek | undefined;
    });
    this.#unsubInvalidation ??= contentGuardRealtimeClient.onInvalidationDebounced(() => {
      void this.#load({ background: true });
    });
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#unsubInvalidation?.();
    this.#unsubInvalidation = undefined;
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(options?: { background?: boolean }): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    const generation = ++this.#loadGeneration;
    if (!options?.background) {
      this._loading = true;
    }
    this._error = false;
    this._licenceDenied = undefined;
    let reloadClamped = false;

    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }

      const response = await fetchContentHealth(async () => auth.getOpenApiConfiguration(), {
        skip: this._skip,
        take: this._take,
        findingCode: this._findingCode || undefined,
        sourceKind: this._sourceKind || undefined,
        culture: this._culture || undefined,
        signal: this.#abort.signal,
      });
      if (generation !== this.#loadGeneration) {
        return;
      }
      const previous = this.#previousIndexStatus ?? this._response?.indexStatus;
      this._response = response;
      this.#previousIndexStatus = response.indexStatus;
      if (response.indexStatus !== "rebuilding") {
        this._rebuildBusy = false;
      }
      this.#notifyLifecycleTransition(previous, response.indexStatus);

      // Filters and rebuilds can shrink the total under the page in view; land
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
      if ((error as Error)?.name === "AbortError") {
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
      this._loading = reloadClamped;
    }

    if (reloadClamped) {
      await this.#load();
    }
  }

  #onFilterChange(): void {
    this._skip = 0;
    void this.#load();
  }

  #onPageChange(event: CustomEvent<UmbfyListPagerChange>): void {
    const { skip, take } = event.detail;
    this._skip = skip;
    this._take = take;
    void this.#load();
  }

  #filtersAreDefault(): boolean {
    return !this._findingCode && !this._sourceKind && !this._culture;
  }

  #resetFilters(): void {
    this._findingCode = "";
    this._sourceKind = "";
    this._culture = "";
    this._skip = 0;
    void this.#load();
  }

  #openEntity(kind: "content" | "media", key: string): void {
    const path =
      kind === "media"
        ? UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: key })
        : UMB_EDIT_DOCUMENT_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: key });
    history.pushState(null, "", path);
  }

  #findingLabel(code: string): string {
    const key = findingLabelKey(code);
    return key ? this.localize.term(key) : code;
  }

  #indexLabel(status: ContentHealthIndexStatus | undefined): string {
    switch (status) {
      case "healthy":
        return this.localize.term("contentGuard_health_indexHealthy");
      case "rebuilding":
        return this.localize.term("contentGuard_health_indexRebuilding");
      case "unhealthy":
        return this.localize.term("contentGuard_health_indexUnhealthy");
      case "unavailable":
        return this.localize.term("contentGuard_health_indexUnavailable");
      default:
        return "";
    }
  }

  #indexBadgeColor(
    status: ContentHealthIndexStatus | undefined,
  ): "positive" | "warning" | "danger" | "default" {
    switch (status) {
      case "healthy":
        return "positive";
      case "rebuilding":
        return "warning";
      case "unhealthy":
      case "unavailable":
        return "danger";
      default:
        return "default";
    }
  }

  #targetStateLabel(state: string | null | undefined): string {
    switch (state) {
      case "Published":
        return this.localize.term("contentGuard_whereUsed_statePublished");
      case "Draft":
        return this.localize.term("contentGuard_whereUsed_stateDraft");
      case "Trashed":
        return this.localize.term("contentGuard_whereUsed_stateTrashed");
      case "Missing":
        return this.localize.term("contentGuard_whereUsed_stateMissing");
      default:
        return state ?? "";
    }
  }

  override render() {
    return html`
      <umbfy-feature-shell>
        <umbfy-package-header
          mode="page"
          .title=${this.localize.term("contentGuard_brand_packageName")}
          .feature=${this.localize.term("contentGuard_health_title")}
          .subtitle=${this.localize.term("contentGuard_health_intro")}
        ></umbfy-package-header>
        ${this.#renderBody()}
      </umbfy-feature-shell>
    `;
  }

  #renderBody() {
    if (this._loading && !this._response) {
      return html`<uui-loader-bar></uui-loader-bar>
        <p>${this.localize.term("contentGuard_health_loading")}</p>`;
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
        .title=${this.localize.term("contentGuard_health_error")}
      ></umbfy-empty-state>`;
    }

    if (!this._response) {
      return nothing;
    }

    const response = this._response;
    return html`
      ${this.#renderLicenseAlert(response)}
      ${this.#renderAlert(response)}
      ${this.#renderIndexCard(response)}
      ${this.#renderSummary(response)}
      ${this.#renderFilters()}
      ${response.items.length === 0
        ? this.#renderEmpty(response)
        : html`
            <section class="findings" aria-label=${this.localize.term("contentGuard_health_findingsTitle")}>
              <h3 class="section-title">
                ${this.localize.term("contentGuard_health_findingsTitle")}
              </h3>
              <div class="list">
                ${response.items.map((item) => this.#renderItem(item))}
              </div>
              ${this.#renderPagination(response)}
            </section>
          `}
      ${this.#renderHelp()}
      ${this.#renderRebuildConfirm()}
    `;
  }

  #renderLicenseAlert(response: ContentHealthResponseDto) {
    const license = response.license;
    if (!license || license.isUsable) {
      return nothing;
    }

    const state = license.state || "Unlicensed";
    const reason =
      license.reason ||
      "Content Guard premium features require an active license.";
    const manage = license.manageSubscriptionUrl
      ? html`<p class="license-manage">
          <a href=${license.manageSubscriptionUrl} target="_blank" rel="noopener noreferrer"
            >Manage subscription</a
          >
        </p>`
      : nothing;

    return html`<umbfy-status-alert
      tone="warning"
      .title=${`License: ${state}`}
      .message=${reason}
    ></umbfy-status-alert>
    ${manage}`;
  }

  #renderAlert(response: ContentHealthResponseDto) {
    const rebuilding = response.indexStatus === "rebuilding" || this._rebuildBusy;
    if (rebuilding) {
      return html`<umbfy-status-alert
        tone="warning"
        .title=${this.localize.term("contentGuard_health_alertRebuildingTitle")}
        .message=${this.localize.term("contentGuard_health_alertRebuildingDetail")}
      ></umbfy-status-alert>`;
    }

    if (response.indexStatus === "unhealthy" || response.indexStatus === "unavailable") {
      return html`<umbfy-status-alert
        tone="danger"
        .title=${this.localize.term("contentGuard_health_alertIndexFailedTitle")}
        .message=${this.localize.term("contentGuard_health_alertIndexFailedDetail")}
      ></umbfy-status-alert>`;
    }

    const status = response.status;
    const visible = response.summary.visibleIssueCount;

    if (status === "healthy") {
      return html`<umbfy-status-alert
        tone="positive"
        .title=${this.localize.term("contentGuard_health_alertHealthyTitle")}
        .message=${this.localize.term("contentGuard_health_alertHealthyDetail")}
      ></umbfy-status-alert>`;
    }

    if (status === "issuesFound") {
      return html`<umbfy-status-alert
        tone="warning"
        .title=${this.localize.term("contentGuard_health_alertIssuesTitle")}
        .message=${this.localize.term(
          "contentGuard_health_alertIssuesDetail",
          String(visible),
        )}
      ></umbfy-status-alert>`;
    }

    if (status === "restrictedOnly") {
      return html`<umbfy-status-alert
        tone="default"
        .title=${this.localize.term("contentGuard_health_alertRestrictedTitle")}
        .message=${this.localize.term("contentGuard_health_alertRestrictedDetail")}
      ></umbfy-status-alert>`;
    }

    return html`<umbfy-status-alert
      tone="danger"
      .title=${this.localize.term("contentGuard_health_alertIndeterminateTitle")}
      .message=${this.localize.term("contentGuard_health_alertIndeterminateDetail")}
    ></umbfy-status-alert>`;
  }

  #renderSummary(response: ContentHealthResponseDto) {
    // Healthy / indeterminate: avoid a wall of definitive zero metrics.
    if (response.status === "healthy" || response.status === "indeterminate") {
      return nothing;
    }

    if (
      response.status === "restrictedOnly" &&
      response.summary.visibleIssueCount === 0
    ) {
      return nothing;
    }

    const summary = response.summary;
    const cultureIssues =
      summary.targetCultureMissingCount +
      summary.targetCultureUnpublishedCount +
      summary.cultureFallbackUnavailableCount;

    const primary = [
      {
        label: this.localize.term("contentGuard_health_visibleCount"),
        value: summary.visibleIssueCount,
        tone: summary.visibleIssueCount > 0 ? ("warning" as const) : ("default" as const),
      },
      {
        label: this.localize.term("contentGuard_health_codeTrashed"),
        value: summary.trashedTargetCount,
        tone: summary.trashedTargetCount > 0 ? ("warning" as const) : ("muted" as const),
      },
      {
        label: this.localize.term("contentGuard_health_codeMissing"),
        value: summary.missingTargetCount,
        tone: summary.missingTargetCount > 0 ? ("danger" as const) : ("muted" as const),
      },
      {
        label: this.localize.term("contentGuard_health_codeUnpublished"),
        value: summary.unpublishedTargetCount,
        tone: summary.unpublishedTargetCount > 0 ? ("warning" as const) : ("muted" as const),
      },
    ];

    const secondary = [
      {
        label: this.localize.term("contentGuard_health_codeMedia"),
        value: summary.unavailableMediaCount,
        tone: summary.unavailableMediaCount > 0 ? ("danger" as const) : ("muted" as const),
      },
      {
        label: this.localize.term("contentGuard_health_codeCultureIssues"),
        value: cultureIssues,
        tone: cultureIssues > 0 ? ("warning" as const) : ("muted" as const),
      },
      {
        label: this.localize.term("contentGuard_health_codeUnresolvable"),
        value: summary.unresolvableDependencyCount,
        tone:
          summary.unresolvableDependencyCount > 0
            ? ("danger" as const)
            : ("muted" as const),
      },
    ].filter((m) => m.value > 0);

    const cultureBreakdown =
      cultureIssues > 0
        ? [
            {
              label: this.localize.term("contentGuard_health_codeCultureMissing"),
              value: summary.targetCultureMissingCount,
            },
            {
              label: this.localize.term("contentGuard_health_codeCultureUnpublished"),
              value: summary.targetCultureUnpublishedCount,
            },
            {
              label: this.localize.term("contentGuard_health_codeCultureFallback"),
              value: summary.cultureFallbackUnavailableCount,
            },
          ].filter((m) => m.value > 0)
        : [];

    return html`
      <section class="summary" aria-label=${this.localize.term("contentGuard_health_summaryTitle")}>
        <h3 class="section-title">
          ${this.localize.term("contentGuard_health_summaryTitle")}
        </h3>
        <div class="metric-grid">
          ${primary.map(
            (m) => html`
              <umbfy-health-metric
                .label=${m.label}
                .value=${m.value}
                .tone=${m.tone}
              ></umbfy-health-metric>
            `,
          )}
        </div>
        ${secondary.length
          ? html`
              <div class="metric-grid metric-grid--secondary">
                ${secondary.map(
                  (m) => html`
                    <umbfy-health-metric
                      .label=${m.label}
                      .value=${m.value}
                      .tone=${m.tone}
                    ></umbfy-health-metric>
                  `,
                )}
              </div>
            `
          : nothing}
        ${cultureBreakdown.length
          ? html`
              <div class="culture-breakdown">
                <span class="secondary-label"
                  >${this.localize.term("contentGuard_health_moreDetails")}</span
                >
                <div class="breakdown-chips">
                  ${cultureBreakdown.map(
                    (m) => html`
                      <umbfy-status-badge
                        .label=${`${m.label}: ${m.value}`}
                        color="default"
                      ></umbfy-status-badge>
                    `,
                  )}
                </div>
              </div>
            `
          : nothing}
        ${summary.hasRestrictedFindings
          ? html`<p class="restricted-note">
              ${this.localize.term("contentGuard_health_restricted")}
            </p>`
          : nothing}
      </section>
    `;
  }

  #renderIndexCard(response: ContentHealthResponseDto) {
    const rebuilding = response.indexStatus === "rebuilding" || this._rebuildBusy;
    const attention =
      response.rebuildRequired ||
      response.indexStatus === "unhealthy" ||
      response.indexStatus === "unavailable";
    const badgeLabel = rebuilding
      ? this.localize.term("contentGuard_health_indexRebuilding")
      : attention
        ? this.localize.term("contentGuard_health_indexRebuildRequired")
        : this.#indexLabel(response.indexStatus);
    const badgeColor = rebuilding
      ? ("warning" as const)
      : attention
        ? ("danger" as const)
        : this.#indexBadgeColor(response.indexStatus);
    const processed = response.rebuildProcessedSources ?? 0;
    const total = response.rebuildTotalSources;
    const hasTotal = typeof total === "number" && total > 0;
    const progressRatio = hasTotal ? Math.min(1, processed / total) : 0;

    return html`
      <section
        class="index-card"
        role="group"
        aria-label=${this.localize.term("contentGuard_health_indexTitle")}
      >
        <div class="index-card-header">
          <h3 class="section-title">${this.localize.term("contentGuard_health_indexTitle")}</h3>
          <umbfy-status-badge .label=${badgeLabel} .color=${badgeColor}></umbfy-status-badge>
        </div>
        ${rebuilding
          ? html`
              <div class="index-progress" aria-live="polite">
                <p class="index-progress-label">
                  ${hasTotal
                    ? this.localize.term(
                        "contentGuard_health_indexProgressOf",
                        String(processed),
                        String(total),
                      )
                    : this.localize.term(
                        "contentGuard_health_indexProgressProcessed",
                        String(processed),
                      )}
                </p>
                ${hasTotal
                  ? html`<uui-progress-bar
                      progress=${progressRatio * 100}
                      aria-label=${this.localize.term("contentGuard_health_indexProgressLabel")}
                    ></uui-progress-bar>`
                  : html`<uui-loader-bar
                      aria-label=${this.localize.term("contentGuard_health_indexProgressLabel")}
                    ></uui-loader-bar>`}
              </div>
            `
          : nothing}
        ${attention && !rebuilding
          ? html`<p class="index-stale">
              ${this.localize.term("contentGuard_health_indexStaleDetail")}
            </p>`
          : nothing}
        ${response.lastErrorSummary && !rebuilding
          ? html`<p class="index-error">${response.lastErrorSummary}</p>`
          : nothing}
        <dl class="index-meta">
          ${rebuilding
            ? html`
                <div>
                  <dt>${this.localize.term("contentGuard_health_indexStarted")}</dt>
                  <dd>${this.#formatUtc(response.rebuildStartedUtc)}</dd>
                </div>
              `
            : nothing}
          <div>
            <dt>${this.localize.term("contentGuard_health_indexLastSuccess")}</dt>
            <dd>${this.#formatUtc(response.lastSuccessfulIndexUtc)}</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentGuard_health_indexLastRebuild")}</dt>
            <dd>${this.#formatUtc(response.lastRebuildCompletedUtc)}</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentGuard_health_indexRelationships")}</dt>
            <dd>${response.edgeCount ?? 0}</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentGuard_health_indexSources")}</dt>
            <dd>${response.sourceCount ?? 0}</dd>
          </div>
        </dl>
        ${response.canRebuildIndex
          ? html`
              <div class="index-actions">
                <uui-button
                  look="secondary"
                  color=${attention || rebuilding ? "warning" : "default"}
                  label=${rebuilding
                    ? this.localize.term("contentGuard_health_indexRebuildingAction")
                    : this.localize.term("contentGuard_health_indexRebuild")}
                  ?disabled=${rebuilding}
                  @click=${() => {
                    this._confirmRebuild = true;
                  }}
                ></uui-button>
              </div>
            `
          : nothing}
      </section>
    `;
  }

  #renderRebuildConfirm() {
    if (!this._confirmRebuild) {
      return nothing;
    }
    return html`
      <div class="confirm-backdrop" role="dialog" aria-modal="true">
        <div class="confirm-panel">
          <h3>${this.localize.term("contentGuard_health_indexRebuildConfirmTitle")}</h3>
          <p>${this.localize.term("contentGuard_health_indexRebuildConfirmDetail")}</p>
          <div class="confirm-actions">
            <uui-button
              look="secondary"
              label=${this.localize.term("contentGuard_health_indexRebuildConfirmCancel")}
              @click=${() => {
                this._confirmRebuild = false;
              }}
            ></uui-button>
            <uui-button
              look="primary"
              color="warning"
              label=${this.localize.term("contentGuard_health_indexRebuildConfirmOk")}
              ?disabled=${this._rebuildBusy}
              @click=${() => void this.#confirmRebuild()}
            ></uui-button>
          </div>
        </div>
      </div>
    `;
  }

  async #confirmRebuild(): Promise<void> {
    this._confirmRebuild = false;
    if (this._rebuildBusy) {
      return;
    }
    this._rebuildBusy = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      await requestContentGuardIndexRebuild(async () => auth.getOpenApiConfiguration());
      this.#peek(
        "positive",
        this.localize.term("contentGuard_health_indexRebuildAccepted"),
      );
      this.#lifecycleToastForStatus = "rebuilding";
      if (this._response) {
        this._response = {
          ...this._response,
          indexStatus: "rebuilding",
          rebuildRequired: false,
          status: "indeterminate",
        };
      }
      this.#previousIndexStatus = "rebuilding";
      void this.#load({ background: true });
    } catch (error) {
      const status = (error as { status?: number })?.status;
      const message =
        status === 403
          ? this.localize.term("contentGuard_health_indexRebuildForbidden")
          : this.localize.term("contentGuard_health_indexRebuildError");
      this.#peek("danger", message);
      this._rebuildBusy = false;
    }
  }

  #notifyLifecycleTransition(
    previous: ContentHealthIndexStatus | undefined,
    next: ContentHealthIndexStatus,
  ): void {
    if (previous === next) {
      return;
    }
    if (this.#lifecycleToastForStatus === next) {
      return;
    }

    if (previous === "rebuilding" && next === "healthy") {
      this.#lifecycleToastForStatus = next;
      this.#peek(
        "positive",
        this.localize.term("contentGuard_health_indexRebuildSuccess"),
      );
      return;
    }

    if (
      previous === "rebuilding" &&
      (next === "unhealthy" || next === "unavailable")
    ) {
      this.#lifecycleToastForStatus = next;
      this.#peek(
        "danger",
        this.localize.term("contentGuard_health_indexRebuildFailed"),
      );
    }
  }

  #peek(color: UmbNotificationColor, message: string): void {
    peekContentGuardNotification(
      this.#notification,
      color,
      this.localize.term("contentGuard_notificationHeadline"),
      message,
    );
  }

  #formatUtc(value: string | null | undefined): string {
    if (!value) {
      return this.localize.term("contentGuard_health_indexNever");
    }
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) {
      return this.localize.term("contentGuard_health_indexNever");
    }
    return date.toLocaleString();
  }

  #renderFilters() {
    return html`
      <umbfy-summary-card .headline=${this.localize.term("contentGuard_health_filtersTitle")}>
      <umbfy-filter-bar>
        <umbfy-filter-select
          label=${this.localize.term("contentGuard_health_filterFinding")}
          .value=${this._findingCode}
          .options=${[
            { value: "", label: this.localize.term("contentGuard_health_filterAll") },
            {
              value: "MissingTarget",
              label: this.localize.term("contentGuard_health_findingMissingTarget"),
            },
            {
              value: "TrashedTarget",
              label: this.localize.term("contentGuard_health_findingTrashedTarget"),
            },
            {
              value: "UnpublishedTarget",
              label: this.localize.term("contentGuard_health_findingUnpublishedTarget"),
            },
            {
              value: "UnavailableMedia",
              label: this.localize.term("contentGuard_health_findingUnavailableMedia"),
            },
            {
              value: "UnresolvableDependency",
              label: this.localize.term("contentGuard_health_findingUnresolvableDependency"),
            },
            {
              value: "TargetCultureMissing",
              label: this.localize.term("contentGuard_health_findingTargetCultureMissing"),
            },
            {
              value: "TargetCultureUnpublished",
              label: this.localize.term("contentGuard_health_findingTargetCultureUnpublished"),
            },
            {
              value: "CultureFallbackUnavailable",
              label: this.localize.term(
                "contentGuard_health_findingCultureFallbackUnavailable",
              ),
            },
          ]}
          @umbfy-change=${(e: CustomEvent<{ value: string }>) => {
            this._findingCode = e.detail.value;
            this.#onFilterChange();
          }}
        ></umbfy-filter-select>
        <umbfy-filter-select
          label=${this.localize.term("contentGuard_health_filterSourceKind")}
          .value=${this._sourceKind}
          .options=${[
            { value: "", label: this.localize.term("contentGuard_health_filterAll") },
            {
              value: "content",
              label: this.localize.term("contentGuard_health_sourceKindContent"),
            },
            {
              value: "media",
              label: this.localize.term("contentGuard_health_sourceKindMedia"),
            },
          ]}
          @umbfy-change=${(e: CustomEvent<{ value: string }>) => {
            this._sourceKind = e.detail.value;
            this.#onFilterChange();
          }}
        ></umbfy-filter-select>
        <label class="culture-field">
          <span>${this.localize.term("contentGuard_health_filterCulture")}</span>
          <uui-input
            label=${this.localize.term("contentGuard_health_filterCulture")}
            .value=${this._culture}
            placeholder=${this.localize.term("contentGuard_health_filterAll")}
            @change=${(e: Event) => {
              this._culture = (e.target as HTMLInputElement).value.trim();
              this.#onFilterChange();
            }}
          ></uui-input>
        </label>
        <uui-button
          look="secondary"
          label=${this.localize.term("contentGuard_health_resetFilters")}
          ?disabled=${this.#filtersAreDefault() || this._loading}
          @click=${() => this.#resetFilters()}
          >${this.localize.term("contentGuard_health_resetFilters")}</uui-button
        >
      </umbfy-filter-bar>
      </umbfy-summary-card>
    `;
  }

  #renderEmpty(response: ContentHealthResponseDto) {
    if (!this.#filtersAreDefault()) {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_health_emptyFiltered")}
      ></umbfy-empty-state>`;
    }

    // Top alert + Dependency Index card already explain rebuild/failure — avoid a second copy.
    if (
      response.indexStatus === "rebuilding" ||
      response.indexStatus === "unhealthy" ||
      response.indexStatus === "unavailable" ||
      this._rebuildBusy
    ) {
      return nothing;
    }

    if (response.status === "restrictedOnly") {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_health_emptyRestrictedTitle")}
        .detail=${this.localize.term("contentGuard_health_emptyRestrictedDetail")}
      ></umbfy-empty-state>`;
    }

    if (response.status === "indeterminate") {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_health_emptyIndeterminateTitle")}
        .detail=${this.localize.term("contentGuard_health_emptyIndeterminateDetail")}
      ></umbfy-empty-state>`;
    }

    if (response.status === "healthy") {
      return html`<umbfy-empty-state
        .title=${this.localize.term("contentGuard_health_emptyHealthyTitle")}
        .detail=${this.localize.term("contentGuard_health_emptyHealthyDetail")}
      ></umbfy-empty-state>`;
    }

    return nothing;
  }

  #renderItem(item: ContentHealthItemDto) {
    const propertyLabel = item.propertyName
      ? `${item.propertyName} (${item.propertyAlias})`
      : item.propertyAlias;
    const reference = resolveReferenceLabel(item.dependencyPathDisplay);
    const findingLabel = this.#findingLabel(item.findingCode);
    const kindLabel =
      item.sourceKind === "media"
        ? this.localize.term("contentGuard_health_sourceKindMedia")
        : this.localize.term("contentGuard_health_sourceKindContent");

    const meta = [
      {
        label: this.localize.term("contentGuard_whereUsed_property"),
        value: propertyLabel,
      },
    ];

    if (item.targetName) {
      meta.push({
        label: this.localize.term("contentGuard_health_target"),
        value: item.targetName,
      });
    } else if (item.hasRestrictedFinding) {
      meta.push({
        label: this.localize.term("contentGuard_health_target"),
        value: this.localize.term("contentGuard_health_restrictedTarget"),
      });
    }

    if (item.targetState) {
      meta.push({
        label: this.localize.term("contentGuard_health_targetState"),
        value: this.#targetStateLabel(item.targetState),
      });
    }

    if (reference) {
      meta.push({
        label: this.localize.term("contentGuard_whereUsed_reference"),
        value: reference,
      });
    }

    if (item.culture) {
      meta.push({
        label: this.localize.term("contentGuard_whereUsed_culture"),
        value: item.culture,
      });
    }

    if (item.effectiveCulture) {
      meta.push({
        label: this.localize.term("contentGuard_health_effectiveCulture"),
        value: item.effectiveCulture,
      });
    }

    const actions = [];
    if (item.canNavigateSource) {
      actions.push({
        id: "source",
        label: this.localize.term("contentGuard_health_openSource"),
      });
    }
    if (item.canNavigateTarget && item.targetKey) {
      actions.push({
        id: "target",
        label: this.localize.term("contentGuard_health_openTarget"),
      });
    }

    return html`
      <umbfy-relationship-row
        .name=${item.sourceName || this.localize.term("contentGuard_displayName_thisItem")}
        .path=${""}
        .badges=${[
          { label: findingLabel, color: findingBadgeColor(item.findingCode) },
          { label: kindLabel, color: "default" as const },
        ]}
        .meta=${meta}
        .actions=${actions}
        @umbfy-action=${(e: CustomEvent<{ id: string }>) => {
          if (e.detail.id === "source" && item.canNavigateSource) {
            this.#openEntity(item.sourceKind, item.sourceKey);
          }
          if (
            e.detail.id === "target" &&
            item.canNavigateTarget &&
            item.targetKey
          ) {
            this.#openEntity(item.targetKind, item.targetKey);
          }
        }}
      ></umbfy-relationship-row>
    `;
  }

  #renderPagination(response: ContentHealthResponseDto) {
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

  #renderHelp() {
    return html`
      <umbfy-status-alert
        tone="default"
        .title=${this.localize.term("contentGuard_health_helpTitle")}
        .message=${this.localize.term("contentGuard_health_helpDetail")}
      ></umbfy-status-alert>
    `;
  }

  static override readonly styles = css`
    :host {
      display: block;
      min-height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }

    .list {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .section-title {
      margin: 0 0 var(--uui-size-space-3);
      font-size: var(--uui-type-h5-size, 1.1rem);
      font-weight: 600;
      color: var(--uui-color-text);
    }

    .summary,
    .findings {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-3);
    }

    .metric-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
      gap: var(--uui-size-space-3);
    }

    .metric-grid--secondary {
      margin-top: 0;
    }

    .culture-breakdown {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    .breakdown-chips {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .secondary-label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }

    .restricted-note {
      margin: 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .index-card {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      box-sizing: border-box;
    }

    .index-card-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
    }

    .index-card-header .section-title {
      margin: 0;
    }

    .index-progress {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }

    .index-progress-label {
      margin: 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text);
    }

    .index-stale,
    .index-error {
      margin: 0;
      font-size: var(--uui-type-small-size);
    }

    .index-error {
      color: var(--uui-color-danger);
    }

    .index-meta {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
      gap: var(--uui-size-space-4);
      margin: 0;
    }

    .index-meta dt {
      margin: 0;
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }

    .index-meta dd {
      margin: var(--uui-size-space-1) 0 0;
    }

    .index-actions {
      display: flex;
      justify-content: flex-start;
    }

    .confirm-backdrop {
      position: fixed;
      inset: 0;
      z-index: 1000;
      display: grid;
      place-items: center;
      background: rgba(0, 0, 0, 0.35);
      padding: var(--uui-size-space-5);
    }

    .confirm-panel {
      width: min(28rem, 100%);
      padding: var(--uui-size-space-6);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      box-shadow: var(--uui-shadow-depth-3);
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
    }

    .confirm-panel h3,
    .confirm-panel p {
      margin: 0;
    }

    .confirm-actions {
      display: flex;
      justify-content: flex-end;
      gap: var(--uui-size-space-3);
    }

    .index-label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }

    .culture-field {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      min-width: 10rem;
    }

    .pagination {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
    }

    .page-status {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default ContentGuardDashboardElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-guard-dashboard": ContentGuardDashboardElement;
  }
}
