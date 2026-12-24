import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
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
import { CATEGORY_TERMS, PRIORITY_TERMS, SEVERITY_TERMS, priorityColor } from "../health-terms.js";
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
import { contentStudioSelectStyles } from "../../ui/select.js";

@customElement("umbfy-content-studio-health-workspace")
export class ContentStudioHealthWorkspaceElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _summary?: ContentHealthSummary;

  @state()
  private _page?: ContentHealthAssessmentPage;

  @state()
  private _assessmentScope: ContentAssessmentScope = "draft";

  @state()
  private _category = "";

  @state()
  private _severity = "";

  @state()
  private _search = "";

  @state()
  private _skip = 0;

  @state()
  private _expandedKey?: string;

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
        this._expandedKey = undefined;
        // Never show the previous site/culture under a new selection.
        this.#clearScopeResults();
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
    this._summary = undefined;
    this._page = undefined;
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
    this._expandedKey = undefined;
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

      const [summary, page] = await Promise.all([
        fetchContentHealthSummary(
          getConfig,
          {
            assessmentScope: this._assessmentScope,
            culture,
            siteRootKey,
          },
          req.signal,
        ),
        fetchContentHealthPage(
          getConfig,
          {
            skip: this._skip,
            take: STUDIO_PAGE_SIZE,
            assessmentScope: this._assessmentScope,
            category: this._category || undefined,
            severity: this._severity || undefined,
            search: this._search.trim() || undefined,
            culture,
            siteRootKey,
          },
          req.signal,
        ),
      ]);

      if (!req.isCurrent()) return;
      this._summary = summary;
      this._page = page;
      this._loading = false;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      this._summary = undefined;
      this._page = undefined;
      this._loading = false;
    }
  }

  #scoreLabel(score: number | null | undefined, insufficient: boolean): string {
    if (insufficient || score == null) {
      return this.localize.term("contentStudio_healthInsufficient");
    }
    return formatScore(score) ?? this.localize.term("contentStudio_statusUnknown");
  }

  #assessmentCultures(item: ContentHealthAssessment): string[] {
    return [item.culture].filter((c): c is string => Boolean(c?.trim()));
  }

  #renderActionLink(href: string | undefined, label: string) {
    if (!href) {
      return html`<span
        class="action-disabled"
        title=${this.localize.term("contentStudio_explorerCultureUnauthorized")}
        >${label}</span
      >`;
    }
    return html`<a href=${href}>${label}</a>`;
  }

  override render() {
    if (this._snapshot?.loading || (this._loading && !this._summary && !this._error)) {
      return html`<div class="page"><uui-loader></uui-loader></div>`;
    }

    if (this._snapshot?.websitesFailed) {
      return html`
        <div class="page" data-testid="cs-health-workspace">
          <uui-box>
            <p>${this.localize.term("contentStudio_healthWebsiteFailed")}</p>
          </uui-box>
        </div>
      `;
    }

    if (!this._snapshot?.selectedSiteRootKey) {
      return html`
        <div class="page" data-testid="cs-health-workspace">
          <uui-box>
            <p>${this.localize.term("contentStudio_healthNeedsWebsite")}</p>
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
        <div class="page" data-testid="cs-health-workspace">
          <uui-box>
            <p>${this.localize.term(errorTerm)}</p>
            <p class="muted">${this.localize.term("contentStudio_healthUnavailableScope")}</p>
            <uui-button look="secondary" @click=${() => void this.#load()}
              >${this.localize.term("contentStudio_statusRetry")}</uui-button
            >
          </uui-box>
        </div>
      `;
    }

    const summary = this._summary;
    const page = this._page;

    return html`
      <div class="page" data-testid="cs-health-workspace">
        <header class="header">
          <h1>${this.localize.term("contentStudio_healthWorkspaceTitle")}</h1>
          <p>${this.localize.term("contentStudio_healthWorkspaceTagline")}</p>
        </header>

        <div class="filters">
          <label>
            <span>${this.localize.term("contentStudio_healthScope")}</span>
            <select
              @change=${(e: Event) => {
                this._assessmentScope = (e.target as HTMLSelectElement).value as ContentAssessmentScope;
                this.#applyFilters();
              }}
            >
              <option value="draft" .selected=${this._assessmentScope === "draft"}>
                ${this.localize.term("contentStudio_healthScopeDraft")}
              </option>
              <option value="published" .selected=${this._assessmentScope === "published"}>
                ${this.localize.term("contentStudio_healthScopePublished")}
              </option>
            </select>
          </label>
          <label>
            <span>${this.localize.term("contentStudio_healthFilterCategory")}</span>
            <select
              @change=${(e: Event) => {
                this._category = (e.target as HTMLSelectElement).value;
                this.#applyFilters();
              }}
            >
              <option value="" .selected=${this._category === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${CONTENT_HEALTH_CATEGORIES.map(
                (id) => html`<option value=${id} .selected=${id === this._category}>
                  ${this.localize.term(CATEGORY_TERMS[id])}
                </option>`,
              )}
            </select>
          </label>
          <label>
            <span>${this.localize.term("contentStudio_healthFilterSeverity")}</span>
            <select
              @change=${(e: Event) => {
                this._severity = (e.target as HTMLSelectElement).value;
                this.#applyFilters();
              }}
            >
              <option value="" .selected=${this._severity === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
              ${CONTENT_HEALTH_SEVERITIES.map(
                (id) => html`<option value=${id} .selected=${id === this._severity}>
                  ${this.localize.term(SEVERITY_TERMS[id])}
                </option>`,
              )}
            </select>
          </label>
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
          <div class="culture-label" aria-live="polite">
            <span>${this.localize.term("contentStudio_inventoryFilterCulture")}</span>
            <strong
              >${this._snapshot?.selectedCulture ||
              this.localize.term("contentStudio_studioCultureEmpty")}</strong
            >
          </div>
          <uui-button look="secondary" @click=${() => this.#applyFilters()}>
            ${this.localize.term("contentStudio_refresh")}
          </uui-button>
        </div>

        ${this._loading
          ? html`<uui-loader></uui-loader>`
          : html`
              ${summary
                ? this.#renderSummary(summary)
                : html`<uui-box
                    ><p class="empty">${this.localize.term("contentStudio_healthUnavailableScope")}</p></uui-box
                  >`}

              <uui-box headline=${this.localize.term("contentStudio_tabHealth")}>
                ${!page || page.items.length === 0
                  ? html`<p class="empty">${this.localize.term("contentStudio_healthNoContent")}</p>`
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
                          ${page.items.map((item) => this.#renderRow(item))}
                        </tbody>
                      </table>
                      ${this.#renderPager(page)}
                      ${page.truncated
                        ? html`<p class="warn" role="status">
                            ${this.localize.term("contentStudio_healthTruncated", String(page.scanned))}
                          </p>`
                        : nothing}
                    `}
              </uui-box>
            `}
      </div>
    `;
  }

  #renderSummary(health: ContentHealthSummary) {
    const insufficient = health.insufficientEvidence || health.averageOverallScore == null;
    const overall = this.#scoreLabel(health.averageOverallScore, health.insufficientEvidence);
    const seo = this.#scoreLabel(health.averageSeoReadinessScore, health.insufficientEvidence);
    const categories: Array<[string, number | null]> = [
      ["contentQuality", health.averageContentQualityScore],
      ["seoReadiness", health.averageSeoReadinessScore],
      ["accessibilityMedia", health.averageAccessibilityMediaScore],
      ["structureTrust", health.averageStructureTrustScore],
    ];

    return html`
      <uui-box headline=${this.localize.term("contentStudio_healthHeadline")}>
        <p class="meta">${this.localize.term("contentStudio_healthProvisional", health.scoringPolicyVersion)}</p>
        <section class="metrics" aria-label=${this.localize.term("contentStudio_healthHeadline")}>
          ${this.#metric(
            this.localize.term("contentStudio_healthWebsiteScore"),
            overall,
            this.localize.term("contentStudio_healthWebsiteScoreHint"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthSeoScore"),
            seo,
            this.localize.term("contentStudio_categorySeoReadiness"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthCoverage"),
            formatCoverage(health.averageCoverageRatio),
            this.localize.term("contentStudio_healthCoverageHint"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthAssessed"),
            String(health.assessedCount),
            this.localize.term("contentStudio_healthAssessedHint"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthNeedsImprovement"),
            String(health.pagesNeedingImprovement),
            this.localize.term("contentStudio_healthNeedsImprovementHint"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthHighPriority"),
            String(health.highPriorityFindingCount),
            this.localize.term("contentStudio_healthHighPriorityHint"),
          )}
        </section>
        ${insufficient
          ? html`<p class="meta" role="status">${this.localize.term("contentStudio_healthInsufficientHelp")}</p>`
          : nothing}
        ${health.truncated
          ? html`<p class="warn" role="status">
              ${this.localize.term("contentStudio_healthTruncated", String(health.scannedCount))}
            </p>`
          : nothing}

        <h2 class="sub">${this.localize.term("contentStudio_healthCategoryScores")}</h2>
        <ul class="categories">
          ${categories.map(([id, value]) => {
            const score = formatScore(value);
            return html`<li>
              <span>${this.localize.term(CATEGORY_TERMS[id])}</span>
              <strong>${score ?? this.localize.term("contentStudio_healthNoScore")}</strong>
            </li>`;
          })}
        </ul>

        <h2 class="sub">${this.localize.term("contentStudio_healthTopActions")}</h2>
        ${health.recommendedActions.length
          ? html`<ul class="actions-list">
              ${health.recommendedActions.map((action) => html`<li>${action}</li>`)}
            </ul>`
          : html`<p class="empty">${this.localize.term("contentStudio_healthNoActions")}</p>`}
      </uui-box>
    `;
  }

  #metric(label: string, value: string, hint: string) {
    return html`
      <div class="metric">
        <div class="metric-label">${label}</div>
        <div class="metric-value">${value}</div>
        <div class="metric-hint">${hint}</div>
      </div>
    `;
  }

  #renderRow(item: ContentHealthAssessment) {
    const expanded = this._expandedKey === item.contentKey;
    const noScore = this.localize.term("contentStudio_healthNoScore");
    const availableCultures = this.#assessmentCultures(item);
    const selectedCulture = this._snapshot?.selectedCulture;
    const cultureSelection = resolveCultureSelectionState(
      this._snapshot ?? { culturesFailed: true, cultures: [] },
    );
    const variant = resolveDocumentWorkspaceVariant({
      contentKey: item.contentKey,
      availableCultures,
      selectedCulture,
      cultureSelection,
    });
    const editorHref = documentEditorHref(
      item.contentKey,
      variant.kind === "unauthorized" ? undefined : variant,
    );
    const healthHref = documentHealthHref(item.contentKey, availableCultures, selectedCulture, cultureSelection);
    const aiHref = documentAiStudioHref(item.contentKey, availableCultures, selectedCulture, cultureSelection);

    return html`<tr>
        <td>${item.contentName}</td>
        <td>${item.documentTypeAlias}</td>
        <td>${formatScore(item.overallScore) ?? noScore}</td>
        <td>${formatScore(item.seoReadinessScore) ?? noScore}</td>
        <td>${formatScore(item.contentQualityScore) ?? noScore}</td>
        <td>${item.findingCount}</td>
        <td>
          <uui-tag look="primary" color=${priorityColor(item.priority)}
            >${PRIORITY_TERMS[item.priority]
              ? this.localize.term(PRIORITY_TERMS[item.priority])
              : item.priority}</uui-tag
          >
        </td>
        <td class="row-actions">
          <uui-button
            look="secondary"
            compact
            aria-expanded=${expanded ? "true" : "false"}
            @click=${() => {
              this._expandedKey = expanded ? undefined : item.contentKey;
            }}
          >
            ${expanded
              ? this.localize.term("contentStudio_healthHideFindings")
              : this.localize.term("contentStudio_healthViewFindings")}
          </uui-button>
          <a href=${editorHref}>${this.localize.term("contentStudio_explorerOpenEditor")}</a>
          ${this.#renderActionLink(aiHref, this.localize.term("contentStudio_explorerOpenAi"))}
          ${this.#renderActionLink(healthHref, this.localize.term("contentStudio_explorerOpenHealth"))}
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

  #renderPager(page: ContentHealthAssessmentPage) {
    const pageNumber = Math.floor(page.skip / page.take) + 1;
    const pageCount = Math.max(1, Math.ceil(page.total / page.take));
    return html`<nav
      class="pager"
      aria-label=${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}
    >
      <uui-button
        look="secondary"
        ?disabled=${page.skip <= 0}
        @click=${() => {
          this._skip = Math.max(0, page.skip - page.take);
          this._expandedKey = undefined;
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
          this._expandedKey = undefined;
          void this.#load();
        }}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </nav>`;
  }

  static override styles = [
    contentStudioSelectStyles,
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
        font-size: var(--uui-type-h3-size);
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

      .metrics {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(140px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .metric {
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
      }

      .metric-label {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        font-weight: 600;
      }

      .metric-value {
        font-size: var(--uui-type-h4-size);
        font-weight: 700;
        margin: var(--uui-size-space-1) 0;
      }

      .metric-hint {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }

      .sub {
        margin: var(--uui-size-space-5) 0 var(--uui-size-space-3);
        font-size: var(--uui-type-h5-size);
      }

      .categories,
      .actions-list {
        margin: 0;
        padding: 0;
        list-style: none;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .categories li {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        border-bottom: 1px solid var(--uui-color-divider-standalone);
        padding-bottom: var(--uui-size-space-2);
      }

      .actions-list {
        list-style: disc;
        padding-left: var(--uui-size-space-5);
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

      .row-actions {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        align-items: flex-start;
      }

      .row-actions a {
        color: var(--uui-color-interactive);
        white-space: nowrap;
      }

      .action-disabled {
        color: var(--uui-color-text-alt);
        white-space: nowrap;
        cursor: not-allowed;
      }

      .detail-row td {
        background: var(--uui-color-surface-alt);
      }

      .pager {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      .meta,
      .muted,
      .empty {
        color: var(--uui-color-text-alt);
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
    "umbfy-content-studio-health-workspace": ContentStudioHealthWorkspaceElement;
  }
}

export default ContentStudioHealthWorkspaceElement;
export { ContentStudioHealthWorkspaceElement as element };
