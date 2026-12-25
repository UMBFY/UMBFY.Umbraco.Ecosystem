import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import {
  fetchBusinessDiscoveryProposals,
  type BusinessDiscoveryProposalSummaryView,
} from "../../api/content-studio-business-discovery.api.js";
import {
  fetchBusinessProfiles,
  fetchKnowledgeSources,
  type KnowledgeSourceView,
} from "../../api/content-studio-business-profiles.api.js";
import {
  cancelGenerationJob,
  fetchGenerationJobs,
  isCancellableJobState,
  type GenerationJobListView,
  type GenerationJobView,
} from "../../api/content-studio-jobs.api.js";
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
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../../modals/proposal-review.modal.token.js";
import {
  DestinationRequestGate,
  STUDIO_PAGE_SIZE,
  filterKnowledgeSourcesForStudioScope,
  isSharedProfileKnowledgeSource,
  isWebsiteSharedKnowledgeSource,
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
  studioCultureListQuery,
  studioScopeKey,
  type StudioCultureFilter,
} from "./studio-destination.shared.js";
import {
  jobTypeTerm,
  InventoryItemNameCache,
  activityIsPartiallyAvailable,
  activitySectionFromError,
  activitySectionFromItems,
  formatRecordedUsage,
  isValidProposalId,
  type ActivitySectionStatus,
} from "./content-studio-activity-workspace.helpers.js";
import { resolveContentDisplayName } from "./content-studio-ai-workspace.helpers.js";
import { discoveryProposalStateLabel } from "../discovery/discovery-display.helpers.js";
import { knowledgeStatusLabel } from "../knowledge/knowledge-display.helpers.js";
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import { contentStudioSelectStyles } from "../../ui/select.js";
import "../../ui/content-studio-pager.element.js";
import { languageName } from "../requests/content-requests.shared.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

const SECTION_ERROR_TERMS: Record<
  Extract<ActivitySectionStatus["kind"], "unauthorized" | "forbidden" | "failed" | "unavailable">,
  string
> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_activitySectionFailed",
  unavailable: "contentStudio_activitySectionUnavailable",
};

const JOB_STATE_TERMS: Record<string, string> = {
  Queued: "contentStudio_aiStudioJobQueued",
  Running: "contentStudio_aiStudioJobRunning",
  Completed: "contentStudio_aiStudioJobCompleted",
  Failed: "contentStudio_aiStudioJobFailed",
  Cancelled: "contentStudio_aiStudioJobCancelled",
};

const JOB_STATE_COLORS: Record<string, "positive" | "warning" | "danger"> = {
  Running: "warning",
  Completed: "positive",
  Failed: "danger",
};

/** Field setup and the business profile are not about one page, so the server names no page for them. */
const isAboutPage = (job: GenerationJobView): boolean =>
  job.jobType !== "field-mapping" && !!job.contentKey && !/^[0-]+$/.test(job.contentKey);

@customElement("umbfy-content-studio-activity-workspace")
export class ContentStudioActivityWorkspaceElement extends UmbLitElement {
  @state() private _snapshot?: StudioSnapshot;
  @state() private _loading = true;
  @state() private _jobState = "";
  @state() private _skip = 0;
  @state() private _jobs?: GenerationJobListView;
  @state() private _contentNames: Record<string, string> = {};
  @state() private _sources: KnowledgeSourceView[] = [];
  @state() private _discovery: BusinessDiscoveryProposalSummaryView[] = [];
  @state() private _jobsStatus: ActivitySectionStatus = { kind: "idle" };
  @state() private _knowledgeStatus: ActivitySectionStatus = { kind: "idle" };
  @state() private _discoveryStatus: ActivitySectionStatus = { kind: "idle" };
  @state() private _busyId?: string;
  @state() private _cancelError?: ContentStudioRequestErrorKind;

  #loadKey = "";
  #studio?: ContentStudioStudioContext;
  #gate = new DestinationRequestGate();
  #names = new InventoryItemNameCache();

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
    this._jobs = undefined;
    this._contentNames = {};
    this.#names.clear();
    this._sources = [];
    this._discovery = [];
    this._jobsStatus = { kind: "idle" };
    this._knowledgeStatus = { kind: "idle" };
    this._discoveryStatus = { kind: "idle" };
    this._busyId = undefined;
    this._cancelError = undefined;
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

  #cultureFilter(): StudioCultureFilter {
    const snap = this._snapshot;
    return studioCultureFilterFromSelection(
      resolveCultureSelectionState({
        culturesFailed: snap?.culturesFailed,
        cultures: snap?.cultures,
        selectedCulture: snap?.selectedCulture,
      }),
      snap?.selectedCulture,
    );
  }

  async #load(): Promise<void> {
    const snap = this._snapshot;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    if (snap?.websitesFailed || !snap?.selectedSiteRootKey) {
      if (!req.isCurrent()) return;
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    const cultureFilter = this.#cultureFilter();
    if (cultureFilter.kind === "unresolved") {
      if (!req.isCurrent()) return;
      this.#clearScopeResults();
      this._jobsStatus = { kind: "unavailable" };
      this._knowledgeStatus = { kind: "unavailable" };
      this._discoveryStatus = { kind: "unavailable" };
      this._loading = false;
      return;
    }

    this._loading = true;
    this._cancelError = undefined;
    this._jobsStatus = { kind: "loading" };
    this._knowledgeStatus = { kind: "loading" };
    this._discoveryStatus = { kind: "loading" };

    const siteRootKey = snap.selectedSiteRootKey;
    const cultureQuery = studioCultureListQuery(cultureFilter);

    try {
      const jobs = await fetchGenerationJobs(
        () => this.#authConfig(),
        {
          siteRootKey,
          state: this._jobState || undefined,
          ...cultureQuery,
          skip: this._skip,
          take: STUDIO_PAGE_SIZE,
        },
        req.signal,
      );
      if (!req.isCurrent()) return;
      this._jobs = jobs;
      this._jobsStatus = activitySectionFromItems(jobs.items.length);

      await this.#names.resolveMissing(
        jobs.items.filter(isAboutPage).map((j) => j.contentKey),
        () => this.#authConfig(),
        cultureFilter.kind === "culture" ? cultureFilter.culture : undefined,
        req.signal,
        () => req.isCurrent(),
      );
      if (!req.isCurrent()) return;
      this._contentNames = this.#names.snapshot();
    } catch (error) {
      if (!req.isCurrent()) return;
      this._jobs = undefined;
      this._jobsStatus = activitySectionFromError(requestErrorKind(error));
    }

    try {
      const profiles = await fetchBusinessProfiles(() => this.#authConfig(), req.signal);
      if (!req.isCurrent()) return;
      const profile = profiles.find((p) => p.assignments?.some((a) => a.siteRootKey === siteRootKey));
      if (!profile) {
        if (!req.isCurrent()) return;
        this._sources = [];
        this._discovery = [];
        this._knowledgeStatus = { kind: "empty" };
        this._discoveryStatus = { kind: "empty" };
      } else {
        const knowledgePromise = (async (): Promise<void> => {
          try {
            const sources = await fetchKnowledgeSources(profile.id, () => this.#authConfig(), req.signal);
            if (!req.isCurrent()) return;
            // Knowledge list API is profile-scoped; apply authoritative Studio site+culture filter client-side
            // and label shared (profile / website-invariant) rows distinctly from culture-specific rows.
            const scoped = filterKnowledgeSourcesForStudioScope(
              sources,
              siteRootKey,
              undefined,
              cultureFilter,
            );
            this._sources = scoped;
            this._knowledgeStatus = activitySectionFromItems(scoped.length);
            await this.#names.resolveMissing(
              scoped.flatMap((s) => (s.contentKey && !s.displayLabel ? [s.contentKey] : [])),
              () => this.#authConfig(),
              cultureFilter.kind === "culture" ? cultureFilter.culture : undefined,
              req.signal,
              () => req.isCurrent(),
            );
            if (req.isCurrent()) this._contentNames = this.#names.snapshot();
          } catch (error) {
            if (!req.isCurrent()) return;
            this._sources = [];
            this._knowledgeStatus = activitySectionFromError(requestErrorKind(error));
          }
        })();

        const discoveryPromise = (async (): Promise<void> => {
          try {
            const discovery = await fetchBusinessDiscoveryProposals(
              profile.id,
              {
                siteRootKey,
                ...cultureQuery,
                take: 10,
              },
              () => this.#authConfig(),
              req.signal,
            );
            if (!req.isCurrent()) return;
            // Defense in depth: never render discovery rows from another website.
            const items = discovery.items.filter((p) => p.siteRootKey === siteRootKey);
            this._discovery = items;
            this._discoveryStatus = activitySectionFromItems(items.length);
          } catch (error) {
            if (!req.isCurrent()) return;
            this._discovery = [];
            this._discoveryStatus = activitySectionFromError(requestErrorKind(error));
          }
        })();

        await Promise.all([knowledgePromise, discoveryPromise]);
      }
    } catch (error) {
      if (!req.isCurrent()) return;
      this._sources = [];
      this._discovery = [];
      const status = activitySectionFromError(requestErrorKind(error));
      this._knowledgeStatus = status;
      this._discoveryStatus = status;
    } finally {
      // Avoid return-in-finally (eslint no-unsafe-finally); only clear loading for the current request.
      if (req.isCurrent()) this._loading = false;
    }
  }

  async #cancel(job: GenerationJobView): Promise<void> {
    if (!isCancellableJobState(job.state, job.cancelRequested)) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busyId = job.id;
    this._cancelError = undefined;
    try {
      await cancelGenerationJob(() => this.#authConfig(), job.id, req.signal);
      if (!req.isCurrent()) return;
      this._busyId = undefined;
      // #load begins a new gate; clear busy before so a superseded cancel cannot leave the button stuck.
      await this.#load();
    } catch (error) {
      if (!req.isCurrent()) return;
      this._cancelError = requestErrorKind(error);
    } finally {
      if (this._busyId === job.id) this._busyId = undefined;
    }
  }

  async #openProposal(proposalId: string): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modalManager
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId } })
      ?.onSubmit()
      .catch(() => undefined);
  }

  #usageLabel(job: GenerationJobView): string {
    const usage = formatRecordedUsage({
      actualUsage: job.actualUsage,
      estimatedUsage: job.estimatedUsage,
      usageEstimated: job.usageEstimated,
    });
    if (usage.kind === "recorded") {
      return this.localize.number(usage.value);
    }
    if (usage.kind === "estimated") {
      return this.localize.term("contentStudio_activityUsageEstimated", this.localize.number(usage.value));
    }
    return this.localize.term("contentStudio_activityUsageUnavailable");
  }

  #jobStateLabel(state: string): string {
    const term = JOB_STATE_TERMS[state];
    return term ? this.localize.term(term) : state;
  }

  #sourceName(source: KnowledgeSourceView): string {
    if (source.displayLabel) return source.displayLabel;
    if (source.contentKey) return resolveContentDisplayName(source.contentKey, this._contentNames);
    const text = source.manualText?.trim() ?? "";
    return text.length > 60 ? `${text.slice(0, 60)}…` : text || this.localize.term("contentStudio_biFormText");
  }

  #sourceScopeHint(source: KnowledgeSourceView): string | undefined {
    if (isSharedProfileKnowledgeSource(source)) {
      return this.localize.term("contentStudio_knowledgeScopeProfileShared");
    }
    if (isWebsiteSharedKnowledgeSource(source)) {
      return this.localize.term("contentStudio_knowledgeScopeWebsiteShared");
    }
    return undefined;
  }

  #renderSectionStatus(status: ActivitySectionStatus, emptyTerm: string) {
    if (status.kind === "loading") {
      return html`<div class="status" data-testid="cs-activity-section-loading"><uui-loader></uui-loader></div>`;
    }
    if (status.kind === "empty") {
      return html`<p class="empty" data-testid="cs-activity-section-empty">${this.localize.term(emptyTerm)}</p>`;
    }
    if (
      status.kind === "unauthorized" ||
      status.kind === "forbidden" ||
      status.kind === "failed" ||
      status.kind === "unavailable"
    ) {
      return html`
        <div class="status" role="alert" data-testid=${`cs-activity-section-${status.kind}`}>
          <span>${this.localize.term(SECTION_ERROR_TERMS[status.kind])}</span>
          ${status.kind !== "unavailable"
            ? html`<uui-button look="secondary" @click=${() => void this.#load()}
                >${this.localize.term("contentStudio_statusRetry")}</uui-button
              >`
            : nothing}
        </div>
      `;
    }
    return nothing;
  }

  override render() {
    return html`
      <div class="page" data-testid="cs-activity-workspace">
        ${pageHeader(
          this.localize.term("contentStudio_activityWorkspaceTitle"),
          this.localize.term("contentStudio_activityWorkspaceTagline"),
        )}
        ${this.#renderBody()}
      </div>
    `;
  }

  #renderBody() {
    if (this._snapshot?.loading || (this._loading && this._jobsStatus.kind === "idle")) {
      return html`<div class="status" data-testid="cs-activity-loading"><uui-loader></uui-loader></div>`;
    }
    if (this._snapshot?.websitesFailed || !this._snapshot?.selectedSiteRootKey) {
      return html`<uui-box data-testid="cs-activity-needs-website"
        ><p>${this.localize.term("contentStudio_activityNeedsWebsite")}</p></uui-box
      >`;
    }
    if (this.#cultureFilter().kind === "unresolved") {
      return html`<uui-box data-testid="cs-activity-needs-culture"
        ><p>${this.localize.term("contentStudio_activityNeedsCulture")}</p></uui-box
      >`;
    }

    const partial = activityIsPartiallyAvailable(
      this._jobsStatus,
      this._knowledgeStatus,
      this._discoveryStatus,
    );

    return html`
      ${partial
        ? html`<div class="banner" role="status" data-testid="cs-activity-partial">
            ${this.localize.term("contentStudio_activityPartialAvailable")}
          </div>`
        : nothing}
      ${this._cancelError
        ? html`<div class="status" role="alert" data-testid="cs-activity-cancel-error">
            <span>${this.localize.term(ERROR_TERMS[this._cancelError])}</span>
          </div>`
        : nothing}

      <div class="filters">
        <label>
          <span>${this.localize.term("contentStudio_aiStudioJobStatus")}</span>
          <select
            @change=${(e: Event) => {
              this._jobState = (e.target as HTMLSelectElement).value;
              this._skip = 0;
              void this.#load();
            }}
          >
            <option value="" .selected=${this._jobState === ""}>${this.localize.term("contentStudio_inventoryFilterAll")}</option>
            <option value="Queued" .selected=${this._jobState === "Queued"}>${this.localize.term("contentStudio_aiStudioJobQueued")}</option>
            <option value="Running" .selected=${this._jobState === "Running"}>${this.localize.term("contentStudio_aiStudioJobRunning")}</option>
            <option value="Completed" .selected=${this._jobState === "Completed"}>${this.localize.term("contentStudio_aiStudioJobCompleted")}</option>
            <option value="Failed" .selected=${this._jobState === "Failed"}>${this.localize.term("contentStudio_aiStudioJobFailed")}</option>
            <option value="Cancelled" .selected=${this._jobState === "Cancelled"}>${this.localize.term("contentStudio_aiStudioJobCancelled")}</option>
          </select>
        </label>
      </div>

      <uui-box headline=${this.localize.term("contentStudio_activityGenerationJobs")}>
        ${this._jobsStatus.kind === "ready" && this._jobs
          ? html`
              <div class="scroll">
                <table class="table" data-testid="cs-activity-jobs-table">
                  <thead>
                    <tr>
                      <th scope="col">${this.localize.term("contentStudio_activityColWork")}</th>
                      <th scope="col">${this.localize.term("contentStudio_aiStudioJobStatus")}</th>
                      <th scope="col">${this.localize.term("contentStudio_activityColStarted")}</th>
                      <th scope="col">${this.localize.term("contentStudio_activityColUsage")}</th>
                      <th scope="col">
                        <span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span>
                      </th>
                    </tr>
                  </thead>
                  <tbody>
                    ${this._jobs.items.map((job) => this.#renderJobRow(job))}
                  </tbody>
                </table>
              </div>
              <umbfy-content-studio-pager
                .list=${this._jobs}
                @skip=${(e: CustomEvent<number>) => {
                  this._skip = e.detail;
                  void this.#load();
                }}
              ></umbfy-content-studio-pager>
            `
          : this.#renderSectionStatus(this._jobsStatus, "contentStudio_activityNoJobs")}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_activityKnowledge")}>
        ${this._knowledgeStatus.kind === "ready"
          ? html`<ul class="list" data-testid="cs-activity-knowledge-list">
              ${this._sources.map(
                (s) => html`<li data-testid=${`cs-activity-source-${s.id}`}>
                  <strong>${this.#sourceName(s)}</strong>
                  ${this.#sourceScopeHint(s)
                    ? html`<span class="scope" data-testid="cs-activity-source-scope"
                        >${this.#sourceScopeHint(s)}</span
                      >`
                    : nothing}
                  <span class="meta">${knowledgeStatusLabel((key) => this.localize.term(key), s.status)}${s.extractedUtc
                      ? ` · ${this.localize.date(s.extractedUtc, { dateStyle: "medium", timeStyle: "short" })}`
                      : ""}</span>
                  ${s.lastError ? html`<span class="failure">${s.lastError}</span>` : nothing}
                </li>`,
              )}
            </ul>`
          : this.#renderSectionStatus(this._knowledgeStatus, "contentStudio_activityNoKnowledge")}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_activityDiscovery")}>
        ${this._discoveryStatus.kind === "ready"
          ? html`<ul class="list" data-testid="cs-activity-discovery-list">
              ${this._discovery.map(
                (p) => html`<li data-testid=${`cs-activity-discovery-${p.id}`}>
                  <strong>${discoveryProposalStateLabel((key) => this.localize.term(key), p.state)}</strong>
                  <span class="meta"
                    >${[
                      languageName(p.culture, this.localize.lang()) ||
                        this.localize.term("contentStudio_knowledgeScopeWebsiteShared"),
                      this.localize.term("contentStudio_activityDiscoveryItems", String(p.itemCount)),
                      this.localize.date(p.createdUtc, { dateStyle: "medium", timeStyle: "short" }),
                    ].join(" · ")}</span
                  >
                </li>`,
              )}
            </ul>`
          : this.#renderSectionStatus(this._discoveryStatus, "contentStudio_activityNoDiscovery")}
      </uui-box>
    `;
  }

  #renderJobRow(job: GenerationJobView) {
    const cancellable = isCancellableJobState(job.state, job.cancelRequested);
    const isSetup = !isAboutPage(job);
    const page = isSetup
      ? this.localize.term(jobTypeTerm(job.jobType))
      : resolveContentDisplayName(job.contentKey, this._contentNames);
    return html`<tr data-testid=${`cs-activity-job-${job.id}`}>
      <td class="name">
        <strong>${page}</strong>
        <span class="sub-line"
          >${[isSetup ? "" : this.localize.term(jobTypeTerm(job.jobType)), languageName(job.culture, this.localize.lang())]
            .filter(Boolean)
            .join(" · ")}</span
        >
        ${job.failureMessage && job.state !== "Cancelled" ? html`<span class="failure">${job.failureMessage}</span>` : nothing}
      </td>
      <td>
        <uui-tag look="secondary" color=${JOB_STATE_COLORS[job.state] ?? "default"}
          >${this.#jobStateLabel(job.state)}</uui-tag
        >
      </td>
      <td>${this.localize.date(job.createdUtc, { dateStyle: "medium", timeStyle: "short" })}</td>
      <td data-testid="cs-activity-usage">
        ${this.#usageLabel(job)}
        <span class="sub-line">${job.modelId}</span>
      </td>
      <td class="actions">
        ${cancellable
          ? html`<uui-button
              look="secondary"
              compact
              .disabled=${this._busyId === job.id}
              @click=${() => void this.#cancel(job)}
              >${this.localize.term("contentStudio_activityCancelJob")}</uui-button
            >`
          : nothing}
        ${job.state === "Completed" && isValidProposalId(job.proposalId)
          ? html`<uui-button
              look="secondary"
              compact
              label=${`${this.localize.term("contentStudio_activityOpenProposal")}: ${page}`}
              @click=${() => void this.#openProposal(job.proposalId)}
              >${this.localize.term("contentStudio_activityOpenProposal")}</uui-button
            >`
          : nothing}
      </td>
    </tr>`;
  }

  static override styles = [
    UmbTextStyles,
    contentStudioPageStyles,
    contentStudioSelectStyles,
    css`
      .banner {
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface-alt);
      }

      .status {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
      }

      .list {
        list-style: none;
        margin: 0;
        padding: 0;
      }

      .list li {
        display: grid;
        gap: var(--uui-size-space-1);
        padding: var(--uui-size-space-3) 0;
      }

      .list li + li {
        border-top: 1px solid var(--uui-color-divider-standalone);
      }

      .meta,
      .scope {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .failure {
        display: block;
        color: var(--uui-color-danger-standalone);
        font-size: var(--uui-type-small-size);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-activity-workspace": ContentStudioActivityWorkspaceElement;
  }
}

export default ContentStudioActivityWorkspaceElement;
export { ContentStudioActivityWorkspaceElement as element };
