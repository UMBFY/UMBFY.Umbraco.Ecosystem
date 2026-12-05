import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import { fetchAiConnections, type AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import {
  applyAcceptedBusinessDiscovery,
  applyBusinessDiscoveryDecisions,
  cancelBusinessDiscoveryJob,
  createBusinessDiscoveryIdempotencyKey,
  fetchBusinessDiscoveryProposal,
  fetchBusinessDiscoveryProposals,
  fetchBusinessDiscoveryScopes,
  isBulkAcceptEligibleSuggestion,
  isReviewableDiscoveryProposalState,
  pollBusinessDiscoveryJobUntilTerminal,
  preflightBusinessDiscovery,
  startBusinessDiscovery,
  type BusinessDiscoveryPreflightResult,
  type BusinessDiscoveryProposalSummaryView,
  type BusinessDiscoveryProposalView,
} from "../../api/content-studio-business-discovery.api.js";
import {
  fetchKnowledgeSources,
  type BusinessSiteAssignmentView,
  type KnowledgeSourceView,
} from "../../api/content-studio-business-profiles.api.js";
import { resolveDocumentLabels } from "../../api/content-studio-entity-labels.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  type ContentStudioAuthConfig,
} from "../../api/content-studio-http.js";
import type { ContentStudioLanguage } from "../../api/content-studio-languages.js";
import type { GenerationJobView } from "../../api/content-studio-jobs.api.js";
import type { BiDiscoveryNotifyDetail, DiscoveryLocalDecision } from "./discovery-types.js";
import { siteLabel } from "./discovery-display.helpers.js";
import { discoverySharedStyles } from "./discovery-shared.styles.js";
import "./content-studio-bi-discovery-scope.element.js";
import "./content-studio-bi-discovery-knowledge.element.js";
import "./content-studio-bi-discovery-connection.element.js";
import "./content-studio-bi-discovery-preflight.element.js";
import "./content-studio-bi-discovery-progress.element.js";
import "./content-studio-bi-discovery-review.element.js";
import "./content-studio-bi-discovery-apply-result.element.js";

export type { BiDiscoveryNotifyDetail };

const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

@customElement("umbfy-content-studio-bi-discovery")
export class ContentStudioBiDiscoveryElement extends UmbLitElement {
  @property({ attribute: false }) profileId = "";
  @property({ type: Number }) profileRevision = 0;
  @property() siteRootKey = "";
  @property() culture = "";
  @property({ type: Boolean }) canRun = false;
  @property({ type: Boolean }) canReview = false;
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) active = false;
  @property({ attribute: false }) assignments: BusinessSiteAssignmentView[] = [];
  @property({ attribute: false }) languages: ContentStudioLanguage[] = [];

  @state() private _loading = false;
  @state() private _busy = false;
  @state() private _loadFailed = false;
  @state() private _scopes: string[] = [];
  @state() private _selectedScopes = new Set<string>();
  @state() private _sources: KnowledgeSourceView[] = [];
  @state() private _selectedSourceIds = new Set<string>();
  @state() private _selectedManualSourceIds = new Set<string>();
  @state() private _includeCurrentDocuments = true;
  @state() private _connections: AiConnectionView[] = [];
  @state() private _connectionId = "";
  @state() private _modelId = "";
  @state() private _connectionsLoading = false;
  @state() private _preflight?: BusinessDiscoveryPreflightResult;
  @state() private _consentAcknowledged = false;
  @state() private _job?: GenerationJobView;
  @state() private _jobPolling = false;
  @state() private _proposals: BusinessDiscoveryProposalSummaryView[] = [];
  @state() private _proposal?: BusinessDiscoveryProposalView;
  @state() private _localDecisions: Record<string, DiscoveryLocalDecision> = {};
  @state() private _applyResult?: BusinessDiscoveryProposalView;
  @state() private _documentLabels: Record<string, import("../../api/content-studio-entity-labels.js").ContentStudioEntityLabel> =
    {};

  #loadAbort?: AbortController;
  #pollAbort?: AbortController;
  #loadedProfileId = "";

  override updated(changed: Map<string, unknown>): void {
    if (
      (changed.has("profileId") || changed.has("active")) &&
      this.active &&
      this.profileId &&
      this.profileId !== this.#loadedProfileId
    ) {
      void this.#reloadAll();
    }
    if (changed.has("profileId") && !this.profileId) this.#reset();
    if (changed.has("siteRootKey") && this.siteRootKey) void this.#loadConnections();
  }

  override disconnectedCallback(): void {
    this.#loadAbort?.abort();
    this.#pollAbort?.abort();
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

  #notify(detail: BiDiscoveryNotifyDetail): void {
    this.dispatchEvent(
      new CustomEvent<BiDiscoveryNotifyDetail>("umbfy-bi-discovery-notify", { detail, bubbles: true, composed: true }),
    );
  }

  #reset(): void {
    this.#loadAbort?.abort();
    this.#pollAbort?.abort();
    this.#loadedProfileId = "";
    this._scopes = [];
    this._selectedScopes = new Set();
    this._sources = [];
    this._selectedSourceIds = new Set();
    this._selectedManualSourceIds = new Set();
    this._includeCurrentDocuments = true;
    this._connections = [];
    this._connectionId = "";
    this._modelId = "";
    this._preflight = undefined;
    this._consentAcknowledged = false;
    this._job = undefined;
    this._jobPolling = false;
    this._proposals = [];
    this._proposal = undefined;
    this._localDecisions = {};
    this._applyResult = undefined;
    this._documentLabels = {};
    this._loadFailed = false;
  }

  async #reloadAll(): Promise<void> {
    if (!this.profileId) return;
    this.#loadAbort?.abort();
    const abort = new AbortController();
    this.#loadAbort = abort;
    this._loading = true;
    this._loadFailed = false;
    this._preflight = undefined;
    try {
      const tasks: Promise<void>[] = [];
      if (this.canRun) {
        tasks.push(this.#loadScopes(abort.signal));
        tasks.push(this.#loadSources(abort.signal));
        tasks.push(this.#loadConnections(abort.signal));
      }
      if (this.canReview) {
        tasks.push(this.#loadProposals(abort.signal));
      }
      await Promise.all(tasks);
      if (!abort.signal.aborted) {
        this.#loadedProfileId = this.profileId;
        await this.#refreshEntityLabels(abort.signal);
      }
    } catch {
      if (!abort.signal.aborted) this._loadFailed = true;
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  async #refreshEntityLabels(signal?: AbortSignal): Promise<void> {
    const ids = new Set<string>();
    if (this.siteRootKey) ids.add(this.siteRootKey);
    for (const a of this.assignments) {
      if (a.siteRootKey) ids.add(a.siteRootKey);
    }
    for (const s of this._sources) {
      if (s.contentKey) ids.add(s.contentKey);
      if (s.siteRootKey) ids.add(s.siteRootKey);
    }
    const labels = await resolveDocumentLabels([...ids], () => this.#authConfig(), signal);
    if (!signal?.aborted) this._documentLabels = labels;
  }

  async #loadScopes(signal?: AbortSignal): Promise<void> {
    const scopes = await fetchBusinessDiscoveryScopes(this.profileId, () => this.#authConfig(), signal);
    if (signal?.aborted) return;
    this._scopes = scopes;
    if (!this._selectedScopes.size) this._selectedScopes = new Set(scopes);
  }

  async #loadSources(signal?: AbortSignal): Promise<void> {
    try {
      const sources = await fetchKnowledgeSources(this.profileId, () => this.#authConfig(), signal);
      if (signal?.aborted) return;
      this._sources = sources;
      if (!this._selectedSourceIds.size && !this._selectedManualSourceIds.size) {
        const content = sources.filter((s) => s.sourceKind !== "Manual").map((s) => s.id);
        const manual = sources.filter((s) => s.sourceKind === "Manual").map((s) => s.id);
        this._selectedSourceIds = new Set(content);
        this._selectedManualSourceIds = new Set(manual);
      }
    } catch (e) {
      if (signal?.aborted) return;
      this._sources = [];
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this.#notify({ kind: "forbidden", text: this.localize.term("contentStudio_biDiscoveryForbidden") });
      }
    }
  }

  async #loadConnections(signal?: AbortSignal): Promise<void> {
    if (!this.canRun) return;
    this._connectionsLoading = true;
    try {
      const connections = await fetchAiConnections(() => this.#authConfig(), signal);
      if (signal?.aborted) return;
      const siteKey = this.siteRootKey || this.assignments[0]?.siteRootKey || "";
      this._connections = connections.filter(
        (c) =>
          c.enabled &&
          c.status === "Available" &&
          (c.siteScopeKey === EMPTY_GUID || !siteKey || c.siteScopeKey === siteKey),
      );
      if (!this._connectionId) {
        const first = this._connections[0];
        this._connectionId = first?.id ?? "";
        this._modelId = first?.modelId ?? "";
      }
    } catch {
      if (!signal?.aborted) this._connections = [];
    } finally {
      if (!signal?.aborted) this._connectionsLoading = false;
    }
  }

  async #loadProposals(signal?: AbortSignal): Promise<void> {
    try {
      const page = await fetchBusinessDiscoveryProposals(this.profileId, { take: 10 }, () => this.#authConfig(), signal);
      if (signal?.aborted) return;
      this._proposals = page.items.filter((p) => isReviewableDiscoveryProposalState(p.state) || p.state === "Applied");
    } catch (e) {
      if (signal?.aborted) return;
      this._proposals = [];
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this.#notify({ kind: "forbidden" });
      }
    }
  }

  #buildPreflightBody() {
    return {
      profileId: this.profileId,
      siteRootKey: this.siteRootKey || this.assignments[0]?.siteRootKey || "",
      culture: this.culture?.trim() || null,
      sourceIds: [...this._selectedSourceIds],
      manualSourceIds: [...this._selectedManualSourceIds],
      scopes: [...this._selectedScopes],
      providerConnectionId: this._connectionId,
      includeCurrentDocuments: this._includeCurrentDocuments,
    };
  }

  #handleError(e: unknown): void {
    if (e instanceof ContentStudioRequestError) {
      if (e.status === 403) {
        this.#notify({ kind: "forbidden" });
        return;
      }
      if (e.status === 409) {
        this.#notify({ kind: "conflict" });
        return;
      }
      if (e.status === 400) {
        this.#notify({
          kind: "validation",
          text: formatContentStudioValidationError(e, this.localize.term("contentStudio_biFailed")),
        });
        return;
      }
    }
    this.#notify({ kind: "failed" });
  }

  async #runPreflight(): Promise<void> {
    if (!this.canRun || this.readonly || this._busy) return;
    const body = this.#buildPreflightBody();
    if (!body.siteRootKey || !body.providerConnectionId || !body.scopes?.length) {
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biDiscoverySetupIncomplete") });
      return;
    }
    this._busy = true;
    try {
      this._preflight = await preflightBusinessDiscovery(this.profileId, body, () => this.#authConfig());
      this._consentAcknowledged = false;
    } catch (e) {
      this.#handleError(e);
    } finally {
      this._busy = false;
    }
  }

  async #startDiscovery(): Promise<void> {
    if (!this.canRun || this.readonly || this._busy) return;
    const pf = this._preflight;
    if (!pf?.canStart) return;
    if (pf.requiresConsent && !this._consentAcknowledged) return;

    const ok = await this.#confirm(
      this.localize.term("contentStudio_biDiscoveryStartTitle"),
      this.localize.term("contentStudio_biDiscoveryStartBody"),
      this.localize.term("contentStudio_biDiscoveryStart"),
    );
    if (!ok) return;

    this._busy = true;
    try {
      const job = await startBusinessDiscovery(
        this.profileId,
        {
          ...this.#buildPreflightBody(),
          idempotencyKey: createBusinessDiscoveryIdempotencyKey(),
          expectedProfileRevision: this.profileRevision,
          consentAcknowledged: pf.requiresConsent ? this._consentAcknowledged : undefined,
        },
        () => this.#authConfig(),
      );
      this._job = job;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biDiscoveryStarted") });
      await this.#pollJob(job.id);
    } catch (e) {
      this.#handleError(e);
    } finally {
      this._busy = false;
    }
  }

  async #pollJob(jobId: string): Promise<void> {
    this.#pollAbort?.abort();
    const abort = new AbortController();
    this.#pollAbort = abort;
    this._jobPolling = true;
    try {
      const terminal = await pollBusinessDiscoveryJobUntilTerminal(
        this.profileId,
        jobId,
        () => this.#authConfig(),
        {
          signal: abort.signal,
          onUpdate: (job) => {
            this._job = job;
          },
        },
      );
      this._job = terminal;
      if (terminal.state === "Completed" && terminal.proposalId) {
        await this.#openProposal(terminal.proposalId);
        this.#notify({ kind: "message", text: this.localize.term("contentStudio_biDiscoveryCompleted") });
      } else if (terminal.state === "Failed") {
        this.#notify({ kind: "message", text: this.localize.term("contentStudio_biDiscoveryFailed") });
      } else if (terminal.state === "Cancelled") {
        this.#notify({ kind: "message", text: this.localize.term("contentStudio_biDiscoveryCancelled") });
      }
    } catch (e) {
      if (!(e instanceof DOMException && e.name === "AbortError")) this.#handleError(e);
    } finally {
      this._jobPolling = false;
    }
  }

  async #cancelJob(): Promise<void> {
    if (!this._job || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biDiscoveryCancelTitle"),
      this.localize.term("contentStudio_biDiscoveryCancelBody"),
      this.localize.term("contentStudio_biDiscoveryCancel"),
    );
    if (!ok) return;
    this._busy = true;
    try {
      this._job = await cancelBusinessDiscoveryJob(this.profileId, this._job.id, () => this.#authConfig());
    } catch (e) {
      this.#handleError(e);
    } finally {
      this._busy = false;
    }
  }

  async #openProposal(proposalId: string): Promise<void> {
    if (!this.canReview) return;
    this._busy = true;
    try {
      const proposal = await fetchBusinessDiscoveryProposal(this.profileId, proposalId, () => this.#authConfig());
      this._proposal = proposal;
      this._localDecisions = {};
      if (proposal.state === "Applied") this._applyResult = proposal;
    } catch (e) {
      this.#handleError(e);
    } finally {
      this._busy = false;
    }
  }

  async #saveDecisions(): Promise<void> {
    const proposal = this._proposal;
    if (!proposal?.canDecide || this.readonly || this._busy) return;
    const decisions = Object.entries(this._localDecisions).map(([itemId, d]) => ({
      itemId,
      decision: d.decision,
      editedValue: d.decision === "edit" ? d.editedValue : undefined,
    }));
    if (!decisions.length) return;
    this._busy = true;
    try {
      this._proposal = await applyBusinessDiscoveryDecisions(
        this.profileId,
        proposal.id,
        { expectedRevision: proposal.revision, decisions },
        () => this.#authConfig(),
      );
      this._localDecisions = {};
      await this.#loadProposals();
    } catch (e) {
      this.#handleError(e);
    } finally {
      this._busy = false;
    }
  }

  #bulkAccept(): void {
    const proposal = this._proposal;
    if (!proposal) return;
    const next = { ...this._localDecisions };
    for (const s of proposal.suggestions) {
      if (isBulkAcceptEligibleSuggestion(s) && !next[s.id]) {
        next[s.id] = { decision: "accept" };
      }
    }
    this._localDecisions = next;
  }

  async #applyAccepted(): Promise<void> {
    const proposal = this._proposal;
    if (!proposal?.canDecide || this.readonly || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biDiscoveryApplyTitle"),
      this.localize.term("contentStudio_biDiscoveryApplyBody"),
      this.localize.term("contentStudio_biDiscoveryApplyAccepted"),
      "warning",
    );
    if (!ok) return;
    this._busy = true;
    try {
      const applied = await applyAcceptedBusinessDiscovery(
        this.profileId,
        proposal.id,
        { expectedRevision: proposal.revision, expectedProfileRevision: this.profileRevision },
        () => this.#authConfig(),
      );
      this._proposal = applied;
      this._applyResult = applied;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biDiscoveryApplyDone") });
      await this.#loadProposals();
    } catch (e) {
      this.#handleError(e);
    } finally {
      this._busy = false;
    }
  }

  async #confirm(headline: string, content: string, confirmLabel: string, color: "danger" | "warning" = "danger") {
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: { headline, content, confirmLabel, color } });
      return true;
    } catch {
      return false;
    }
  }

  #onChildEvent(e: Event): void {
    const type = e.type;
    const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;
    switch (type) {
      case "umbfy-bi-discovery-scope-toggle":
        if (detail?.scope) {
          const scope = String(detail.scope);
          const next = new Set(this._selectedScopes);
          if (detail.checked) next.add(scope);
          else next.delete(scope);
          this._selectedScopes = next;
          this._preflight = undefined;
        }
        break;
      case "umbfy-bi-discovery-scope-select-all":
        this._selectedScopes = detail?.checked ? new Set(this._scopes) : new Set();
        this._preflight = undefined;
        break;
      case "umbfy-bi-discovery-source-toggle": {
        const source = detail?.source as KnowledgeSourceView | undefined;
        if (!source) break;
        const checked = !!detail?.checked;
        if (source.sourceKind === "Manual") {
          const next = new Set(this._selectedManualSourceIds);
          if (checked) next.add(source.id);
          else next.delete(source.id);
          this._selectedManualSourceIds = next;
        } else {
          const next = new Set(this._selectedSourceIds);
          if (checked) next.add(source.id);
          else next.delete(source.id);
          this._selectedSourceIds = next;
        }
        this._preflight = undefined;
        break;
      }
      case "umbfy-bi-discovery-include-documents-change":
        this._includeCurrentDocuments = !!detail?.checked;
        this._preflight = undefined;
        break;
      case "umbfy-bi-discovery-connection-change":
        this._connectionId = String(detail?.connectionId ?? "");
        this._modelId = String(detail?.modelId ?? "");
        this._preflight = undefined;
        break;
      case "umbfy-bi-discovery-model-change":
        this._modelId = String(detail?.modelId ?? "");
        break;
      case "umbfy-bi-discovery-consent-change":
        this._consentAcknowledged = !!detail?.checked;
        break;
      case "umbfy-bi-discovery-preflight":
        void this.#runPreflight();
        break;
      case "umbfy-bi-discovery-start":
        void this.#startDiscovery();
        break;
      case "umbfy-bi-discovery-cancel-job":
        void this.#cancelJob();
        break;
      case "umbfy-bi-discovery-load-proposal":
        void this.#openProposal(String(detail?.proposalId ?? ""));
        break;
      case "umbfy-bi-discovery-decision":
        if (detail?.itemId && detail?.decision) {
          const itemId = String(detail.itemId);
          const decision = String(detail.decision) as DiscoveryLocalDecision["decision"];
          const existing = this._localDecisions[itemId];
          this._localDecisions = {
            ...this._localDecisions,
            [itemId]: {
              decision,
              editedValue: decision === "edit" ? existing?.editedValue : undefined,
            },
          };
        }
        break;
      case "umbfy-bi-discovery-edit-value":
        if (detail?.itemId) {
          const itemId = String(detail.itemId);
          this._localDecisions = {
            ...this._localDecisions,
            [itemId]: { decision: "edit", editedValue: String(detail.value ?? "") },
          };
        }
        break;
      case "umbfy-bi-discovery-bulk-accept":
        this.#bulkAccept();
        break;
      case "umbfy-bi-discovery-save-decisions":
        void this.#saveDecisions();
        break;
      case "umbfy-bi-discovery-apply":
        void this.#applyAccepted();
        break;
    }
  }

  override render() {
    if (!this.profileId) return nothing;

    if (!this.canRun && !this.canReview) {
      return html`<uui-box>
        <p class="warn" role="status">${this.localize.term("contentStudio_biDiscoveryPermissionDenied")}</p>
      </uui-box>`;
    }

    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_biDiscoveryLoading")}</span>
      </div>`;
    }

    if (this._loadFailed) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term("contentStudio_biFailed")}</span>
        <uui-button look="secondary" @click=${() => void this.#reloadAll()}
          >${this.localize.term("contentStudio_biRetry")}</uui-button
        >
      </div>`;
    }

    const siteKey = this.siteRootKey || this.assignments[0]?.siteRootKey || "";
    const siteName = siteKey ? siteLabel(this._documentLabels, siteKey) : this.localize.term("contentStudio_biDiscoverySiteRequired");

    return html`
      <div
        @umbfy-bi-discovery-scope-toggle=${this.#onChildEvent}
        @umbfy-bi-discovery-scope-select-all=${this.#onChildEvent}
        @umbfy-bi-discovery-source-toggle=${this.#onChildEvent}
        @umbfy-bi-discovery-include-documents-change=${this.#onChildEvent}
        @umbfy-bi-discovery-connection-change=${this.#onChildEvent}
        @umbfy-bi-discovery-model-change=${this.#onChildEvent}
        @umbfy-bi-discovery-consent-change=${this.#onChildEvent}
        @umbfy-bi-discovery-preflight=${this.#onChildEvent}
        @umbfy-bi-discovery-start=${this.#onChildEvent}
        @umbfy-bi-discovery-cancel-job=${this.#onChildEvent}
        @umbfy-bi-discovery-load-proposal=${this.#onChildEvent}
        @umbfy-bi-discovery-decision=${this.#onChildEvent}
        @umbfy-bi-discovery-edit-value=${this.#onChildEvent}
        @umbfy-bi-discovery-bulk-accept=${this.#onChildEvent}
        @umbfy-bi-discovery-save-decisions=${this.#onChildEvent}
        @umbfy-bi-discovery-apply=${this.#onChildEvent}
      >
        <uui-box headline=${this.localize.term("contentStudio_biTabDiscovery")}>
          <p class="meta">${this.localize.term("contentStudio_biDiscoveryHelp")}</p>
          <p class="meta">
            ${this.localize.term("contentStudio_biSelectedEntity")}: <strong>${siteName}</strong>
            ${this.culture ? html` · ${this.localize.term("contentStudio_biLanguage")}: <strong>${this.culture}</strong>` : nothing}
          </p>
          ${!siteKey
            ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biDiscoverySiteRequired")}</p>`
            : nothing}
        </uui-box>

        ${this.canRun
          ? html`
              <umbfy-content-studio-bi-discovery-scope
                .availableScopes=${this._scopes}
                .selectedScopes=${this._selectedScopes}
                .disabled=${this.readonly || this._busy}
              ></umbfy-content-studio-bi-discovery-scope>
              <umbfy-content-studio-bi-discovery-knowledge
                .sources=${this._sources}
                .selectedSourceIds=${this._selectedSourceIds}
                .selectedManualSourceIds=${this._selectedManualSourceIds}
                .includeCurrentDocuments=${this._includeCurrentDocuments}
                .documentLabels=${this._documentLabels}
                .disabled=${this.readonly || this._busy}
              ></umbfy-content-studio-bi-discovery-knowledge>
              <umbfy-content-studio-bi-discovery-connection
                .connections=${this._connections}
                .connectionId=${this._connectionId}
                .modelId=${this._modelId}
                .loading=${this._connectionsLoading}
                .disabled=${this.readonly || this._busy}
              ></umbfy-content-studio-bi-discovery-connection>
              <umbfy-content-studio-bi-discovery-preflight
                .preflight=${this._preflight}
                .consentAcknowledged=${this._consentAcknowledged}
                .busy=${this._busy}
                .disabled=${this.readonly || !siteKey}
              ></umbfy-content-studio-bi-discovery-preflight>
              <umbfy-content-studio-bi-discovery-progress
                .job=${this._job}
                .jobPolling=${this._jobPolling}
                .busy=${this._busy}
              ></umbfy-content-studio-bi-discovery-progress>
            `
          : nothing}

        ${this.canReview
          ? html`
              <umbfy-content-studio-bi-discovery-review
                .proposals=${this._proposals}
                .proposal=${this._proposal}
                .sources=${this._sources}
                .documentLabels=${this._documentLabels}
                .localDecisions=${this._localDecisions}
                .canDecide=${!!this._proposal?.canDecide}
                .busy=${this._busy}
                .readonly=${this.readonly}
              ></umbfy-content-studio-bi-discovery-review>
              <umbfy-content-studio-bi-discovery-apply-result
                .proposal=${this._applyResult}
              ></umbfy-content-studio-bi-discovery-apply-result>
            `
          : nothing}
      </div>
    `;
  }

  static override styles = [
    discoverySharedStyles,
    css`
      uui-box {
        margin-bottom: var(--uui-size-space-3);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery": ContentStudioBiDiscoveryElement;
  }
}