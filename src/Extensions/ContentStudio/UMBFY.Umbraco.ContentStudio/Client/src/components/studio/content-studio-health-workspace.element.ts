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
  resolveCultureSelectionState,
  resolveDocumentWorkspaceVariant,
  studioScopeKey,
} from "./studio-destination.shared.js";
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import { contentStudioSelectStyles } from "../../ui/select.js";
import "../../ui/content-studio-pager.element.js";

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
        ${pageHeader(
          this.localize.term("contentStudio_healthWorkspaceTitle"),
          this.localize.term("contentStudio_healthWorkspaceTagline"),
        )}

        ${this._loading
          ? html`<uui-loader></uui-loader>`
          : html`
              ${summary
                ? this.#renderSummary(summary)
                : html`<uui-box
                    ><p class="empty">${this.localize.term("contentStudio_healthUnavailableScope")}</p></uui-box
                  >`}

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
                <uui-button look="secondary" @click=${() => this.#applyFilters()}>
                  ${this.localize.term("contentStudio_refresh")}
                </uui-button>
              </div>

              <uui-box headline=${this.localize.term("contentStudio_healthPagesTitle")}>
                ${!page || page.items.length === 0
                  ? html`<p class="empty">${this.localize.term("contentStudio_healthNoContent")}</p>`
                  : html`
                      <div class="scroll"><table class="table">
                        <thead>
                          <tr>
                            <th scope="col">${this.localize.term("contentStudio_healthColContent")}</th>
                            <th scope="col">${this.localize.term("contentStudio_healthColScore")}</th>
                            <th scope="col">${this.localize.term("contentStudio_healthColSeo")}</th>
                            <th scope="col">${this.localize.term("contentStudio_healthColQuality")}</th>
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
                        this._expandedKey = undefined;
                          void this.#load();
                        }}
                      ></umbfy-content-studio-pager>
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
    const categories: Array<[string, number | null]> = [
      ["contentQuality", health.averageContentQualityScore],
      ["seoReadiness", health.averageSeoReadinessScore],
      ["accessibilityMedia", health.averageAccessibilityMediaScore],
      ["structureTrust", health.averageStructureTrustScore],
    ];

    return html`
      <section class="facts" aria-label=${this.localize.term("contentStudio_healthHeadline")}>
        ${this.#fact(insufficient ? "—" : overall, this.localize.term("contentStudio_healthWebsiteScore"))}
        ${this.#fact(
          String(health.pagesNeedingImprovement),
          this.localize.term("contentStudio_healthNeedsImprovement"),
        )}
        ${this.#fact(
          String(health.highPriorityFindingCount),
          this.localize.term("contentStudio_healthHighPriority"),
        )}
        ${this.#fact(String(health.assessedCount), this.localize.term("contentStudio_healthAssessed"))}
      </section>
      ${health.truncated
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_healthTruncated", String(health.scannedCount))}
          </p>`
        : nothing}
      ${health.recommendedActions.length
        ? html`<uui-box headline=${this.localize.term("contentStudio_healthTopActions")}>
            <ol class="first">
              ${health.recommendedActions.map((action) => html`<li>${action}</li>`)}
            </ol>
          </uui-box>`
        : nothing}
      <details class="more">
        <summary>${this.localize.term("contentStudio_healthHowScored")}</summary>
        <div class="scoring">
          <p class="muted">${this.localize.term("contentStudio_healthProvisional", health.scoringPolicyVersion)}</p>
          ${insufficient
            ? html`<p class="muted" role="status">${this.localize.term("contentStudio_healthInsufficientHelp")}</p>`
            : nothing}
          <dl>
            ${categories.map(
              ([id, value]) => html`<div>
                <dt>${this.localize.term(CATEGORY_TERMS[id])}</dt>
                <dd>${formatScore(value) ?? this.localize.term("contentStudio_healthNoScore")}</dd>
              </div>`,
            )}
            <div>
              <dt>${this.localize.term("contentStudio_healthCoverage")}</dt>
              <dd>${formatCoverage(health.averageCoverageRatio)}</dd>
            </div>
          </dl>
        </div>
      </details>
    `;
  }

  #fact(value: string, label: string) {
    return html`<div class="fact"><strong>${value}</strong><span>${label}</span></div>`;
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
    const aiHref = documentAiStudioHref(item.contentKey, availableCultures, selectedCulture, cultureSelection);

    return html`<tr>
        <td class="name">
          <a href=${editorHref}>${item.contentName}</a>
        </td>
        <td>${formatScore(item.overallScore) ?? noScore}</td>
        <td>${formatScore(item.seoReadinessScore) ?? noScore}</td>
        <td>${formatScore(item.contentQualityScore) ?? noScore}</td>
        <td>
          ${item.findingCount
            ? html`<uui-tag look="secondary" color=${priorityColor(item.priority)}
                >${item.findingCount} ·
                ${PRIORITY_TERMS[item.priority]
                  ? this.localize.term(PRIORITY_TERMS[item.priority])
                  : item.priority}</uui-tag
              >`
            : html`<span class="muted">${this.localize.term("contentStudio_explorerNoFindings")}</span>`}
        </td>
        <td class="actions">
          <div class="row-buttons">
            <uui-button
              look="secondary"
              compact
              label=${`${this.localize.term(expanded ? "contentStudio_healthHideFindings" : "contentStudio_healthViewFindings")}: ${item.contentName}`}
              aria-expanded=${expanded ? "true" : "false"}
              @click=${() => {
                this._expandedKey = expanded ? undefined : item.contentKey;
              }}
              >${this.localize.term(
                expanded ? "contentStudio_healthHideFindings" : "contentStudio_healthViewFindings",
              )}</uui-button
            >
            <uui-button
              look="secondary"
              compact
              label=${`${this.localize.term("contentStudio_explorerOpenAi")}: ${item.contentName}`}
              ?disabled=${!aiHref}
              href=${aiHref ?? nothing}
              >${this.localize.term("contentStudio_explorerOpenAi")}</uui-button
            >
          </div>
        </td>
      </tr>
      ${expanded
        ? html`<tr class="detail-row">
            <td colspan="6">
              <umbfy-content-studio-health-detail .assessment=${item}></umbfy-content-studio-health-detail>
            </td>
          </tr>`
        : nothing}`;
  }

  static override styles = [
    UmbTextStyles,
    contentStudioPageStyles,
    contentStudioSelectStyles,
    css`
      .first {
        margin: 0;
        padding-left: var(--uui-size-space-5);
      }

      .first li + li {
        margin-top: var(--uui-size-space-2);
      }

      .scoring {
        max-width: 48rem;
        margin-top: var(--uui-size-space-3);
      }

      dl {
        margin: var(--uui-size-space-3) 0 0;
      }

      dl div {
        display: flex;
        justify-content: space-between;
        padding: var(--uui-size-space-2) 0;
        border-bottom: 1px solid var(--uui-color-divider-standalone);
      }

      dd {
        margin: 0;
        font-weight: 600;
      }

      .detail-row td {
        background: var(--uui-color-surface-alt);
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
