import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  CONTENT_STUDIO_SECTION_PATH,
  CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS,
  CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
  CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
  CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
  CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
  CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS,
  CONTENT_STUDIO_VIEW_SETTINGS_ALIAS,
  CONTENT_STUDIO_NAV_ITEMS,
} from "../../constants.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import {
  fetchContentStudioOverview,
  type ContentStudioOverview,
} from "../../api/content-studio-intelligence.api.js";
import { fetchContentHealthSummary, formatCoverage, formatScore } from "../../api/content-studio-health.api.js";
import { fetchKnowledgeSources } from "../../api/content-studio-business-profiles.api.js";
import { fetchGenerationJobs } from "../../api/content-studio-jobs.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import { buildStudioSetupActions } from "./studio-setup-actions.js";
import {
  evaluateStudioReadiness,
  readOnboardingSession,
  writeOnboardingSession,
} from "./studio-readiness.js";
import {
  filterKnowledgeSourcesForStudioScope,
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
  studioCultureListQuery,
} from "./studio-destination.shared.js";

@customElement("umbfy-content-studio-studio-overview")
export class ContentStudioStudioOverviewElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _overview?: ContentStudioOverview;

  @state()
  private _knowledgeCount?: number;

  @state()
  private _knowledgeFailed = false;

  @state()
  private _recentJobs?: number;

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _dismissedWelcome = false;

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
        this._dismissedWelcome = !!readOnboardingSession(snapshot.selectedSiteRootKey).dismissedWelcome;
        // Reload when site/culture/generation settle (not while the shell is still loading).
        if (snapshot.loading) return;
        const key = `${snapshot.generation}|${snapshot.selectedSiteRootKey ?? ""}|${snapshot.selectedCulture ?? ""}`;
        if (key === this.#loadKey) return;
        this.#loadKey = key;
        this.#generation = snapshot.generation;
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

  async #load(): Promise<void> {
    const studio = this.#studio;
    const signal = studio?.createScopeSignal();
    const generation = this.#generation;
    this._loading = true;
    this._error = undefined;
    this._overview = undefined;
    this._knowledgeCount = undefined;
    this._knowledgeFailed = false;
    this._recentJobs = undefined;

    try {
      const getConfig = () => this.#authConfig();
      const snap = this._snapshot;
      const overview = await fetchContentStudioOverview(
        getConfig,
        signal,
        undefined,
        snap?.selectedSiteRootKey,
      );
      if (signal?.aborted || studio?.getGeneration() !== generation) return;
      this._overview = overview;

      // Prefer overview.health when present; otherwise attempt summary (may be unavailable).
      if (!overview.health) {
        try {
          const health = await fetchContentHealthSummary(
            getConfig,
            {
              siteRootKey: snap?.selectedSiteRootKey,
              culture: snap?.selectedCulture,
            },
            signal,
          );
          if (!signal?.aborted && studio?.getGeneration() === generation) {
            this._overview = { ...overview, health };
          }
        } catch {
          // Honest unavailable — leave health undefined.
        }
      }

      const cultureFilter = studioCultureFilterFromSelection(
        resolveCultureSelectionState({
          culturesFailed: snap?.culturesFailed,
          cultures: snap?.cultures,
          selectedCulture: snap?.selectedCulture,
        }),
        snap?.selectedCulture,
      );
      const cultureQuery = studioCultureListQuery(cultureFilter);

      if (snap?.assignedProfile?.id && snap.selectedSiteRootKey && cultureFilter.kind !== "unresolved") {
        try {
          const sources = await fetchKnowledgeSources(snap.assignedProfile.id, getConfig, signal);
          if (!signal?.aborted && studio?.getGeneration() === generation) {
            this._knowledgeCount = filterKnowledgeSourcesForStudioScope(
              sources,
              snap.selectedSiteRootKey,
              undefined,
              cultureFilter,
            ).length;
            this._knowledgeFailed = false;
          }
        } catch {
          if (!signal?.aborted && studio?.getGeneration() === generation) {
            this._knowledgeCount = undefined;
            this._knowledgeFailed = true;
          }
        }
      } else {
        this._knowledgeCount = undefined;
        this._knowledgeFailed = false;
      }

      try {
        if (cultureFilter.kind === "unresolved") {
          if (!signal?.aborted && studio?.getGeneration() === generation) {
            this._recentJobs = undefined;
          }
        } else {
          const jobs = await fetchGenerationJobs(
            getConfig,
            {
              take: 5,
              skip: 0,
              siteRootKey: snap?.selectedSiteRootKey,
              ...cultureQuery,
            },
            signal,
          );
          if (!signal?.aborted && studio?.getGeneration() === generation) {
            this._recentJobs = jobs.items?.length ?? 0;
          }
        }
      } catch {
        if (!signal?.aborted && studio?.getGeneration() === generation) {
          this._recentJobs = undefined;
        }
      }

      if (signal?.aborted || studio?.getGeneration() !== generation) return;
      this._loading = false;
    } catch (error) {
      if (signal?.aborted || studio?.getGeneration() !== generation) return;
      this._error = requestErrorKind(error);
      this._loading = false;
    }
  }

  #hrefForAlias(alias: string): string {
    const item = CONTENT_STUDIO_NAV_ITEMS.find((n) => n.alias === alias);
    return `${CONTENT_STUDIO_SECTION_PATH}/view/${item?.pathname ?? "overview"}`;
  }

  #setupActions() {
    const snap = this._snapshot;
    if (!snap) return [];
    return buildStudioSetupActions({
      selectedSiteRootKey: snap.selectedSiteRootKey,
      assignedProfile: snap.assignedProfile,
      aiReady: snap.aiReady,
      profilesFailed: snap.profilesFailed,
      aiConnectionsFailed: snap.aiConnectionsFailed,
      knowledgeCount: this._knowledgeCount,
      knowledgeFailed: this._knowledgeFailed,
      hrefFor: (alias) => this.#hrefForAlias(alias),
      aliases: {
        business: CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
        settings: CONTENT_STUDIO_VIEW_SETTINGS_ALIAS,
        knowledge: CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
      },
    });
  }

  #onboardingHref(review = false): string {
    const site = this._snapshot?.selectedSiteRootKey;
    if (review) writeOnboardingSession({ reviewMode: true }, site);
    else writeOnboardingSession({ reviewMode: false }, site);
    return this.#hrefForAlias(CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS);
  }

  #dismissWelcome(): void {
    this._dismissedWelcome = true;
    writeOnboardingSession({ dismissedWelcome: true }, this._snapshot?.selectedSiteRootKey);
  }

  #readinessReport() {
    const snap = this._snapshot;
    if (!snap || snap.loading) return undefined;
    return evaluateStudioReadiness({
      websitesFailed: snap.websitesFailed,
      culturesFailed: snap.culturesFailed,
      profilesFailed: snap.profilesFailed,
      aiConnectionsFailed: snap.aiConnectionsFailed,
      websitesCount: snap.websites.length,
      selectedSiteRootKey: snap.selectedSiteRootKey,
      culturesCount: snap.cultures.length,
      selectedCulture: snap.selectedCulture,
      assignedProfile: snap.assignedProfile,
      knowledgeSourceCount: this._knowledgeCount ?? 0,
      knowledgeFailed: this._knowledgeFailed,
      // Overview uses bootstrap aiReady only as a coarse signal; Setup evaluates operational eligibility.
      aiConnectionReady: snap.aiReady,
      providersInstalledCount: snap.aiReady ? 1 : 0,
    });
  }

  #welcomeCandidate(): boolean {
    const report = this.#readinessReport();
    return !!report?.welcomeCandidate && !this._dismissedWelcome && !report.reviewCandidate;
  }

  #hasIncompleteSetup(): boolean {
    const report = this.#readinessReport();
    if (report?.reviewCandidate && report.coreComplete) return false;
    return this.#setupActions().length > 0;
  }

  override render() {
    if (this._loading && !this._overview) {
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
        <div class="page">
          <uui-box>
            <p>${this.localize.term(errorTerm)}</p>
            <uui-button look="secondary" @click=${() => void this.#load()}
              >${this.localize.term("contentStudio_statusRetry")}</uui-button
            >
          </uui-box>
        </div>
      `;
    }

    const overview = this._overview;
    const health = overview?.health;
    const actions = this.#setupActions();

    return html`
      <div class="page" data-testid="cs-studio-overview">
        <header class="header">
          <h1>${this.localize.term("contentStudio_studioOverviewTitle")}</h1>
          <p>${this.localize.term("contentStudio_studioOverviewTagline")}</p>
        </header>

        ${this.#welcomeCandidate()
          ? html`
              <uui-box data-testid="cs-studio-welcome">
                <h2>${this.localize.term("contentStudio_studioWelcomeTitle")}</h2>
                <p>${this.localize.term("contentStudio_studioWelcomeBody")}</p>
                <div class="welcome-actions">
                  <uui-button
                    look="primary"
                    color="positive"
                    data-testid="cs-studio-get-started"
                    href=${this.#onboardingHref(false)}
                    >${this.localize.term("contentStudio_studioGetStarted")}</uui-button
                  >
                  <uui-button look="secondary" data-testid="cs-studio-welcome-dismiss" @click=${() => this.#dismissWelcome()}
                    >${this.localize.term("contentStudio_studioWelcomeDismiss")}</uui-button
                  >
                </div>
              </uui-box>
            `
          : nothing}

        <section class="metrics" aria-label=${this.localize.term("contentStudio_studioOverviewTitle")}>
          ${this.#metric(
            this.localize.term("contentStudio_overviewInventory"),
            overview ? String(overview.inventoryTotal) : "—",
            overview?.inventoryTruncated
              ? this.localize.term("contentStudio_overviewTruncated")
              : this.localize.term("contentStudio_overviewInventoryHint"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthWebsiteScore"),
            health
              ? health.insufficientEvidence || health.averageOverallScore == null
                ? this.localize.term("contentStudio_healthInsufficient")
                : (formatScore(health.averageOverallScore) ??
                  this.localize.term("contentStudio_studioUnavailable"))
              : this.localize.term("contentStudio_studioUnavailable"),
            health
              ? this.localize.term("contentStudio_healthWebsiteScoreHint")
              : this.localize.term("contentStudio_studioHealthUnavailable"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_healthCoverage"),
            health
              ? formatCoverage(health.averageCoverageRatio)
              : this.localize.term("contentStudio_studioUnavailable"),
            this.localize.term("contentStudio_healthCoverageHint"),
          )}
          ${this.#metric(
            this.localize.term("contentStudio_studioKnowledgeReady"),
            this._knowledgeFailed || this._knowledgeCount === undefined
              ? this.localize.term("contentStudio_studioUnavailable")
              : String(this._knowledgeCount),
            this._knowledgeFailed
              ? this.localize.term("contentStudio_studioKnowledgeFailed")
              : this.localize.term("contentStudio_studioKnowledgeReadyHint"),
          )}
        </section>

        <section class="grid">
          <uui-box headline=${this.localize.term("contentStudio_studioReadinessTitle")}>
            <ul class="readiness">
              <li>
                <strong>${this.localize.term("contentStudio_studioWebsite")}</strong>
                <span
                  >${this._snapshot?.selectedWebsite?.name ??
                  this.localize.term("contentStudio_studioWebsiteEmpty")}</span
                >
              </li>
              <li>
                <strong>${this.localize.term("contentStudio_studioAiReady")}</strong>
                <span
                  >${this._snapshot?.aiConnectionsFailed
                    ? this.localize.term("contentStudio_studioUnavailable")
                    : this._snapshot?.aiReady
                      ? this.localize.term("contentStudio_studioYes")
                      : this.localize.term("contentStudio_studioNo")}</span
                >
              </li>
              <li>
                <strong>${this.localize.term("contentStudio_studioBusinessProfile")}</strong>
                <span
                  >${this._snapshot?.profilesFailed
                    ? this.localize.term("contentStudio_studioUnavailable")
                    : (this._snapshot?.assignedProfile?.displayName ??
                      this.localize.term("contentStudio_studioProfileMissing"))}</span
                >
              </li>
              <li>
                <strong>${this.localize.term("contentStudio_studioRecentActivity")}</strong>
                <span
                  >${this._recentJobs === undefined
                    ? this.localize.term("contentStudio_studioUnavailable")
                    : this.localize.term("contentStudio_studioRecentJobs", String(this._recentJobs))}</span
                >
              </li>
            </ul>
            <div class="links">
              <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_HEALTH_ALIAS)}
                >${this.localize.term("contentStudio_navHealth")}</a
              >
              <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS)}
                >${this.localize.term("contentStudio_navAiWorkspace")}</a
              >
              <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS)}
                >${this.localize.term("contentStudio_navActivity")}</a
              >
            </div>
          </uui-box>

          <uui-box headline=${this.localize.term("contentStudio_studioSetupTitle")}>
            <div class="setup-ctas">
              ${this.#hasIncompleteSetup()
                ? html`<uui-button
                    look="primary"
                    data-testid="cs-studio-resume-setup"
                    href=${this.#onboardingHref(false)}
                    >${this.localize.term("contentStudio_studioResumeSetup")}</uui-button
                  >`
                : nothing}
              <uui-button
                look="secondary"
                data-testid="cs-studio-review-setup"
                href=${this.#onboardingHref(true)}
                >${this.localize.term("contentStudio_studioReviewSetup")}</uui-button
              >
            </div>
            ${this._snapshot?.profilesFailed ||
            this._snapshot?.aiConnectionsFailed ||
            this._snapshot?.capabilitiesFailed ||
            this._knowledgeFailed
              ? html`<p class="muted">${this.localize.term("contentStudio_studioSetupUnavailable")}</p>`
              : nothing}
            ${actions.length === 0 &&
            !(
              this._snapshot?.profilesFailed ||
              this._snapshot?.aiConnectionsFailed ||
              this._snapshot?.capabilitiesFailed ||
              this._knowledgeFailed
            )
              ? html`<p class="muted">${this.localize.term("contentStudio_studioSetupComplete")}</p>`
              : actions.length > 0
                ? html`
                    <ul class="actions">
                      ${actions.map(
                        (action) => html`
                          <li>
                            <a href=${action.href}>
                              <strong>${this.localize.term(action.titleKey)}</strong>
                              <span>${this.localize.term(action.bodyKey)}</span>
                            </a>
                          </li>
                        `,
                      )}
                    </ul>
                  `
                : nothing}
          </uui-box>
        </section>
      </div>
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

      .metrics {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .metric {
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
      }

      .metric-label {
        font-size: var(--uui-font-size-1);
        color: var(--uui-color-text-alt);
        font-weight: 600;
      }

      .metric-value {
        font-size: var(--uui-font-size-6);
        font-weight: 700;
        margin: var(--uui-size-space-1) 0;
      }

      .metric-hint {
        font-size: var(--uui-font-size-1);
        color: var(--uui-color-text-alt);
      }

      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(280px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .readiness,
      .actions {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }

      .readiness li {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        border-bottom: 1px solid var(--uui-color-divider-standalone);
        padding-bottom: var(--uui-size-space-2);
      }

      .actions a {
        display: flex;
        flex-direction: column;
        gap: 2px;
        text-decoration: none;
        color: var(--uui-color-text);
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
      }

      .actions a:hover {
        background: var(--uui-color-surface-emphasis, var(--uui-color-divider-standalone));
      }

      .links {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      .links a {
        color: var(--uui-color-interactive);
      }

      .muted {
        color: var(--uui-color-text-alt);
      }

      .welcome-actions,
      .setup-ctas {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin: var(--uui-size-space-3) 0;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-studio-overview": ContentStudioStudioOverviewElement;
  }
}

export default ContentStudioStudioOverviewElement;
export { ContentStudioStudioOverviewElement as element };
