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
  type BusinessProfileView,
  type KnowledgeSourceView,
} from "../../api/content-studio-business-profiles.api.js";
import { fetchContentStudioInventoryItem } from "../../api/content-studio-intelligence.api.js";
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
import { DestinationRequestGate, STUDIO_PAGE_SIZE, studioScopeKey } from "./studio-destination.shared.js";
import {
  formatRecordedUsage,
  isValidProposalId,
  resolveContentDisplayName,
} from "./content-studio-ai-workspace.helpers.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

const JOB_STATE_TERMS: Record<string, string> = {
  Queued: "contentStudio_aiStudioJobQueued",
  Running: "contentStudio_aiStudioJobRunning",
  Completed: "contentStudio_aiStudioJobCompleted",
  Failed: "contentStudio_aiStudioJobFailed",
  Cancelled: "contentStudio_aiStudioJobCancelled",
};

@customElement("umbfy-content-studio-activity-workspace")
export class ContentStudioActivityWorkspaceElement extends UmbLitElement {
  @state() private _snapshot?: StudioSnapshot;
  @state() private _loading = true;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _jobState = "";
  @state() private _skip = 0;
  @state() private _jobs?: GenerationJobListView;
  @state() private _contentNames: Record<string, string> = {};
  @state() private _sources: KnowledgeSourceView[] = [];
  @state() private _discovery: BusinessDiscoveryProposalSummaryView[] = [];
  @state() private _profile?: BusinessProfileView;
  @state() private _busyId?: string;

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
    this._sources = [];
    this._discovery = [];
    this._profile = undefined;
    this._error = undefined;
    this._busyId = undefined;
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
    const snap = this._snapshot;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    if (snap?.websitesFailed || !snap?.selectedSiteRootKey) {
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    this._loading = true;
    this._error = undefined;
    const siteRootKey = snap.selectedSiteRootKey;

    try {
      const jobs = await fetchGenerationJobs(
        () => this.#authConfig(),
        {
          siteRootKey,
          state: this._jobState || undefined,
          skip: this._skip,
          take: STUDIO_PAGE_SIZE,
        },
        req.signal,
      );
      if (!req.isCurrent()) return;
      this._jobs = jobs;

      const names: Record<string, string> = { ...this._contentNames };
      await Promise.all(
        jobs.items.map(async (job) => {
          if (!job.contentKey || names[job.contentKey]) return;
          try {
            const inventory = await fetchContentStudioInventoryItem(
              () => this.#authConfig(),
              job.contentKey,
              job.culture || undefined,
              req.signal,
            );
            if (!req.isCurrent()) return;
            names[job.contentKey] = inventory.name;
          } catch {
            // GUID fallback when unauthorized.
          }
        }),
      );
      if (!req.isCurrent()) return;
      this._contentNames = names;

      try {
        const profiles = await fetchBusinessProfiles(() => this.#authConfig(), req.signal);
        if (!req.isCurrent()) return;
        const profile = profiles.find((p) => p.assignments?.some((a) => a.siteRootKey === siteRootKey));
        this._profile = profile;
        if (profile) {
          const [sources, discovery] = await Promise.all([
            fetchKnowledgeSources(profile.id, () => this.#authConfig(), req.signal).catch(
              () => [] as KnowledgeSourceView[],
            ),
            fetchBusinessDiscoveryProposals(
              profile.id,
              { take: 10 },
              () => this.#authConfig(),
              req.signal,
            ).catch(() => ({ items: [], total: 0, skip: 0, take: 10 })),
          ]);
          if (!req.isCurrent()) return;
          this._sources = sources.filter((s) => s.siteRootKey === siteRootKey);
          this._discovery = discovery.items;
        }
      } catch {
        // Activity still useful without BI profile.
        this._sources = [];
        this._discovery = [];
      }

      this._loading = false;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      this._jobs = undefined;
      this._loading = false;
    }
  }

  async #cancel(job: GenerationJobView): Promise<void> {
    if (!isCancellableJobState(job.state, job.cancelRequested)) return;
    this._busyId = job.id;
    try {
      await cancelGenerationJob(() => this.#authConfig(), job.id);
      await this.#load();
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busyId = undefined;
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
      return `${this.localize.term("contentStudio_activityUsageRecorded")}: ${usage.value}`;
    }
    if (usage.kind === "estimated") {
      return `${this.localize.term("contentStudio_activityUsageEstimated")}: ${usage.value}`;
    }
    return this.localize.term("contentStudio_activityUsageUnavailable");
  }

  #jobStateLabel(state: string): string {
    const term = JOB_STATE_TERMS[state];
    return term ? this.localize.term(term) : state;
  }

  override render() {
    return html`
      <div class="page" data-testid="cs-activity-workspace">
        <header class="header">
          <h1>${this.localize.term("contentStudio_activityWorkspaceTitle")}</h1>
          <p>${this.localize.term("contentStudio_activityWorkspaceTagline")}</p>
        </header>
        ${this.#renderBody()}
      </div>
    `;
  }

  #renderBody() {
    if (this._snapshot?.loading || (this._loading && !this._jobs && !this._error)) {
      return html`<div class="status"><uui-loader></uui-loader></div>`;
    }
    if (this._snapshot?.websitesFailed || !this._snapshot?.selectedSiteRootKey) {
      return html`<uui-box><p>${this.localize.term("contentStudio_activityNeedsWebsite")}</p></uui-box>`;
    }
    if (this._error) {
      return html`
        <div class="status" role="alert">
          <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
          <uui-button look="secondary" @click=${() => void this.#load()}
            >${this.localize.term("contentStudio_statusRetry")}</uui-button
          >
        </div>
      `;
    }

    return html`
      <div class="filters">
        <label>
          <span>${this.localize.term("contentStudio_aiStudioJobStatus")}</span>
          <select
            .value=${this._jobState}
            @change=${(e: Event) => {
              this._jobState = (e.target as HTMLSelectElement).value;
              this._skip = 0;
              void this.#load();
            }}
          >
            <option value="">${this.localize.term("contentStudio_inventoryFilterAll")}</option>
            <option value="Queued">${this.localize.term("contentStudio_aiStudioJobQueued")}</option>
            <option value="Running">${this.localize.term("contentStudio_aiStudioJobRunning")}</option>
            <option value="Completed">${this.localize.term("contentStudio_aiStudioJobCompleted")}</option>
            <option value="Failed">${this.localize.term("contentStudio_aiStudioJobFailed")}</option>
            <option value="Cancelled">${this.localize.term("contentStudio_aiStudioJobCancelled")}</option>
          </select>
        </label>
      </div>

      <uui-box headline=${this.localize.term("contentStudio_activityGenerationJobs")}>
        ${!this._jobs?.items.length
          ? html`<p class="empty">${this.localize.term("contentStudio_activityNoJobs")}</p>`
          : html`
              <table class="table">
                <thead>
                  <tr>
                    <th scope="col">${this.localize.term("contentStudio_proposalsContentName")}</th>
                    <th scope="col">${this.localize.term("contentStudio_aiStudioJobStatus")}</th>
                    <th scope="col">${this.localize.term("contentStudio_aiStudioConnection")}</th>
                    <th scope="col">${this.localize.term("contentStudio_activityUsageRecorded")}</th>
                    <th scope="col"></th>
                  </tr>
                </thead>
                <tbody>
                  ${this._jobs.items.map((job) => this.#renderJobRow(job))}
                </tbody>
              </table>
            `}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_activityKnowledge")}>
        ${!this._sources.length
          ? html`<p class="empty">${this.localize.term("contentStudio_activityNoKnowledge")}</p>`
          : html`<ul class="list">
              ${this._sources.map(
                (s) => html`<li data-testid=${`cs-activity-source-${s.id}`}>
                  <strong>${s.displayLabel || s.id}</strong>
                  <span class="meta">${s.status}${s.extractedUtc ? ` · ${s.extractedUtc}` : ""}</span>
                  ${s.lastError ? html`<span class="failure">${s.lastError}</span>` : nothing}
                </li>`,
              )}
            </ul>`}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_activityDiscovery")}>
        ${!this._discovery.length
          ? html`<p class="empty">${this.localize.term("contentStudio_biDiscoveryNoProposals")}</p>`
          : html`<ul class="list">
              ${this._discovery.map(
                (p) => html`<li>
                  <strong>${p.state}</strong>
                  <span class="meta"
                    >${p.culture || "—"} · ${p.itemCount} · ${p.createdUtc}</span
                  >
                </li>`,
              )}
            </ul>`}
      </uui-box>
    `;
  }

  #renderJobRow(job: GenerationJobView) {
    const cancellable = isCancellableJobState(job.state, job.cancelRequested);
    return html`<tr data-testid=${`cs-activity-job-${job.id}`}>
      <td>${resolveContentDisplayName(job.contentKey, this._contentNames)}</td>
      <td>
        ${this.#jobStateLabel(job.state)}
        ${job.failureMessage ? html`<div class="failure">${job.failureMessage}</div>` : nothing}
      </td>
      <td>
        <div>${job.providerId || "—"}</div>
        <div class="meta">${job.modelId || "—"}</div>
      </td>
      <td>${this.#usageLabel(job)}</td>
      <td class="actions">
        ${cancellable
          ? html`<uui-button
              look="secondary"
              .disabled=${this._busyId === job.id}
              @click=${() => void this.#cancel(job)}
              >${this.localize.term("contentStudio_activityCancelJob")}</uui-button
            >`
          : nothing}
        ${job.state === "Completed" && isValidProposalId(job.proposalId)
          ? html`<uui-button look="secondary" @click=${() => void this.#openProposal(job.proposalId)}
              >${this.localize.term("contentStudio_activityOpenProposal")}</uui-button
            >`
          : nothing}
      </td>
    </tr>`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }
      .page {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-6);
      }
      .header h1 {
        margin: 0;
        font-size: var(--uui-font-size-7);
      }
      .header p,
      .meta,
      .empty {
        color: var(--uui-color-text-alt);
      }
      .filters,
      .status,
      .actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: center;
      }
      .table {
        width: 100%;
        border-collapse: collapse;
      }
      .table th,
      .table td {
        text-align: left;
        padding: var(--uui-size-space-2);
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: top;
      }
      .list {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }
      .list li {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
      }
      .failure {
        color: var(--uui-color-danger-standalone);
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
