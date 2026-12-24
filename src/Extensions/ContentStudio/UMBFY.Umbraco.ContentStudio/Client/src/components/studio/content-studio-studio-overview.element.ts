import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import {
  CONTENT_STUDIO_SECTION_PATH,
  CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS,
  CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
  CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
  CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
  CONTENT_STUDIO_VIEW_CREATE_PAGE_ALIAS,
  CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
  CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
  CONTENT_STUDIO_VIEW_ONBOARDING_ALIAS,
  CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS,
  CONTENT_STUDIO_VIEW_AI_CONNECTORS_ALIAS,
  CONTENT_STUDIO_NAV_ITEMS,
} from "../../constants.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import {
  fetchContentStudioInventoryItem,
  fetchContentStudioOverview,
  type ContentStudioOverview,
} from "../../api/content-studio-intelligence.api.js";
import { fetchContentHealthSummary, formatScore } from "../../api/content-studio-health.api.js";
import { fetchGenerationJobs } from "../../api/content-studio-jobs.api.js";
import { fetchProposals, type ProposalListView } from "../../api/content-studio-proposals.api.js";
import { fetchKnowledgeSources } from "../../api/content-studio-business-profiles.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../../modals/proposal-review.modal.token.js";
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import { announceRequestChange, onRequestChange } from "../requests/content-requests.shared.js";
import {
  proposalContentDisplayName,
  resolveProposalContentNames,
  reviewKindTerm,
} from "./content-studio-proposals-workspace.helpers.js";
import { buildStudioSetupActions } from "./studio-setup-actions.js";
import {
  DestinationRequestGate,
  filterKnowledgeSourcesForStudioScope,
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
  studioCultureListQuery,
} from "./studio-destination.shared.js";
import "../plan/content-studio-plan.element.js";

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

  @state()
  private _waiting?: ProposalListView;

  @state()
  private _waitingNames = new Map<string, string>();

  @state()
  private _running = 0;

  #workGate = new DestinationRequestGate();
  #stopListening?: () => void;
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
        void this.#loadWork();
      });
    });
  }

  override connectedCallback() {
    super.connectedCallback();
    this.#stopListening = onRequestChange(() => void this.#loadWork());
  }

  override disconnectedCallback() {
    this.#stopListening?.();
    this.#workGate.abort();
    super.disconnectedCallback();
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

      // The overview counts every language. The same numbers as on Health & SEO need the chosen language.
      try {
        const health = await fetchContentHealthSummary(
          getConfig,
          { siteRootKey: snap?.selectedSiteRootKey, culture: snap?.selectedCulture },
          signal,
        );
        if (!signal?.aborted && studio?.getGeneration() === generation) {
          this._overview = { ...overview, health };
        }
      } catch {
        // Extra on this screen: the numbers of the overview stay, or none are shown.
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
        connectors: CONTENT_STUDIO_VIEW_AI_CONNECTORS_ALIAS,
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
        ${pageHeader(
          this.localize.term("contentStudio_studioOverviewTitle"),
          this.localize.term("contentStudio_studioOverviewIntro"),
        )}
        <umbfy-content-studio-plan topic="all"></umbfy-content-studio-plan>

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

        ${this.#renderWork()}

        <h2>${this.localize.term("contentStudio_studioOverviewTagline")}</h2>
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

        <h2>${this.localize.term("contentStudio_studioReadinessTitle")}</h2>
        <section class="facts" aria-label=${this.localize.term("contentStudio_studioReadinessTitle")}>
          ${overview
            ? this.#fact(
                this.localize.number(overview.inventoryTotal) + (overview.inventoryTruncated ? "+" : ""),
                this.localize.term("contentStudio_overviewInventory"),
                CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
              )
            : nothing}
          ${health
            ? this.#fact(
                String(health.pagesNeedingImprovement),
                this.localize.term("contentStudio_healthNeedsImprovement"),
                CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
              )
            : nothing}
          ${health && !health.insufficientEvidence && health.averageOverallScore != null
            ? this.#fact(
                formatScore(health.averageOverallScore) ?? "—",
                this.localize.term("contentStudio_healthWebsiteScore"),
                CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
              )
            : nothing}
          ${this._knowledgeCount === undefined
            ? nothing
            : this.#fact(
                String(this._knowledgeCount),
                this.localize.term("contentStudio_studioKnowledgeReady"),
                CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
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

  #fact(value: string, label: string, alias: string) {
    return html`<a class="fact" href=${this.#hrefForAlias(alias)}><strong>${value}</strong><span>${label}</span></a>`;
  }

  /** What waits for this person, and what is still being made. */
  #renderWork() {
    const waiting = this._waiting;
    if (!waiting?.items.length && !this._running) return nothing;
    return html`<uui-box data-testid="cs-studio-work" headline=${this.localize.term("contentStudio_studioWorkTitle")}>
      ${this._running
        ? html`<a class="running" href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_ACTIVITY_ALIAS)}
            >${this.localize.term("contentStudio_studioWorkRunning", String(this._running))}</a
          >`
        : nothing}
      ${waiting?.items.length
        ? html`<ul class="waiting">
              ${waiting.items.map((item) => {
                const name = proposalContentDisplayName(item.contentKey, this._waitingNames);
                return html`<li>
                  <div>
                    <strong>${name}</strong>
                    <span class="sub-line"
                      >${this.localize.term(reviewKindTerm(item.reviewKind))} ·
                      ${this.localize.date(item.createdUtc, { dateStyle: "medium", timeStyle: "short" })}</span
                    >
                  </div>
                  <uui-button
                    look="primary"
                    compact
                    label=${`${this.localize.term("contentStudio_requestReview")}: ${name}`}
                    @click=${() => void this.#review(item.id)}
                    >${this.localize.term("contentStudio_requestReview")}</uui-button
                  >
                </li>`;
              })}
            </ul>
            ${waiting.total > waiting.items.length
              ? html`<a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS)}
                  >${this.localize.term("contentStudio_studioWorkAll", String(waiting.total))}</a
                >`
              : nothing}`
        : nothing}
    </uui-box>`;
  }

  async #review(proposalId: string) {
    const modals = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modals
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId } })
      .onSubmit()
      .catch(() => undefined);
    announceRequestChange();
  }

  /** Work is extra on this screen: when it cannot be read, the rest still shows. */
  async #loadWork(): Promise<void> {
    const snap = this._snapshot;
    const filter = studioCultureFilterFromSelection(
      resolveCultureSelectionState(snap ?? { culturesFailed: true, cultures: [] }),
      snap?.selectedCulture,
    );
    if (!snap?.selectedSiteRootKey || filter.kind === "unresolved") {
      this._waiting = undefined;
      this._running = 0;
      return;
    }
    const request = this.#workGate.begin(this.#studio?.createScopeSignal());
    const getConfig = () => this.#authConfig();
    const scope = { siteRootKey: snap.selectedSiteRootKey, ...studioCultureListQuery(filter) };
    const [waiting, queued, running] = await Promise.all([
      fetchProposals(getConfig, { ...scope, state: "ReadyForReview", take: 5 }, request.signal).catch(() => undefined),
      fetchGenerationJobs(getConfig, { ...scope, state: "Queued", take: 1 }, request.signal).catch(() => undefined),
      fetchGenerationJobs(getConfig, { ...scope, state: "Running", take: 1 }, request.signal).catch(() => undefined),
    ]);
    if (!request.isCurrent()) return;
    const names = await resolveProposalContentNames(
      (waiting?.items ?? []).map((item) => item.contentKey),
      async (key) =>
        (await fetchContentStudioInventoryItem(getConfig, key, snap.selectedCulture, request.signal)).name,
    );
    if (!request.isCurrent()) return;
    this._waitingNames = names;
    this._waiting = waiting;
    this._running = (queued?.total ?? 0) + (running?.total ?? 0);
  }

  static override styles = [
    UmbTextStyles,
    contentStudioPageStyles,
    css`
      h2 {
        margin: var(--uui-size-space-3) 0 0;
        font-size: var(--uui-type-h5-size);
      }

      .fact {
        color: var(--uui-color-text);
        text-decoration: none;
      }

      .fact:hover,
      .fact:focus-visible {
        border-color: var(--uui-color-interactive);
      }

      .waiting {
        margin: 0;
        padding: 0;
        list-style: none;
      }

      .waiting li {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-3) 0;
      }

      .waiting li + li {
        border-top: 1px solid var(--uui-color-divider-standalone);
      }

      .running {
        display: inline-block;
        margin-bottom: var(--uui-size-space-3);
      }

      uui-box a {
        color: var(--uui-color-interactive);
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
