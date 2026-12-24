import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  CONTENT_STUDIO_SECTION_PATH,
  CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
  CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
  CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
  CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS,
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
import { fetchContentHealthSummary, formatScore } from "../../api/content-studio-health.api.js";
import { fetchKnowledgeSources } from "../../api/content-studio-business-profiles.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import { buildStudioSetupActions } from "./studio-setup-actions.js";
import {
  filterKnowledgeSourcesForStudioScope,
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
} from "./studio-destination.shared.js";

/** What people come here to do, in the order they usually do it. */
const TASKS = [
  { id: "create", alias: CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS, icon: "icon-add", usesAi: true, titleKey: "contentStudio_studioTaskCreateTitle", bodyKey: "contentStudio_studioTaskCreateBody" },
  { id: "improve", alias: CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS, icon: "icon-wand", usesAi: true, titleKey: "contentStudio_studioTaskImproveTitle", bodyKey: "contentStudio_studioTaskImproveBody" },
  { id: "translate", alias: CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS, icon: "icon-globe", usesAi: true, titleKey: "contentStudio_studioTaskTranslateTitle", bodyKey: "contentStudio_studioTaskTranslateBody" },
  { id: "health", alias: CONTENT_STUDIO_VIEW_HEALTH_ALIAS, icon: "icon-checkbox", usesAi: false, titleKey: "contentStudio_studioTaskHealthTitle", bodyKey: "contentStudio_studioTaskHealthBody" },
] as const;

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
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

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
    const needsAi = actions.some((action) => action.id === "ai");
    const suggestions = actions.filter((action) => action.id !== "ai");
    const servicesFailed =
      this._snapshot?.profilesFailed ||
      this._snapshot?.aiConnectionsFailed ||
      this._snapshot?.capabilitiesFailed ||
      this._knowledgeFailed;

    return html`
      <div class="page" data-testid="cs-studio-overview">
        <header class="header">
          <h1>${this.localize.term("contentStudio_studioOverviewTitle")}</h1>
          <p>${this.localize.term("contentStudio_studioOverviewTagline")}</p>
        </header>

        ${needsAi
          ? html`
              <uui-box data-testid="cs-studio-welcome" headline=${this.localize.term("contentStudio_studioWelcomeTitle")}>
                <ol class="start">
                  <li>
                    <div>
                      <strong>${this.localize.term("contentStudio_studioConnectAi")}</strong>
                      <span>${this.localize.term("contentStudio_studioConnectAiHint")}</span>
                    </div>
                    <uui-button
                      look="primary"
                      color="positive"
                      data-testid="cs-studio-get-started"
                      href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS)}
                      >${this.localize.term("contentStudio_studioConnectAi")}</uui-button
                    >
                  </li>
                  <li>
                    <div>
                      <strong>${this.localize.term("contentStudio_studioCreateFirstPage")}</strong>
                      <span>${this.localize.term("contentStudio_studioTaskCreateBody")}</span>
                    </div>
                  </li>
                </ol>
              </uui-box>
            `
          : nothing}

        <nav class="tasks" aria-label=${this.localize.term("contentStudio_studioOverviewTagline")}>
          ${TASKS.map(
            (task) => html`<a class="task" data-testid=${`cs-studio-task-${task.id}`} href=${this.#hrefForAlias(task.alias)}>
              <uui-icon name=${task.icon} aria-hidden="true"></uui-icon>
              <strong>${this.localize.term(task.titleKey)}</strong>
              <span>${this.localize.term(task.bodyKey)}</span>
              ${needsAi && task.usesAi
                ? html`<em>${this.localize.term("contentStudio_studioAiNotReady")}</em>`
                : nothing}
            </a>`,
          )}
        </nav>

        <section class="metrics" aria-label=${this.localize.term("contentStudio_studioReadinessTitle")}>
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
                ? "—"
                : (formatScore(health.averageOverallScore) ?? "—")
              : "—",
            !health
              ? this.localize.term("contentStudio_studioHealthUnavailable")
              : health.insufficientEvidence || health.averageOverallScore == null
                ? this.localize.term("contentStudio_studioHealthNotEnough")
                : this.localize.term("contentStudio_healthWebsiteScoreHint"),
          )}
          ${this._knowledgeCount === undefined
            ? nothing
            : this.#metric(
                this.localize.term("contentStudio_studioKnowledgeReady"),
                String(this._knowledgeCount),
                this.localize.term("contentStudio_studioKnowledgeReadyHint"),
              )}
        </section>

        ${servicesFailed ? html`<p class="muted">${this.localize.term("contentStudio_studioSetupUnavailable")}</p>` : nothing}

        <uui-box headline=${this.localize.term("contentStudio_studioSetupTitle")}>
          ${suggestions.length
            ? html`<ul class="actions">
                ${suggestions.map(
                  (action) => html`<li>
                    <a href=${action.href}>
                      <strong>${this.localize.term(action.titleKey)}</strong>
                      <span>${this.localize.term(action.bodyKey)}</span>
                    </a>
                  </li>`,
                )}
              </ul>`
            : servicesFailed
              ? nothing
              : html`<p class="muted">${this.localize.term("contentStudio_studioSetupComplete")}</p>`}
          <a class="setup-link" data-testid="cs-studio-review-setup" href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS)}
            >${this.localize.term("contentStudio_studioReviewSetup")}</a
          >
        </uui-box>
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
        font-size: var(--uui-type-h3-size);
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

      .start {
        margin: 0;
        padding: 0;
        list-style: none;
        counter-reset: start;
      }

      .start li {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-3) 0;
        counter-increment: start;
      }

      .start li::before {
        content: counter(start);
        display: grid;
        place-items: center;
        flex: 0 0 2rem;
        height: 2rem;
        border-radius: 50%;
        border: 1px solid var(--uui-color-border);
        font-weight: 700;
      }

      .start li + li {
        color: var(--uui-color-text-alt);
      }

      .start div {
        flex: 1;
        display: flex;
        flex-direction: column;
        gap: 2px;
      }

      .tasks {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(210px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .task {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        padding: var(--uui-size-space-5);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: var(--uui-color-text);
        text-decoration: none;
      }

      .task:hover,
      .task:focus-visible {
        border-color: var(--uui-color-interactive);
      }

      .task uui-icon {
        font-size: var(--uui-type-h4-size);
        color: var(--uui-color-interactive);
      }

      .task span,
      .task em {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .actions {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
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

      .setup-link {
        display: inline-block;
        margin-top: var(--uui-size-space-4);
        color: var(--uui-color-interactive);
      }

      .muted {
        color: var(--uui-color-text-alt);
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
