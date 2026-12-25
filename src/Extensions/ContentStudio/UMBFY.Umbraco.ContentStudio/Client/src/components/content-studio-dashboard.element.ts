import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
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
  CONTENT_HEALTH_CATEGORIES,
  CONTENT_HEALTH_SEVERITIES,
  fetchContentHealthPage,
  fetchContentHealthSummary,
  formatCoverage,
  formatScore,
  type ContentAssessmentScope,
  type ContentHealthAssessment,
  type ContentHealthAssessmentPage,
  type ContentHealthSummary,
} from "../api/content-studio-health.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import { fetchGenerationJobs, type GenerationJobListView } from "../api/content-studio-jobs.api.js";
import { fetchProposals, type ProposalListView } from "../api/content-studio-proposals.api.js";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../modals/proposal-review.modal.token.js";
import "./content-studio-health-detail.element.js";
import { CATEGORY_TERMS, PRIORITY_TERMS, SEVERITY_TERMS, priorityColor } from "./health-terms.js";
import { contentStudioSelectStyles, selectOptions } from "../ui/select.js";

type TabId = "overview" | "inventory" | "health" | "schema" | "proposals" | "history";
type MetricTone = "neutral" | "accent" | "positive" | "warning" | "danger";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

const PAGE_SIZE = 25;
const ContentHealthQueryMaxTake = 100;

@customElement("umbfy-content-studio-dashboard")
export class ContentStudioDashboardElement extends UmbLitElement {
  /** When set, open a single legacy tab (interim Studio hosts until M3.10.5). */
  @property({ type: String })
  forcedTab?: TabId;

  /** Hide full dashboard chrome when embedding a focused interim tab. */
  @property({ type: Boolean })
  studioCompact = false;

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

  @state()
  private _healthSummary?: ContentHealthSummary;

  @state()
  private _healthPage?: ContentHealthAssessmentPage;

  @state()
  private _healthScope: ContentAssessmentScope = "draft";

  @state()
  private _healthCategory = "";

  @state()
  private _healthSeverity = "";

  @state()
  private _healthSearch = "";

  @state()
  private _healthSkip = 0;

  @state()
  private _healthExpandedKey?: string;

  @state()
  private _inventoryHealthByKey: Record<string, ContentHealthAssessment> = {};

  @state()
  private _proposals?: ProposalListView;

  @state()
  private _proposalState = "ReadyForReview";

  @state()
  private _proposalSkip = 0;

  @state()
  private _jobs?: GenerationJobListView;

  @state()
  private _jobState = "";

  @state()
  private _jobSkip = 0;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    if (this.forcedTab) this._tab = this.forcedTab;
    void this.#loadActiveTab();
  }

  override willUpdate(changed: Map<string, unknown>): void {
    super.willUpdate(changed);
    if (changed.has("forcedTab") && this.forcedTab && this.forcedTab !== this._tab) {
      this._tab = this.forcedTab;
      void this.#loadActiveTab();
    }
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
        this._overview = await fetchContentStudioOverview(
          () => this.#authConfig(),
          abort.signal,
          undefined,
          undefined,
          this._healthScope,
        );
      } else if (this._tab === "schema") {
        this._schema = await fetchContentStudioSchema(() => this.#authConfig(), abort.signal);
      } else if (this._tab === "health") {
        const [summary, page] = await Promise.all([
          fetchContentHealthSummary(
            () => this.#authConfig(),
            { assessmentScope: this._healthScope },
            abort.signal,
          ),
          fetchContentHealthPage(
            () => this.#authConfig(),
            {
              skip: this._healthSkip,
              take: PAGE_SIZE,
              assessmentScope: this._healthScope,
              category: this._healthCategory || undefined,
              severity: this._healthSeverity || undefined,
              search: this._healthSearch || undefined,
            },
            abort.signal,
          ),
        ]);
        this._healthSummary = summary;
        this._healthPage = page;
      } else if (this._tab === "proposals") {
        this._proposals = await fetchProposals(
          () => this.#authConfig(),
          {
            state: this._proposalState || undefined,
            skip: this._proposalSkip,
            take: PAGE_SIZE,
          },
          abort.signal,
        );
      } else if (this._tab === "history") {
        this._jobs = await fetchGenerationJobs(
          () => this.#authConfig(),
          {
            state: this._jobState || undefined,
            skip: this._jobSkip,
            take: PAGE_SIZE,
          },
          abort.signal,
        );
      } else {
        if (!this._schema) {
          this._schema = await fetchContentStudioSchema(() => this.#authConfig(), abort.signal);
        }
        const [inventory, healthPage] = await Promise.all([
          fetchContentStudioInventory(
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
          ),
          fetchContentHealthPage(
            () => this.#authConfig(),
            {
              skip: 0,
              take: ContentHealthQueryMaxTake,
              assessmentScope: this._healthScope,
              search: this._search || undefined,
              documentTypeAlias: this._documentTypeAlias || undefined,
              culture: this._culture || undefined,
            },
            abort.signal,
          ).catch(() => undefined),
        ]);
        this._inventory = inventory;
        const byKey: Record<string, ContentHealthAssessment> = {};
        for (const item of healthPage?.items ?? []) {
          byKey[item.contentKey] = item;
        }
        this._inventoryHealthByKey = byKey;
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
    this._healthSkip = 0;
    void this.#loadActiveTab();
  }

  #applyInventoryFilters(): void {
    this._skip = 0;
    void this.#loadActiveTab();
  }

  #applyHealthFilters(): void {
    this._healthSkip = 0;
    this._healthExpandedKey = undefined;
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
    if (this.studioCompact) {
      return html`
        ${this.#renderBody()}
        ${this._detailOpen ? this.#renderDetailDialog() : nothing}
      `;
    }

    return html`
      <header class="header">
        <h1>${this.localize.term("contentStudio_title")}</h1>
        <p class="tagline">${this.localize.term("contentStudio_tagline")}</p>
      </header>

      <uui-tab-group class="tabs" aria-label=${this.localize.term("contentStudio_title")}>
        ${this.#tabButton("overview", "contentStudio_tabOverview")}
        ${this.#tabButton("inventory", "contentStudio_tabInventory")}
        ${this.#tabButton("health", "contentStudio_tabHealth")}
        ${this.#tabButton("proposals", "contentStudio_tabProposals")}
        ${this.#tabButton("history", "contentStudio_tabHistory")}
        ${this.#tabButton("schema", "contentStudio_tabSchema")}
      </uui-tab-group>

      ${this.#renderBody()}
      ${this._detailOpen ? this.#renderDetailDialog() : nothing}
    `;
  }

  #tabButton(id: TabId, labelKey: string) {
    const selected = this._tab === id;
    return html`<uui-tab
      label=${this.localize.term(labelKey)}
      ?active=${selected}
      @click=${() => this.#selectTab(id)}
      >${this.localize.term(labelKey)}</uui-tab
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
    if (this._tab === "health") return this.#renderHealth();
    if (this._tab === "proposals") return this.#renderProposals();
    if (this._tab === "history") return this.#renderHistory();
    return this.#renderInventory();
  }

  #renderProposals() {
    const page = this._proposals;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_tabProposals")}>
        <div class="filters">
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-proposal-state"
              >${this.localize.term("contentStudio_proposalState")}</uui-label
            >
            <select
              id="cs-proposal-state"
              aria-label=${this.localize.term("contentStudio_proposalState")}
              @change=${(e: Event) => {
                this._proposalState = (e.target as HTMLSelectElement).value;
                this._proposalSkip = 0;
                void this.#loadActiveTab();
              }}
            >${selectOptions([
                {
                  name: this.localize.term("contentStudio_proposalStateReady"),
                  value: "ReadyForReview",
                  selected: this._proposalState === "ReadyForReview",
                },
                {
                  name: this.localize.term("contentStudio_proposalStatePartial"),
                  value: "PartiallyAccepted",
                  selected: this._proposalState === "PartiallyAccepted",
                },
                {
                  name: this.localize.term("contentStudio_proposalStateRejected"),
                  value: "Rejected",
                  selected: this._proposalState === "Rejected",
                },
                {
                  name: this.localize.term("contentStudio_proposalStateStale"),
                  value: "Stale",
                  selected: this._proposalState === "Stale",
                },
              ])}</select>
          </uui-form-layout-item>
        </div>
        ${!page?.items.length
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_proposalsEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_proposalState")}</th>
                  <th>${this.localize.term("contentStudio_aiPreflightCulture")}</th>
                  <th>${this.localize.term("contentStudio_proposalItems")}</th>
                  <th>${this.localize.term("contentStudio_inventoryUpdated")}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                ${page.items.map(
                  (item) => html`<tr>
                    <td>${item.state}</td>
                    <td>${item.culture || "—"}</td>
                    <td>${item.pendingCount}/${item.itemCount}</td>
                    <td>${new Date(item.createdUtc).toLocaleString()}</td>
                    <td>
                      <uui-button look="secondary" @click=${() => void this.#openProposal(item.id)}
                        >${this.localize.term("contentStudio_aiStudioOpenProposal")}</uui-button
                      >
                    </td>
                  </tr>`,
                )}
              </tbody>
            </table>
            <div class="pager">
              <uui-button
                look="secondary"
                ?disabled=${this._proposalSkip <= 0}
                @click=${() => {
                  this._proposalSkip = Math.max(0, this._proposalSkip - PAGE_SIZE);
                  void this.#loadActiveTab();
                }}
                >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
              >
              <uui-button
                look="secondary"
                ?disabled=${this._proposalSkip + PAGE_SIZE >= (page.total ?? 0)}
                @click=${() => {
                  this._proposalSkip += PAGE_SIZE;
                  void this.#loadActiveTab();
                }}
                >${this.localize.term("contentStudio_inventoryNext")}</uui-button
              >
            </div>`}
      </uui-box>
    `;
  }

  #renderHistory() {
    const page = this._jobs;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_tabHistory")}>
        <div class="filters">
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-job-state"
              >${this.localize.term("contentStudio_aiStudioJobStatus")}</uui-label
            >
            <select
              id="cs-job-state"
              aria-label=${this.localize.term("contentStudio_aiStudioJobStatus")}
              @change=${(e: Event) => {
                this._jobState = (e.target as HTMLSelectElement).value;
                this._jobSkip = 0;
                void this.#loadActiveTab();
              }}
            >${selectOptions([
                {
                  name: this.localize.term("contentStudio_inventoryFilterAll"),
                  value: "",
                  selected: this._jobState === "",
                },
                {
                  name: this.localize.term("contentStudio_aiStudioJobQueued"),
                  value: "Queued",
                  selected: this._jobState === "Queued",
                },
                {
                  name: this.localize.term("contentStudio_aiStudioJobRunning"),
                  value: "Running",
                  selected: this._jobState === "Running",
                },
                {
                  name: this.localize.term("contentStudio_aiStudioJobCompleted"),
                  value: "Completed",
                  selected: this._jobState === "Completed",
                },
                {
                  name: this.localize.term("contentStudio_aiStudioJobFailed"),
                  value: "Failed",
                  selected: this._jobState === "Failed",
                },
                {
                  name: this.localize.term("contentStudio_aiStudioJobCancelled"),
                  value: "Cancelled",
                  selected: this._jobState === "Cancelled",
                },
              ])}</select>
          </uui-form-layout-item>
        </div>
        ${!page?.items.length
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_jobsEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_aiStudioJobStatus")}</th>
                  <th>${this.localize.term("contentStudio_aiStudioOperation")}</th>
                  <th>${this.localize.term("contentStudio_aiPreflightCulture")}</th>
                  <th>${this.localize.term("contentStudio_inventoryUpdated")}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                ${page.items.map(
                  (job) => html`<tr>
                    <td>
                      ${job.state}
                      ${job.failureKind
                        ? html`<span class="meta"> · ${job.failureKind}${job.failureMessage ? `: ${job.failureMessage}` : ""}</span>`
                        : nothing}
                    </td>
                    <td>${job.scopeKind}</td>
                    <td>${job.culture || "—"}</td>
                    <td>${new Date(job.createdUtc).toLocaleString()}</td>
                    <td>
                      ${job.state === "Completed" &&
                      job.proposalId &&
                      job.proposalId !== "00000000-0000-0000-0000-000000000000"
                        ? html`<uui-button look="secondary" @click=${() => void this.#openProposal(job.proposalId)}
                            >${this.localize.term("contentStudio_aiStudioOpenProposal")}</uui-button
                          >`
                        : nothing}
                    </td>
                  </tr>`,
                )}
              </tbody>
            </table>
            <div class="pager">
              <uui-button
                look="secondary"
                ?disabled=${this._jobSkip <= 0}
                @click=${() => {
                  this._jobSkip = Math.max(0, this._jobSkip - PAGE_SIZE);
                  void this.#loadActiveTab();
                }}
                >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
              >
              <uui-button
                look="secondary"
                ?disabled=${this._jobSkip + PAGE_SIZE >= (page.total ?? 0)}
                @click=${() => {
                  this._jobSkip += PAGE_SIZE;
                  void this.#loadActiveTab();
                }}
                >${this.localize.term("contentStudio_inventoryNext")}</uui-button
              >
            </div>`}
      </uui-box>
    `;
  }

  async #openProposal(proposalId: string): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modalManager
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId } })
      ?.onSubmit()
      .catch(() => undefined);
  }

  #renderOverview() {
    const overview = this._overview;
    if (!overview) return nothing;

    if (overview.documentTypeCount === 0 && overview.elementTypeCount === 0) {
      return html`<section class="empty" aria-labelledby="cs-empty">
        <h2 id="cs-empty">${this.localize.term("contentStudio_overviewEmpty")}</h2>
      </section>`;
    }

    const unsupported = overview.coverage.unsupportedCount + overview.coverage.unknownCount;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_overviewHeadline")}>
        <div class="metric-grid" role="list">
          ${this.#metricCard({
            label: this.localize.term("contentStudio_overviewDocumentTypes"),
            hint: this.localize.term("contentStudio_overviewDocumentTypesHint"),
            value: overview.documentTypeCount,
            tone: "accent",
          })}
          ${this.#metricCard({
            label: this.localize.term("contentStudio_overviewElementTypes"),
            hint: this.localize.term("contentStudio_overviewElementTypesHint"),
            value: overview.elementTypeCount,
            tone: "accent",
          })}
          ${this.#metricCard({
            label: this.localize.term("contentStudio_overviewBlockEditors"),
            hint: this.localize.term("contentStudio_overviewBlockEditorsHint"),
            value: overview.blockEditorCount,
            tone: "neutral",
          })}
          ${this.#metricCard({
            label: this.localize.term("contentStudio_overviewInventory"),
            hint: this.localize.term("contentStudio_overviewInventoryHint"),
            value: overview.inventoryTotal,
            tone: "positive",
          })}
          ${this.#metricCard({
            label: this.localize.term("contentStudio_overviewSupported"),
            hint: this.localize.term("contentStudio_overviewSupportedHint"),
            value: overview.coverage.supportedCount,
            tone: "positive",
          })}
          ${this.#metricCard({
            label: this.localize.term("contentStudio_overviewUnsupported"),
            hint: this.localize.term("contentStudio_overviewUnsupportedHint"),
            value: unsupported,
            tone: unsupported > 0 ? "warning" : "neutral",
          })}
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
      <uui-box headline=${this.localize.term("contentStudio_healthOverviewHeadline")}>
        ${this.#renderScopeSelect()}
        ${overview.health
          ? this.#renderHealthSummary(overview.health)
          : html`<p class="empty-inline">${this.localize.term("contentStudio_healthUnavailable")}</p>`}
      </uui-box>
    `;
  }

  #renderScopeSelect() {
    return html`<div class="filters">
      <label>
        <span>${this.localize.term("contentStudio_healthScope")}</span>
        <select
          @change=${(e: Event) => {
            this._healthScope = (e.target as HTMLSelectElement).value as ContentAssessmentScope;
            this.#applyHealthFilters();
          }}
        >
          <option value="draft" .selected=${this._healthScope === "draft"}>
            ${this.localize.term("contentStudio_healthScopeDraft")}
          </option>
          <option value="published" .selected=${this._healthScope === "published"}>
            ${this.localize.term("contentStudio_healthScopePublished")}
          </option>
        </select>
      </label>
    </div>`;
  }

  #renderHealthSummary(health: ContentHealthSummary) {
    const websiteScoreNum =
      health.insufficientEvidence || health.averageOverallScore == null
        ? undefined
        : Math.round(health.averageOverallScore);
    const showScore = websiteScoreNum !== undefined;
    const coveragePct =
      health.averageCoverageRatio == null ? undefined : Math.round(health.averageCoverageRatio * 100);
    const categories: Array<[string, number | null]> = [
      ["contentQuality", health.averageContentQualityScore],
      ["seoReadiness", health.averageSeoReadinessScore],
      ["accessibilityMedia", health.averageAccessibilityMediaScore],
      ["structureTrust", health.averageStructureTrustScore],
    ];

    return html`
      <p class="meta">${this.localize.term("contentStudio_healthProvisional", health.scoringPolicyVersion)}</p>
      <div class="metric-grid health-metrics" role="list">
        ${this.#metricCard({
          label: this.localize.term("contentStudio_healthWebsiteScore"),
          hint: this.localize.term("contentStudio_healthWebsiteScoreHint"),
          value: showScore ? websiteScoreNum : this.localize.term("contentStudio_healthInsufficient"),
          suffix: showScore ? this.localize.term("contentStudio_overviewMetricOf") : undefined,
          tone: showScore ? this.#scoreTone(websiteScoreNum) : "neutral",
          featured: true,
          ratio: showScore ? websiteScoreNum / 100 : undefined,
          muted: !showScore,
        })}
        ${this.#metricCard({
          label: this.localize.term("contentStudio_healthCoverage"),
          hint: this.localize.term("contentStudio_healthCoverageHint"),
          value: coveragePct === undefined ? "—" : formatCoverage(health.averageCoverageRatio),
          tone: coveragePct === undefined ? "neutral" : this.#scoreTone(coveragePct),
          ratio: coveragePct === undefined ? undefined : coveragePct / 100,
        })}
        ${this.#metricCard({
          label: this.localize.term("contentStudio_healthAssessed"),
          hint: this.localize.term("contentStudio_healthAssessedHint"),
          value: health.assessedCount,
          tone: "accent",
        })}
        ${this.#metricCard({
          label: this.localize.term("contentStudio_healthNeedsImprovement"),
          hint: this.localize.term("contentStudio_healthNeedsImprovementHint"),
          value: health.pagesNeedingImprovement,
          tone: health.pagesNeedingImprovement > 0 ? "warning" : "positive",
        })}
        ${this.#metricCard({
          label: this.localize.term("contentStudio_healthHighPriority"),
          hint: this.localize.term("contentStudio_healthHighPriorityHint"),
          value: health.highPriorityFindingCount,
          tone: health.highPriorityFindingCount > 0 ? "danger" : "positive",
        })}
      </div>
      ${!showScore
        ? html`<p class="meta" role="status">${this.localize.term("contentStudio_healthInsufficientHelp")}</p>`
        : nothing}
      ${health.truncated
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_healthTruncated", String(health.scannedCount))}
          </p>`
        : nothing}
      <h3 class="sub">${this.localize.term("contentStudio_healthCategoryScores")}</h3>
      <div class="metric-grid category-metrics" role="list">
        ${categories.map(([id, value]) => {
          const scoreNum = value == null ? undefined : Math.round(value);
          return this.#metricCard({
            label: this.localize.term(CATEGORY_TERMS[id]),
            value: scoreNum ?? this.localize.term("contentStudio_healthNoScore"),
            tone: scoreNum === undefined ? "neutral" : this.#scoreTone(scoreNum),
            ratio: scoreNum === undefined ? undefined : scoreNum / 100,
            muted: scoreNum === undefined,
          });
        })}
      </div>
      <h3 class="sub">${this.localize.term("contentStudio_healthTopActions")}</h3>
      ${health.recommendedActions.length
        ? html`<ul class="actions">
            ${health.recommendedActions.map((action) => html`<li>${action}</li>`)}
          </ul>`
        : html`<p class="empty-inline">${this.localize.term("contentStudio_healthNoActions")}</p>`}
    `;
  }

  #scoreTone(score: number): MetricTone {
    if (score >= 80) return "positive";
    if (score >= 55) return "warning";
    return "danger";
  }

  #metricCard(opts: {
    label: string;
    value: string | number;
    hint?: string;
    suffix?: string;
    tone?: MetricTone;
    featured?: boolean;
    ratio?: number;
    muted?: boolean;
  }) {
    const tone = opts.tone ?? "neutral";
    const ratio =
      opts.ratio === undefined ? undefined : Math.max(0, Math.min(1, opts.ratio));
    return html`<article
      class="metric-card tone-${tone} ${opts.featured ? "featured" : ""}"
      role="listitem"
    >
      <div class="metric-card-body">
        <span class="metric-label">${opts.label}</span>
        <span class="metric-value ${opts.muted ? "muted" : ""}"
          >${opts.value}${opts.suffix
            ? html`<small>${opts.suffix}</small>`
            : nothing}</span
        >
        ${opts.hint ? html`<span class="metric-hint">${opts.hint}</span>` : nothing}
      </div>
      ${ratio === undefined
        ? nothing
        : html`<div
            class="metric-bar"
            role="presentation"
            aria-hidden="true"
            style=${`--metric-ratio: ${ratio}`}
          >
            <span class="metric-bar-fill"></span>
          </div>`}
    </article>`;
  }

  #renderInventory() {
    const page = this._inventory;
    const documentTypes = this._schema?.documentTypes.map((t) => t.alias) ?? [];

    return html`
      <uui-box headline=${this.localize.term("contentStudio_tabInventory")}>
        <p class="meta">
          ${this.localize.term("contentStudio_healthInventoryLink")}
          <uui-button look="secondary" compact @click=${() => this.#selectTab("health")}>
            ${this.localize.term("contentStudio_healthOpenTab")}
          </uui-button>
        </p>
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
              @change=${(e: Event) => {
                this._publicationStatus = (e.target as HTMLSelectElement).value;
                this.#applyInventoryFilters();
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
                this.#applyInventoryFilters();
              }}
            >
              <option value="" .selected=${this._documentTypeAlias === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${documentTypes.map(
                (alias) => html`<option value=${alias} .selected=${alias === this._documentTypeAlias}>${alias}</option>`,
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
                    <th scope="col">${this.localize.term("contentStudio_healthColScore")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColSeo")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColFindings")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColPriority")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryUrl")}</th>
                    <th scope="col"><span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span></th>
                  </tr>
                </thead>
                <tbody>
                  ${page.items.map((item) => {
                    const health = this._inventoryHealthByKey[item.key];
                    return html`<tr>
                      <td>${item.name}</td>
                      <td>${item.documentTypeAlias}</td>
                      <td>${item.publicationStatus}</td>
                      <td>${health ? (formatScore(health.overallScore) ?? this.localize.term("contentStudio_healthInsufficient")) : "—"}</td>
                      <td>${health ? (formatScore(health.seoReadinessScore) ?? "—") : "—"}</td>
                      <td>${health ? health.findingCount : "—"}</td>
                      <td>
                        ${health
                          ? html`<uui-tag .color=${priorityColor(health.priority)}
                              >${this.localize.term(PRIORITY_TERMS[health.priority] ?? "contentStudio_priorityLow")}</uui-tag
                            >`
                          : "—"}
                      </td>
                      <td>${item.publishedUrl ?? "—"}</td>
                      <td>
                        <uui-button look="secondary" compact @click=${() => void this.#openDetail(item.key)}>
                          ${this.localize.term("contentStudio_inventoryDetails")}
                        </uui-button>
                      </td>
                    </tr>`;
                  })}
                </tbody>
              </table>
              ${this.#renderPager(page, (skip) => {
                this._skip = skip;
                void this.#loadActiveTab();
              })}
              ${page.truncated
                ? html`<p class="warn" role="status">${this.localize.term("contentStudio_inventoryTruncated")}</p>`
                : nothing}
            `}
      </uui-box>
    `;
  }

  #renderPager(page: { skip: number; take: number; total: number }, onSkip: (skip: number) => void) {
    const pageNumber = Math.floor(page.skip / page.take) + 1;
    const pageCount = Math.max(1, Math.ceil(page.total / page.take));
    return html`<div class="pager">
      <uui-button
        look="secondary"
        ?disabled=${page.skip <= 0}
        @click=${() => onSkip(Math.max(0, page.skip - page.take))}
        >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
      >
      <span>${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}</span>
      <uui-button
        look="secondary"
        ?disabled=${page.skip + page.take >= page.total}
        @click=${() => onSkip(page.skip + page.take)}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </div>`;
  }

  #renderHealth() {
    const summary = this._healthSummary;
    const page = this._healthPage;

    return html`
      <uui-box headline=${this.localize.term("contentStudio_healthHeadline")}>
        ${summary ? this.#renderHealthSummary(summary) : nothing}
      </uui-box>
      <uui-box headline=${this.localize.term("contentStudio_tabHealth")}>
        <div class="filters">
          <label>
            <span>${this.localize.term("contentStudio_healthScope")}</span>
            <select
              @change=${(e: Event) => {
                this._healthScope = (e.target as HTMLSelectElement).value as ContentAssessmentScope;
                this.#applyHealthFilters();
              }}
            >
              <option value="draft" .selected=${this._healthScope === "draft"}>
                ${this.localize.term("contentStudio_healthScopeDraft")}
              </option>
              <option value="published" .selected=${this._healthScope === "published"}>
                ${this.localize.term("contentStudio_healthScopePublished")}
              </option>
            </select>
          </label>
          <label>
            <span>${this.localize.term("contentStudio_healthFilterCategory")}</span>
            <select
              @change=${(e: Event) => {
                this._healthCategory = (e.target as HTMLSelectElement).value;
                this.#applyHealthFilters();
              }}
            >
              <option value="" .selected=${this._healthCategory === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${CONTENT_HEALTH_CATEGORIES.map(
                (id) => html`<option value=${id} .selected=${id === this._healthCategory}>
                  ${this.localize.term(CATEGORY_TERMS[id])}
                </option>`,
              )}
            </select>
          </label>
          <label>
            <span>${this.localize.term("contentStudio_healthFilterSeverity")}</span>
            <select
              @change=${(e: Event) => {
                this._healthSeverity = (e.target as HTMLSelectElement).value;
                this.#applyHealthFilters();
              }}
            >
              <option value="" .selected=${this._healthSeverity === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${CONTENT_HEALTH_SEVERITIES.map(
                (id) => html`<option value=${id} .selected=${id === this._healthSeverity}>
                  ${this.localize.term(SEVERITY_TERMS[id])}
                </option>`,
              )}
            </select>
          </label>
          <uui-input
            label=${this.localize.term("contentStudio_inventorySearch")}
            .value=${this._healthSearch}
            @input=${(e: Event) => {
              this._healthSearch = (e.target as HTMLInputElement).value;
            }}
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter") this.#applyHealthFilters();
            }}
          ></uui-input>
          <uui-button look="secondary" @click=${() => this.#applyHealthFilters()}>
            ${this.localize.term("contentStudio_statusRetry")}
          </uui-button>
        </div>

        ${!page || page.items.length === 0
          ? html`<p class="empty-inline">${this.localize.term("contentStudio_healthNoContent")}</p>`
          : html`
              <table class="table">
                <thead>
                  <tr>
                    <th scope="col">${this.localize.term("contentStudio_healthColContent")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryType")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColScore")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColSeo")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColQuality")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColFindings")}</th>
                    <th scope="col">${this.localize.term("contentStudio_healthColPriority")}</th>
                    <th scope="col">
                      <span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  ${page.items.map((item) => this.#renderHealthRow(item))}
                </tbody>
              </table>
              ${this.#renderPager(page, (skip) => {
                this._healthSkip = skip;
                this._healthExpandedKey = undefined;
                void this.#loadActiveTab();
              })}
              ${page.truncated
                ? html`<p class="warn" role="status">
                    ${this.localize.term("contentStudio_healthTruncated", String(page.scanned))}
                  </p>`
                : nothing}
            `}
      </uui-box>
    `;
  }

  #renderHealthRow(item: ContentHealthAssessment) {
    const expanded = this._healthExpandedKey === item.contentKey;
    const noScore = this.localize.term("contentStudio_healthNoScore");
    return html`<tr>
        <td>${item.contentName}</td>
        <td>${item.documentTypeAlias}</td>
        <td>${formatScore(item.overallScore) ?? noScore}</td>
        <td>${formatScore(item.seoReadinessScore) ?? noScore}</td>
        <td>${formatScore(item.contentQualityScore) ?? noScore}</td>
        <td>${item.findingCount}</td>
        <td>
          <uui-tag look="primary" color=${priorityColor(item.priority)}
            >${PRIORITY_TERMS[item.priority] ? this.localize.term(PRIORITY_TERMS[item.priority]) : item.priority}</uui-tag
          >
        </td>
        <td>
          <uui-button
            look="secondary"
            compact
            aria-expanded=${expanded ? "true" : "false"}
            @click=${() => {
              this._healthExpandedKey = expanded ? undefined : item.contentKey;
            }}
          >
            ${expanded
              ? this.localize.term("contentStudio_healthHideFindings")
              : this.localize.term("contentStudio_healthViewFindings")}
          </uui-button>
        </td>
      </tr>
      ${expanded
        ? html`<tr class="detail-row">
            <td colspan="8">
              <umbfy-content-studio-health-detail .assessment=${item}></umbfy-content-studio-health-detail>
            </td>
          </tr>`
        : nothing}`;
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
    contentStudioSelectStyles,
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
        display: block;
        margin-bottom: var(--uui-size-space-2);
      }

      .status {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
      }

      .metric-grid {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .health-metrics {
        grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
      }

      .category-metrics {
        grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
      }

      .metric-card {
        --metric-accent: var(--uui-color-border-emphasis);
        position: relative;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-5);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background:
          linear-gradient(
            135deg,
            color-mix(in srgb, var(--metric-accent) 8%, var(--uui-color-surface)) 0%,
            var(--uui-color-surface) 48%
          );
        box-shadow: var(--uui-shadow-depth-1);
        overflow: hidden;
        min-height: 7.5rem;
      }

      .metric-card::before {
        content: "";
        position: absolute;
        inset: 0 auto 0 0;
        width: 3px;
        background: var(--metric-accent);
      }

      .metric-card.tone-accent {
        --metric-accent: var(--uui-color-current, #1b264f);
      }

      .metric-card.tone-positive {
        --metric-accent: var(--uui-color-positive);
      }

      .metric-card.tone-warning {
        --metric-accent: var(--uui-color-warning);
      }

      .metric-card.tone-danger {
        --metric-accent: var(--uui-color-danger);
      }

      .metric-card.tone-neutral {
        --metric-accent: var(--uui-color-border-emphasis);
      }

      .metric-card.featured {
        grid-column: span 2;
        min-height: 9rem;
      }

      .metric-card-body {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        min-width: 0;
      }

      .metric-label {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        font-weight: 600;
        letter-spacing: 0.02em;
        text-transform: uppercase;
      }

      .metric-value {
        font-size: clamp(1.75rem, 2.4vw, 2.25rem);
        font-weight: 700;
        line-height: 1.1;
        letter-spacing: -0.02em;
      }

      .metric-value small {
        display: inline-block;
        margin-left: var(--uui-size-space-2);
        font-size: var(--uui-type-small-size);
        font-weight: 500;
        color: var(--uui-color-text-alt);
        letter-spacing: 0;
      }

      .metric-value.muted {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-default-size);
        font-weight: 600;
        letter-spacing: 0;
      }

      .metric-hint {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        line-height: 1.35;
      }

      .metric-bar {
        height: 0.35rem;
        border-radius: 999px;
        background: color-mix(in srgb, var(--metric-accent) 18%, var(--uui-color-surface-alt));
        overflow: hidden;
        margin-top: auto;
      }

      .metric-bar-fill {
        display: block;
        height: 100%;
        width: calc(var(--metric-ratio, 0) * 100%);
        border-radius: inherit;
        background: var(--metric-accent);
        transition: width 240ms ease;
      }

      @media (max-width: 720px) {
        .metric-card.featured {
          grid-column: span 1;
        }
      }

      .sub {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-3);
        font-size: var(--uui-type-h5-size);
      }

      .actions {
        margin: 0;
        padding-left: var(--uui-size-space-5);
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .detail-row td {
        background: var(--uui-color-surface-alt);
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
