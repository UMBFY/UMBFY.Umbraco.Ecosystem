import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { CONTENT_STUDIO_SECTION_PATH } from "../../constants.js";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { fetchAiConnections, type AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import {
  fetchContentStudioInventory,
  type ContentInventoryItem,
  type ContentStudioInventoryPage,
} from "../../api/content-studio-intelligence.api.js";
import {
  cancelGenerationJob,
  createJobIdempotencyKey,
  estimateGenerationJob,
  isCancellableJobState,
  submitGenerationJob,
  type GenerationJobView,
} from "../../api/content-studio-jobs.api.js";
import { pollGenerationJobUntilTerminal } from "../../api/job-polling.js";
import {
  fetchGenerationPlanPreview,
  fetchGenerationReadiness,
  postContextPreflight,
  type ContextIntelligencePreflightView,
  type GenerationPlanPreviewItem,
  type GenerationPlanPreviewView,
  type GenerationReadinessView,
  type GenerationWorkspaceOperation,
} from "../../api/content-studio-workspace.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import { CONTENT_STUDIO_AI_PREFLIGHT_MODAL } from "../../modals/ai-preflight.modal.token.js";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../../modals/proposal-review.modal.token.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import {
  fetchKnowledgeSources,
  type KnowledgeSourceView,
} from "../../api/content-studio-business-profiles.api.js";
import {
  BRIEF_MAX,
  EMPTY_GUID,
  OPERATION_OPTIONS,
  type AiWorkspaceStep,
  filterConnectionsForSite,
  operationIsActionable,
  truncatePreview,
} from "./content-studio-ai-workspace.helpers.js";
import { semanticRoleLabel } from "./semantic-role-labels.js";
import { DestinationRequestGate, STUDIO_PAGE_SIZE, studioScopeKey } from "./studio-destination.shared.js";
import { contentStudioSelectStyles, selectOptions } from "../../ui/select.js";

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

const STEPS: AiWorkspaceStep[] = ["select", "operate", "context", "generate"];

const STEP_TERMS: Record<AiWorkspaceStep, string> = {
  select: "contentStudio_aiWorkspaceStepContent",
  operate: "contentStudio_aiWorkspaceStepOperation",
  context: "contentStudio_aiWorkspaceStepContext",
  generate: "contentStudio_aiWorkspaceStepGenerate",
};

@customElement("umbfy-content-studio-ai-workspace")
export class ContentStudioAiWorkspaceElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _step: AiWorkspaceStep = "select";

  @state()
  private _inventoryLoading = false;

  @state()
  private _composerLoading = false;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _inventory?: ContentStudioInventoryPage;

  @state()
  private _inventorySearch = "";

  @state()
  private _inventorySkip = 0;

  @state()
  private _selected?: ContentInventoryItem;

  @state()
  private _readiness?: GenerationReadinessView;

  @state()
  private _plan?: GenerationPlanPreviewView;

  @state()
  private _connections: AiConnectionView[] = [];

  @state()
  private _operation: GenerationWorkspaceOperation = "improve-existing";

  @state()
  private _contextPreflight?: ContextIntelligencePreflightView;

  @state()
  private _includeBusinessContext = false;

  @state()
  private _excludedKnowledgeSourceIds: string[] = [];

  @state()
  private _knowledgeSourcesById: Record<string, KnowledgeSourceView> = {};

  @state()
  private _selectedRoles: string[] = [];

  @state()
  private _connectionId = "";

  @state()
  private _modelId = "";

  @state()
  private _brief = "";

  @state()
  private _job?: GenerationJobView;

  @state()
  private _busy = false;

  /** Monotonic owner for _busy so superseded/cancelled requests cannot clear a newer operation. */
  #busyOwner = 0;
  #loadKey = "";
  #knowledgeLabelProfileId = "";
  #studio?: ContentStudioStudioContext;
  #gate = new DestinationRequestGate();
  #pollAbort?: AbortController;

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
        this.#clearScopeResults();
        void this.#loadInventory();
      });
    });
  }

  override disconnectedCallback(): void {
    this.#gate.abort();
    this.#pollAbort?.abort();
    super.disconnectedCallback();
  }

  #clearScopeResults(): void {
    this.#busyOwner += 1;
    this._busy = false;
    this._step = "select";
    this._inventory = undefined;
    this._inventorySearch = "";
    this._inventorySkip = 0;
    this._inventoryLoading = false;
    this._selected = undefined;
    this._readiness = undefined;
    this._plan = undefined;
    this._connections = [];
    this._operation = "improve-existing";
    this._contextPreflight = undefined;
    this._includeBusinessContext = false;
    this._excludedKnowledgeSourceIds = [];
    this._knowledgeSourcesById = {};
    this.#knowledgeLabelProfileId = "";
    this._selectedRoles = [];
    this._connectionId = "";
    this._modelId = "";
    this._brief = "";
    this._job = undefined;
    this._error = undefined;
    this.#pollAbort?.abort();
    this.#pollAbort = undefined;
  }

  #clearComposerResults(): void {
    this._readiness = undefined;
    this._plan = undefined;
    this._connections = [];
    this._contextPreflight = undefined;
    this._includeBusinessContext = false;
    this._excludedKnowledgeSourceIds = [];
    this._knowledgeSourcesById = {};
    this.#knowledgeLabelProfileId = "";
    this._selectedRoles = [];
    this._connectionId = "";
    this._modelId = "";
    this._brief = "";
    this._job = undefined;
    this.#pollAbort?.abort();
    this.#pollAbort = undefined;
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

  async #loadInventory(): Promise<void> {
    const studio = this.#studio;
    const snap = this._snapshot;
    const req = this.#gate.begin(studio?.createScopeSignal());

    if (snap?.websitesFailed || !snap?.selectedSiteRootKey) {
      this._inventory = undefined;
      this._inventoryLoading = false;
      return;
    }

    this._inventoryLoading = true;
    this._error = undefined;

    try {
      const page = await fetchContentStudioInventory(
        () => this.#authConfig(),
        {
          skip: this._inventorySkip,
          take: STUDIO_PAGE_SIZE,
          search: this._inventorySearch.trim() || undefined,
          culture: snap.selectedCulture || undefined,
          siteRootKey: snap.selectedSiteRootKey,
        },
        req.signal,
      );
      if (!req.isCurrent()) return;
      this._inventory = page;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      this._inventory = undefined;
    } finally {
      if (req.isCurrent()) this._inventoryLoading = false;
    }
  }

  async #loadComposer(signal: AbortSignal): Promise<void> {
    const selected = this._selected;
    const snap = this._snapshot;
    if (!selected?.key || !snap?.selectedSiteRootKey) return;

    this._composerLoading = true;
    this._error = undefined;
    this._job = undefined;

    const culture = selected.culture ?? snap.selectedCulture ?? "";
    const siteRootKey = snap.selectedSiteRootKey;

    try {
      const [readiness, connections] = await Promise.all([
        fetchGenerationReadiness(
          () => this.#authConfig(),
          {
            contentKey: selected.key,
            siteRootKey,
            culture: culture || undefined,
          },
          signal,
        ),
        fetchAiConnections(() => this.#authConfig(), signal),
      ]);

      if (signal.aborted) return;

      this._readiness = readiness;
      this._connections = filterConnectionsForSite(connections, siteRootKey);
      const first = this._connections[0];
      this._connectionId = first?.id ?? "";
      this._modelId = first?.modelId ?? "";

      if (!readiness.documentSaved) {
        this._plan = undefined;
        this._contextPreflight = undefined;
        this._composerLoading = false;
        return;
      }

      await this.#loadPlan(signal);
      await this.#refreshBusinessContextAvailability(signal);
      this._composerLoading = false;
    } catch (error) {
      if (signal.aborted) return;
      this._error = requestErrorKind(error);
      this._readiness = undefined;
      this._plan = undefined;
      this._composerLoading = false;
    }
  }

  async #loadPlan(signal?: AbortSignal): Promise<void> {
    const selected = this._selected;
    const snap = this._snapshot;
    if (!selected?.key || !snap?.selectedSiteRootKey) return;

    const culture = selected.culture ?? snap.selectedCulture ?? "";
    const plan = await fetchGenerationPlanPreview(
      () => this.#authConfig(),
      {
        contentKey: selected.key,
        siteRootKey: snap.selectedSiteRootKey,
        culture: culture || undefined,
        operation: this._operation,
        roles: this._selectedRoles.length ? this._selectedRoles : undefined,
      },
      signal,
    );
    if (signal?.aborted) return;
    this._plan = plan;
    if (!this._selectedRoles.length) {
      this._selectedRoles = plan.items.map((i) => i.role);
    }
  }

  async #refreshBusinessContextAvailability(signal?: AbortSignal): Promise<void> {
    const selected = this._selected;
    const snap = this._snapshot;
    if (!selected?.key || !snap?.selectedSiteRootKey || !this._connectionId) {
      this._includeBusinessContext = false;
      this._contextPreflight = undefined;
      return;
    }
    const culture = selected.culture ?? snap.selectedCulture ?? "";
    try {
      const preflight = await postContextPreflight(
        () => this.#authConfig(),
        {
          siteRootKey: snap.selectedSiteRootKey,
          contentKey: selected.key,
          culture: culture || undefined,
          providerConnectionId: this._connectionId,
          generationObjective: this._operation,
          includeBusinessContext: true,
          requestedRoles: this._selectedRoles.length ? this._selectedRoles : undefined,
          excludedKnowledgeSourceIds: this._excludedKnowledgeSourceIds.length
            ? this._excludedKnowledgeSourceIds
            : undefined,
        },
        signal,
      );
      if (signal?.aborted) return;
      this._contextPreflight = preflight;
      this._includeBusinessContext =
        preflight.businessContextAvailable &&
        !preflight.blockers?.length &&
        preflight.consentIncludesBusinessKnowledge;
      await this.#ensureKnowledgeSourceLabels(signal);
    } catch {
      if (signal?.aborted) return;
      this._contextPreflight = undefined;
      this._includeBusinessContext = false;
    }
  }

  async #onOperationChange(event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    const value = select.value;
    if (!operationIsActionable(value, this._readiness?.supportedOperations)) return;
    this._operation = value as GenerationWorkspaceOperation;
    this._selectedRoles = [];
    const studio = this.#studio;
    const req = this.#gate.begin(studio?.createScopeSignal());
    try {
      await this.#loadPlan(req.signal);
      await this.#refreshBusinessContextAvailability(req.signal);
    } catch {
      if (!req.isCurrent()) return;
      this._error = "failed";
    }
  }

  #toggleRole(role: string, checked: boolean): void {
    this._selectedRoles = checked
      ? [...new Set([...this._selectedRoles, role])]
      : this._selectedRoles.filter((r) => r !== role);
  }

  #selectedItems(): GenerationPlanPreviewItem[] {
    return (this._plan?.items ?? []).filter((i) => this._selectedRoles.includes(i.role));
  }

  #connection(): AiConnectionView | undefined {
    return this._connections.find((c) => c.id === this._connectionId);
  }

  #knowledgeSourcesForExclusion(): string[] {
    const pool =
      this._contextPreflight?.availableKnowledge ?? this._contextPreflight?.selectedKnowledge ?? [];
    return [...new Set(pool.map((k) => k.sourceId).filter(Boolean))];
  }

  #knowledgeSourceLabel(sourceId: string): string {
    const source = this._knowledgeSourcesById[sourceId];
    if (!source) return sourceId;
    const name = source.displayLabel?.trim() || source.sourceKind?.trim();
    if (!name) return sourceId;
    const culture = source.culture?.trim();
    return culture ? `${name} (${culture})` : name;
  }

  #roleLabel(role: string): string {
    return semanticRoleLabel((key) => this.localize.term(key), role);
  }

  async #ensureKnowledgeSourceLabels(signal?: AbortSignal): Promise<void> {
    const profileId =
      this._contextPreflight?.businessProfileId?.trim() ||
      this._snapshot?.assignedProfile?.id?.trim() ||
      "";
    if (!profileId) return;
    if (this.#knowledgeLabelProfileId === profileId && Object.keys(this._knowledgeSourcesById).length > 0) {
      return;
    }
    try {
      const sources = await fetchKnowledgeSources(profileId, () => this.#authConfig(), signal);
      if (signal?.aborted) return;
      const byId: Record<string, KnowledgeSourceView> = {};
      for (const source of sources) {
        if (source.id) byId[source.id] = source;
      }
      this._knowledgeSourcesById = byId;
      this.#knowledgeLabelProfileId = profileId;
    } catch {
      // Labels are best-effort; exclusion still works with source ids.
    }
  }

  #jobStateColor(state: string): "default" | "positive" | "warning" | "danger" {
    switch (state) {
      case "Completed":
        return "positive";
      case "Failed":
        return "danger";
      case "Cancelled":
        return "warning";
      default:
        return "default";
    }
  }

  #jobStateLabel(state: string): string {
    const term = JOB_STATE_TERMS[state];
    return term ? this.localize.term(term) : state;
  }

  #typeLabel(item: ContentInventoryItem): string {
    if (item.documentTypeName && item.documentTypeName !== item.documentTypeAlias) {
      return `${item.documentTypeName} (${item.documentTypeAlias})`;
    }
    return item.documentTypeName ?? item.documentTypeAlias;
  }

  #selectContent(item: ContentInventoryItem): void {
    this._selected = item;
    this.#clearComposerResults();
  }

  async #goToStep(step: AiWorkspaceStep): Promise<void> {
    const index = STEPS.indexOf(step);
    const current = STEPS.indexOf(this._step);
    if (index < 0 || index > current + 1) return;
    if (step !== "select" && !this._selected) return;

    if (step === "operate" && this._step === "select") {
      const req = this.#gate.begin(this.#studio?.createScopeSignal());
      this._step = "operate";
      await this.#loadComposer(req.signal);
      if (!req.isCurrent()) return;
      return;
    }

    this._step = step;
  }

  #applyInventoryFilters(): void {
    this._inventorySkip = 0;
    void this.#loadInventory();
  }

  async #openPreflightAndSubmit(): Promise<void> {
    const selected = this._selected;
    const snap = this._snapshot;
    if (!selected?.key || !snap?.selectedSiteRootKey || !this._plan || !this._readiness?.ready) return;
    const connection = this.#connection();
    if (!connection) return;

    const selectedItems = this.#selectedItems();
    if (!selectedItems.length) {
      this._error = "failed";
      return;
    }

    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    const busyToken = ++this.#busyOwner;
    this._busy = true;
    this._error = undefined;

    // Immutable mutation identity captured before estimate/confirmation — any later drift invalidates submit.
    const culture = selected.culture ?? snap.selectedCulture ?? "";
    const mutationIdentity = {
      siteRootKey: snap.selectedSiteRootKey,
      contentKey: selected.key,
      culture,
      studioCulture: snap.selectedCulture ?? "",
      scopeKind: this._plan.scopeKind,
      operation: this._operation,
      requestedRoles: selectedItems.map((i) => i.role),
      providerConnectionId: connection.id,
      providerId: connection.providerId,
      modelId: this._modelId || connection.modelId,
      contentVersionId: this._plan.contentVersionId,
      schemaFingerprint: this._plan.schemaFingerprint,
      mappingRevision: this._plan.mappingRevision,
      includeBusinessContext: this._includeBusinessContext,
      excludedKnowledgeSourceIds: [...this._excludedKnowledgeSourceIds],
      brief: this._brief.trim(),
      studioGeneration: snap.generation,
    };

    const mutationStillValid = (): boolean => {
      const liveSnap = this._snapshot;
      const liveSelected = this._selected;
      const livePlan = this._plan;
      const liveConnection = this.#connection();
      if (!req.isCurrent() || !liveSnap || !liveSelected || !livePlan || !liveConnection) return false;
      if (liveSnap.generation !== mutationIdentity.studioGeneration) return false;
      if (liveSnap.selectedSiteRootKey !== mutationIdentity.siteRootKey) return false;
      if ((liveSnap.selectedCulture ?? "") !== mutationIdentity.studioCulture) return false;
      if (liveSelected.key !== mutationIdentity.contentKey) return false;
      if ((liveSelected.culture ?? "") !== mutationIdentity.culture) return false;
      if (livePlan.scopeKind !== mutationIdentity.scopeKind) return false;
      if (this._operation !== mutationIdentity.operation) return false;
      if (livePlan.contentVersionId !== mutationIdentity.contentVersionId) return false;
      if (livePlan.schemaFingerprint !== mutationIdentity.schemaFingerprint) return false;
      if (livePlan.mappingRevision !== mutationIdentity.mappingRevision) return false;
      if (liveConnection.id !== mutationIdentity.providerConnectionId) return false;
      if (liveConnection.providerId !== mutationIdentity.providerId) return false;
      if ((this._modelId || liveConnection.modelId) !== mutationIdentity.modelId) return false;
      if (this._includeBusinessContext !== mutationIdentity.includeBusinessContext) return false;
      if (this._brief.trim() !== mutationIdentity.brief) return false;
      const liveRoles = this.#selectedItems()
        .map((i) => i.role)
        .slice()
        .sort();
      const capturedRoles = [...mutationIdentity.requestedRoles].slice().sort();
      if (liveRoles.join("\0") !== capturedRoles.join("\0")) return false;
      const liveExclusions = [...this._excludedKnowledgeSourceIds].slice().sort();
      const capturedExclusions = [...mutationIdentity.excludedKnowledgeSourceIds].slice().sort();
      if (liveExclusions.join("\0") !== capturedExclusions.join("\0")) return false;
      return true;
    };

    try {
      const requestBase = {
        siteRootKey: mutationIdentity.siteRootKey,
        contentKey: mutationIdentity.contentKey,
        culture: mutationIdentity.culture || undefined,
        scopeKind: mutationIdentity.scopeKind,
        requestedRoles: mutationIdentity.requestedRoles,
        providerConnectionId: mutationIdentity.providerConnectionId,
        providerId: mutationIdentity.providerId,
        modelId: mutationIdentity.modelId,
        contentVersionId: mutationIdentity.contentVersionId,
        schemaFingerprint: mutationIdentity.schemaFingerprint,
        mappingRevision: mutationIdentity.mappingRevision,
        brief: mutationIdentity.brief || undefined,
      };

      if (mutationIdentity.includeBusinessContext) {
        const preflight = await postContextPreflight(
          () => this.#authConfig(),
          {
            siteRootKey: mutationIdentity.siteRootKey,
            contentKey: mutationIdentity.contentKey,
            culture: mutationIdentity.culture || undefined,
            providerConnectionId: mutationIdentity.providerConnectionId,
            generationObjective: mutationIdentity.operation,
            includeBusinessContext: true,
            requestedRoles: mutationIdentity.requestedRoles,
            excludedKnowledgeSourceIds: mutationIdentity.excludedKnowledgeSourceIds.length
              ? mutationIdentity.excludedKnowledgeSourceIds
              : undefined,
          },
          req.signal,
        );
        if (!mutationStillValid()) return;
        this._contextPreflight = preflight;
      }

      const estimate = await estimateGenerationJob(
        () => this.#authConfig(),
        {
          ...requestBase,
          includeBusinessContext: mutationIdentity.includeBusinessContext,
          generationObjective: mutationIdentity.operation,
          excludedKnowledgeSourceIds: mutationIdentity.excludedKnowledgeSourceIds.length
            ? mutationIdentity.excludedKnowledgeSourceIds
            : undefined,
        },
        req.signal,
      );
      if (!mutationStillValid()) return;

      const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
      const categories = [
        this.localize.term("contentStudio_aiPreflightCategoryMapped"),
        this.localize.term("contentStudio_aiPreflightCategoryBrief"),
      ];
      if (mutationIdentity.includeBusinessContext) {
        categories.push(this.localize.term("contentStudio_aiPreflightCategoryBusinessKnowledge"));
      }

      const contextTokens = this._contextPreflight?.estimatedTokens;
      const estimatedUsage =
        estimate.estimatedUsage + (typeof contextTokens === "number" ? contextTokens : 0);

      const modal = modalManager?.open(this, CONTENT_STUDIO_AI_PREFLIGHT_MODAL, {
        data: {
          documentName: selected.name,
          culture: mutationIdentity.culture,
          propertyLabels: selectedItems.map((i) => `${this.#roleLabel(i.role)} (${i.propertyAlias})`),
          connectionHost: connection.endpointHost,
          connectionName: connection.displayName,
          modelId: mutationIdentity.modelId,
          businessProfileName: this._contextPreflight?.businessProfileDisplayName ?? undefined,
          generationObjective: mutationIdentity.operation,
          dataCategories: categories,
          estimatedUsage,
          requiresConfirmation: estimate.requiresConfirmation,
        },
      });
      const result = await modal?.onSubmit().catch(() => undefined);
      if (!mutationStillValid()) return;
      if (!result?.confirmed) return;

      const job = await submitGenerationJob(
        () => this.#authConfig(),
        {
          ...requestBase,
          idempotencyKey: createJobIdempotencyKey(),
          estimatedUsage: estimate.estimatedUsage,
          confirmationBound: estimate.requiresConfirmation ? estimate.confirmationBound : undefined,
          includeBusinessContext: mutationIdentity.includeBusinessContext,
          generationObjective: mutationIdentity.operation,
          excludedKnowledgeSourceIds: mutationIdentity.excludedKnowledgeSourceIds.length
            ? mutationIdentity.excludedKnowledgeSourceIds
            : undefined,
        },
        req.signal,
      );
      if (!mutationStillValid()) return;
      this._job = job;
      await this.#poll(job.id, () => req.isCurrent() && mutationStillValid());
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
    } finally {
      // Only the owning generation request may clear busy — never a superseded/cancelled one.
      if (this.#busyOwner === busyToken) this._busy = false;
    }
  }

  async #poll(jobId: string, isCurrent: () => boolean = () => true): Promise<void> {
    this.#pollAbort?.abort();
    const abort = new AbortController();
    this.#pollAbort = abort;
    const scopeSignal = this.#studio?.createScopeSignal();
    if (scopeSignal) {
      if (scopeSignal.aborted) abort.abort();
      else scopeSignal.addEventListener("abort", () => abort.abort(), { once: true });
    }
    try {
      const terminal = await pollGenerationJobUntilTerminal(
        () => this.#authConfig(),
        jobId,
        {
          signal: abort.signal,
          onUpdate: (job) => {
            if (!isCurrent() || abort.signal.aborted) return;
            this._job = job;
          },
        },
      );
      if (!isCurrent() || abort.signal.aborted) return;
      this._job = terminal;
      if (terminal.state === "Completed" && terminal.proposalId && terminal.proposalId !== EMPTY_GUID) {
        await this.#openProposal(terminal.proposalId);
      }
    } catch (error) {
      if ((error as Error)?.name === "AbortError" || !isCurrent()) return;
      this._error = requestErrorKind(error);
    }
  }

  async #cancelJob(): Promise<void> {
    if (!this._job) return;
    const jobId = this._job.id;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    const busyToken = ++this.#busyOwner;
    this._busy = true;
    this.#pollAbort?.abort();
    try {
      const cancelled = await cancelGenerationJob(() => this.#authConfig(), jobId, req.signal);
      if (!req.isCurrent()) return;
      this._job = cancelled;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
    } finally {
      if (this.#busyOwner === busyToken) this._busy = false;
    }
  }

  async #openProposal(proposalId: string): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modalManager
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId } })
      ?.onSubmit()
      .catch(() => undefined);
  }

  #renderStepNav() {
    return html`
      <nav class="steps" aria-label=${this.localize.term("contentStudio_aiWorkspaceTitle")}>
        ${STEPS.map((step, index) => {
          const active = this._step === step;
          const done = STEPS.indexOf(this._step) > index;
          return html`<span class="step ${active ? "is-active" : ""} ${done ? "is-done" : ""}"
            >${index + 1}. ${this.localize.term(STEP_TERMS[step])}</span
          >`;
        })}
      </nav>
    `;
  }

  #renderInventoryPager(page: ContentStudioInventoryPage) {
    const pageNumber = Math.floor(page.skip / page.take) + 1;
    const pageCount = Math.max(1, Math.ceil(page.total / page.take));
    return html`<nav class="pager" aria-label=${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}>
      <uui-button
        look="secondary"
        ?disabled=${page.skip <= 0}
        @click=${() => {
          this._inventorySkip = Math.max(0, page.skip - page.take);
          void this.#loadInventory();
        }}
        >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
      >
      <span class="muted"
        >${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}</span
      >
      <uui-button
        look="secondary"
        ?disabled=${page.skip + page.take >= page.total}
        @click=${() => {
          this._inventorySkip = page.skip + page.take;
          void this.#loadInventory();
        }}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </nav>`;
  }

  #renderSelectStep() {
    const page = this._inventory;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiWorkspaceSelectContent")}>
        <p class="muted">
          ${this.localize.term("contentStudio_aiWorkspaceSelectContentHint")}
          <a class="discovery-link" href=${`${CONTENT_STUDIO_SECTION_PATH}/view/create-page`}
            >${this.localize.term("contentStudio_aiWorkspaceCreatePageLink")}</a
          >
        </p>
        <div class="filters">
          <uui-input
            label=${this.localize.term("contentStudio_inventorySearch")}
            placeholder=${this.localize.term("contentStudio_inventorySearch")}
            .value=${this._inventorySearch}
            @input=${(e: Event) => {
              this._inventorySearch = (e.target as HTMLInputElement).value;
            }}
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter") this.#applyInventoryFilters();
            }}
          ></uui-input>
          <uui-button look="secondary" @click=${() => this.#applyInventoryFilters()}
            >${this.localize.term("contentStudio_search")}</uui-button
          >
        </div>
        ${this._inventoryLoading
          ? html`<uui-loader></uui-loader>`
          : !page || page.items.length === 0
            ? html`<p class="empty">${this.localize.term("contentStudio_aiWorkspaceNoContent")}</p>`
            : html`
                <ul class="inventory" role="listbox" aria-label=${this.localize.term("contentStudio_aiWorkspaceSelectContent")}>
                  ${page.items.map(
                    (item) => html`<li>
                      <button
                        type="button"
                        class="inventory-row ${this._selected?.key === item.key ? "is-selected" : ""}"
                        role="option"
                        data-testid=${`cs-ai-pick-${item.key}`}
                        aria-selected=${this._selected?.key === item.key ? "true" : "false"}
                        @click=${() => this.#selectContent(item)}
                      >
                        <span class="name">${item.name}</span>
                        <span class="type muted">${this.#typeLabel(item)}</span>
                      </button>
                    </li>`,
                  )}
                </ul>
                ${this.#renderInventoryPager(page)}
              `}
        ${this._selected
          ? html`<p class="selected-summary" role="status">
              <strong>${this.localize.term("contentStudio_aiWorkspaceSelectedContent")}:</strong>
              ${this._selected.name} — ${this.#typeLabel(this._selected)}
            </p>`
          : nothing}
        <div class="step-actions">
          <uui-button
            look="primary"
            color="positive"
            data-testid="cs-ai-continue-operation"
            ?disabled=${!this._selected}
            @click=${() => void this.#goToStep("operate")}
            >${this.localize.term("contentStudio_aiWorkspaceContinue")}</uui-button
          >
        </div>
      </uui-box>
    `;
  }

  #renderOperationStep() {
    const supported = this._readiness?.supportedOperations;
    const operationOptions = OPERATION_OPTIONS.map((op) => {
      const actionable = operationIsActionable(op.value, supported);
      return {
        name: this.localize.term(op.term),
        value: op.value,
        selected: this._operation === op.value,
        disabled: !actionable,
      };
    });

    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiStudioOperation")}>
        <uui-form-layout-item>
          <uui-label slot="label" for="cs-aiw-operation"
            >${this.localize.term("contentStudio_aiStudioOperation")}</uui-label
          >
          <select
            id="cs-aiw-operation"
            data-testid="cs-ai-operation"
            aria-label=${this.localize.term("contentStudio_aiStudioOperation")}
            @change=${(e: Event) => void this.#onOperationChange(e)}
          >${selectOptions(operationOptions)}</select>
        </uui-form-layout-item>
      </uui-box>

      <div class="step-actions">
        <uui-button look="secondary" @click=${() => {
          this._step = "select";
        }}
          >${this.localize.term("contentStudio_aiWorkspaceBack")}</uui-button
        >
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-ai-continue-context"
          @click=${() => void this.#goToStep("context")}
          >${this.localize.term("contentStudio_aiWorkspaceContinue")}</uui-button
        >
      </div>
    `;
  }

  #renderReadinessBlockers() {
    const readiness = this._readiness;
    if (!readiness || readiness.ready) return nothing;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiStudioReadiness")}>
        <ul class="issues">
          ${readiness.issues.map(
            (issue) => html`<li>
              <div class="issue">
                <span>${issue.message}</span>
                ${issue.remedy === "settings-ai"
                  ? html`<a class="remedy" href=${this.#settingsHref("ai")}>${this.localize.term("contentStudio_aiStudioLinkSettingsAi")}</a>`
                  : nothing}
                ${issue.remedy === "settings-mappings"
                  ? html`<a class="remedy" href=${this.#settingsHref("mappings")}>${this.localize.term("contentStudio_aiStudioLinkMappings")}</a>`
                  : nothing}
              </div>
            </li>`,
          )}
        </ul>
      </uui-box>
    `;
  }

  /** AI can only change fields a person has linked, so without any the one useful step is to link them. */
  #needsMappings(): boolean {
    return !!this._readiness && !this._readiness.hasWriteEligibleMappings;
  }

  #settingsHref(tab: string): string {
    const type = tab === "mappings" ? this._selected?.documentTypeAlias : undefined;
    return `${CONTENT_STUDIO_SECTION_PATH}/view/settings?tab=${tab}${type ? `&type=${encodeURIComponent(type)}` : ""}`;
  }

  #renderNeedsMappings() {
    return html`
      <uui-box
        headline=${this.localize.term("contentStudio_aiWorkspaceNeedsFieldsTitle")}
        data-testid="cs-ai-needs-mappings"
      >
        <p>
          ${this.localize.term(
            "contentStudio_aiWorkspaceNeedsFieldsBody",
            this._selected ? this.#typeLabel(this._selected) : "",
          )}
        </p>
        <uui-button look="primary" color="positive" href=${this.#settingsHref("mappings")}
          >${this.localize.term("contentStudio_aiWorkspaceNeedsFieldsAction")}</uui-button
        >
      </uui-box>
      <div class="step-actions">
        <uui-button look="secondary" @click=${() => (this._step = "operate")}
          >${this.localize.term("contentStudio_aiWorkspaceBack")}</uui-button
        >
      </div>
    `;
  }

  #renderContextStep() {
    if (!this._composerLoading && this.#needsMappings()) return this.#renderNeedsMappings();
    const selected = this._selected;
    const culture = selected?.culture ?? this._snapshot?.selectedCulture ?? "";
    const connection = this.#connection();
    const preflight = this._contextPreflight;
    const knowledgeSelected =
      (preflight?.transmittedKnowledge ?? preflight?.selectedKnowledge)?.length ?? 0;
    const knowledgeAvailable =
      (preflight?.availableKnowledge ?? preflight?.selectedKnowledge)?.length ?? 0;

    const connectionOptions = this._connections.map((c) => ({
      name: `${c.displayName} (${c.endpointHost})`,
      value: c.id,
      selected: c.id === this._connectionId,
    }));

    return html`
      ${this._composerLoading ? html`<uui-loader></uui-loader>` : nothing}
      ${this.#renderReadinessBlockers()}
      <uui-box headline=${this.localize.term("contentStudio_aiWorkspaceStepContext")}>
        ${selected
          ? html`<p>
              <strong>${selected.name}</strong>
              <span class="muted"> · ${this.#typeLabel(selected)} · ${culture || "—"}</span>
            </p>`
          : nothing}
        <dl class="context-meta">
          <div>
            <dt>${this.localize.term("contentStudio_aiStudioConnection")}</dt>
            <dd>
              ${connection
                ? `${connection.displayName} (${connection.endpointHost})`
                : this.localize.term("contentStudio_studioUnavailable")}
            </dd>
          </div>
          <div>
            <dt>${this.localize.term("contentStudio_aiConnectionModel")}</dt>
            <dd>${this._modelId || connection?.modelId || "—"}</dd>
          </div>
          <div>
            <dt>${this.localize.term("contentStudio_aiStudioBusinessProfile")}</dt>
            <dd>
              ${preflight?.businessProfileDisplayName ??
              this.localize.term("contentStudio_studioUnavailable")}
            </dd>
          </div>
          <div>
            <dt>${this.localize.term("contentStudio_aiStudioKnowledgeItems")}</dt>
            <dd>${String(knowledgeSelected)} / ${String(knowledgeAvailable)}</dd>
          </div>
        </dl>
        <div class="consent-tags">
          <uui-tag look="secondary" color=${this._readiness?.hasWriteEligibleMappings ? "positive" : "warning"}
            >${this.localize.term(
              this._readiness?.hasWriteEligibleMappings
                ? "contentStudio_aiWorkspaceSemanticReady"
                : "contentStudio_aiWorkspaceSemanticMissing",
            )}</uui-tag
          >
          <uui-tag
            look="secondary"
            color=${this._readiness?.consentRecorded && preflight?.consentIncludesBusinessKnowledge !== false
              ? "positive"
              : "warning"}
            >${this.localize.term(
              this._readiness?.consentRecorded
                ? "contentStudio_aiWorkspaceConsentReady"
                : "contentStudio_aiWorkspaceConsentMissing",
            )}</uui-tag
          >
          <uui-tag
            look="secondary"
            color=${knowledgeAvailable > 0 ? "positive" : "default"}
            >${this.localize.term(
              knowledgeAvailable > 0
                ? "contentStudio_aiWorkspaceKnowledgeAvailable"
                : "contentStudio_aiWorkspaceKnowledgeNone",
            )}</uui-tag
          >
        </div>
        ${(preflight?.dataTransmissionCategories ?? []).length
          ? html`<p class="muted">
              <strong>${this.localize.term("contentStudio_aiPreflightCategories")}:</strong>
              ${(preflight?.dataTransmissionCategories ?? []).join(", ")}
            </p>`
          : nothing}
        ${typeof preflight?.estimatedTokens === "number" && preflight.estimatedTokens > 0
          ? html`<p class="muted" role="status">
              ${this.localize.term("contentStudio_activityUsageEstimated")}: ${String(preflight.estimatedTokens)}
            </p>`
          : nothing}
        ${(preflight?.warnings ?? []).map((w) => html`<p class="warn">${w}</p>`)}
        ${preflight?.blockers?.length
          ? html`<p class="warn" role="alert">${this.localize.term("contentStudio_aiStudioContextStale")}</p>`
          : nothing}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_aiStudioProperties")}>
        ${this.#renderPropertyPicker()}
      </uui-box>

      <uui-box headline=${this.localize.term("contentStudio_aiStudioConnection")}>
        <uui-form-layout-item>
          <uui-label slot="label" for="cs-aiw-connection"
            >${this.localize.term("contentStudio_aiStudioConnection")}</uui-label
          >
          <select
            id="cs-aiw-connection"
            aria-label=${this.localize.term("contentStudio_aiStudioConnection")}
            @change=${(e: Event) => {
              this._connectionId = (e.target as HTMLSelectElement).value;
              this._modelId = this.#connection()?.modelId ?? "";
              void this.#refreshBusinessContextAvailability();
            }}
          >${selectOptions(connectionOptions)}</select>
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label" for="cs-aiw-model"
            >${this.localize.term("contentStudio_aiConnectionModel")}</uui-label
          >
          <uui-input
            id="cs-aiw-model"
            label=${this.localize.term("contentStudio_aiConnectionModel")}
            .value=${this._modelId}
            @input=${(e: Event) => {
              this._modelId = (e.target as HTMLInputElement).value;
            }}
          ></uui-input>
        </uui-form-layout-item>
        ${this.#knowledgeSourcesForExclusion().length
          ? html`<div>
              <p><strong>${this.localize.term("contentStudio_aiStudioKnowledgeExclusions")}</strong></p>
              ${this.#knowledgeSourcesForExclusion().map(
                (sourceId) => html`<uui-checkbox
                  .checked=${this._excludedKnowledgeSourceIds.includes(sourceId)}
                  @change=${(e: Event) => {
                    const checked = (e.target as HTMLInputElement).checked;
                    this._excludedKnowledgeSourceIds = checked
                      ? [...new Set([...this._excludedKnowledgeSourceIds, sourceId])]
                      : this._excludedKnowledgeSourceIds.filter((id) => id !== sourceId);
                    void this.#refreshBusinessContextAvailability();
                  }}
                  >${this.#knowledgeSourceLabel(sourceId)}</uui-checkbox
                >`,
              )}
            </div>`
          : nothing}
      </uui-box>

      <div class="step-actions">
        <uui-button look="secondary" @click=${() => {
          this._step = "operate";
        }}
          >${this.localize.term("contentStudio_aiWorkspaceBack")}</uui-button
        >
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-ai-continue-generate"
          @click=${() => void this.#goToStep("generate")}
          >${this.localize.term("contentStudio_aiWorkspaceContinue")}</uui-button
        >
      </div>
    `;
  }

  #renderPropertyPicker() {
    const items = this._plan?.items ?? [];
    const selectedCount = items.filter((i) => this._selectedRoles.includes(i.role)).length;
    return html`
      <div class="props-header">
        <p class="props-hint">${this.localize.term("contentStudio_aiStudioPropertiesHint")}</p>
        <uui-tag look="secondary" color=${selectedCount > 0 ? "positive" : "warning"}
          >${this.localize.term(
            "contentStudio_aiStudioSelectedCount",
            String(selectedCount),
            String(items.length),
          )}</uui-tag
        >
      </div>
      <div class="props" role="group" aria-label=${this.localize.term("contentStudio_aiStudioProperties")}>
        ${items.map((item) => {
          const included = this._selectedRoles.includes(item.role);
          return html`<div
            class="prop-card ${included ? "is-on" : "is-off"}"
            role="checkbox"
            tabindex="0"
            aria-checked=${included ? "true" : "false"}
            @click=${() => this.#toggleRole(item.role, !included)}
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter" || e.key === " ") {
                e.preventDefault();
                this.#toggleRole(item.role, !included);
              }
            }}
          >
            <div class="prop-card-main">
              <div class="prop-card-title">
                <span class="prop-label">${item.label}</span>
                <span class="role">${this.#roleLabel(item.role)}</span>
              </div>
              <p class="preview">${truncatePreview(item.currentValuePreview || "")}</p>
            </div>
            <uui-toggle
              label=${included
                ? this.localize.term("contentStudio_aiStudioInclude")
                : this.localize.term("contentStudio_aiStudioSkip")}
              .checked=${included}
              @change=${(e: Event) => this.#toggleRole(item.role, (e.target as HTMLInputElement).checked)}
              @click=${(e: Event) => e.stopPropagation()}
            ></uui-toggle>
          </div>`;
        })}
      </div>
      ${(this._plan?.unsupported ?? []).length
        ? html`<details class="unsupported">
            <summary>${this.localize.term("contentStudio_aiWorkspaceOtherFields")} (${this._plan?.unsupported.length})</summary>
            <ul>
              ${(this._plan?.unsupported ?? []).map(
                (u) => html`<li title=${u.reason}>${this.#roleLabel(u.role)}</li>`,
              )}
            </ul>
          </details>`
        : nothing}
    `;
  }

  #renderGenerateStep() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiStudioBrief")}>
        <uui-form-layout-item>
          <uui-label slot="label" for="cs-aiw-brief"
            >${this.localize.term("contentStudio_aiStudioBrief")}</uui-label
          >
          <uui-textarea
            id="cs-aiw-brief"
            label=${this.localize.term("contentStudio_aiStudioBrief")}
            rows="4"
            maxlength=${BRIEF_MAX}
            .value=${this._brief}
            @input=${(e: Event) => {
              this._brief = (e.target as HTMLTextAreaElement).value;
            }}
          ></uui-textarea>
          <span class="char-count">${this._brief.length} / ${BRIEF_MAX}</span>
        </uui-form-layout-item>
      </uui-box>
      <div class="step-actions">
        <uui-button look="secondary" @click=${() => {
          this._step = "context";
        }}
          >${this.localize.term("contentStudio_aiWorkspaceBack")}</uui-button
        >
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-ai-generate"
          label=${this.localize.term("contentStudio_aiStudioGenerate")}
          ?disabled=${this._busy ||
          !this._readiness?.ready ||
          !this._connectionId ||
          !this.#selectedItems().length ||
          Boolean(this._contextPreflight?.blockers?.length)}
          .state=${this._busy ? "waiting" : undefined}
          @click=${() => void this.#openPreflightAndSubmit()}
          >${this.localize.term("contentStudio_aiStudioGenerate")}</uui-button
        >
      </div>
      ${this.#renderJobStatus()}
    `;
  }

  #renderJobStatus() {
    const job = this._job;
    if (!job) return nothing;
    const cancellable = isCancellableJobState(job.state, job.cancelRequested);
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiStudioJobStatus")} data-testid="cs-ai-job-status">
        <div class="job" aria-live="polite" data-testid=${`cs-ai-job-${job.id}`}>
          <uui-tag look="secondary" color=${this.#jobStateColor(job.state)}
            >${this.#jobStateLabel(job.state)}</uui-tag
          >
          ${job.failureMessage ? html`<p class="failure">${job.failureMessage}</p>` : nothing}
          <div class="job-actions">
            ${cancellable
              ? html`<uui-button look="secondary" @click=${() => void this.#cancelJob()}
                  >${this.localize.term("contentStudio_aiStudioCancel")}</uui-button
                >`
              : nothing}
            ${job.state === "Completed" && job.proposalId && job.proposalId !== EMPTY_GUID
              ? html`<uui-button
                    look="primary"
                    data-testid=${`cs-ai-proposal-${job.proposalId}`}
                    @click=${() => void this.#openProposal(job.proposalId)}
                    >${this.localize.term("contentStudio_aiStudioOpenProposal")}</uui-button
                  >`
              : nothing}
          </div>
        </div>
      </uui-box>
    `;
  }

  #renderStepBody() {
    switch (this._step) {
      case "select":
        return this.#renderSelectStep();
      case "operate":
        return this.#renderOperationStep();
      case "context":
        return this.#renderContextStep();
      case "generate":
        return this.#renderGenerateStep();
      default:
        return nothing;
    }
  }

  override render() {
    if (this._snapshot?.loading) {
      return html`<div class="page" data-testid="cs-ai-workspace"><uui-loader></uui-loader></div>`;
    }

    if (this._snapshot?.websitesFailed) {
      return html`
        <div class="page" data-testid="cs-ai-workspace">
          <uui-box><p>${this.localize.term("contentStudio_explorerWebsiteFailed")}</p></uui-box>
        </div>
      `;
    }

    if (!this._snapshot?.selectedSiteRootKey) {
      return html`
        <div class="page" data-testid="cs-ai-workspace">
          <uui-box><p>${this.localize.term("contentStudio_aiWorkspaceNeedsWebsite")}</p></uui-box>
        </div>
      `;
    }

    if (this._error && !this._inventory && !this._selected) {
      return html`
        <div class="page" data-testid="cs-ai-workspace">
          <uui-box>
            <p role="alert">${this.localize.term(ERROR_TERMS[this._error])}</p>
            <uui-button look="secondary" @click=${() => void this.#loadInventory()}
              >${this.localize.term("contentStudio_statusRetry")}</uui-button
            >
          </uui-box>
        </div>
      `;
    }

    return html`
      <div class="page" data-testid="cs-ai-workspace">
        <header class="header">
          <h1>${this.localize.term("contentStudio_aiWorkspaceTitle")}</h1>
          <p>${this.localize.term("contentStudio_aiWorkspaceTagline")}</p>
        </header>
        ${this.#renderStepNav()}
        ${this._error && this._selected
          ? html`<uui-box>
              <p role="alert">${this.localize.term(ERROR_TERMS[this._error])}</p>
              <uui-button look="secondary" @click=${() => {
                this._error = undefined;
                const studio = this.#studio;
                const req = this.#gate.begin(studio?.createScopeSignal());
                void this.#loadComposer(req.signal);
              }}
                >${this.localize.term("contentStudio_statusRetry")}</uui-button
              >
            </uui-box>`
          : nothing}
        ${this.#renderStepBody()}
      </div>
    `;
  }

  static override styles = [
    contentStudioSelectStyles,
    UmbTextStyles,
    css`
      :host {
        display: block;
      }

      .page {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-layout-1);
      }

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .header p {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
        max-width: 48rem;
      }

      .steps {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .step {
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border-radius: var(--uui-border-radius);
        border: 1px solid var(--uui-color-border);
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .step.is-active {
        border-color: var(--uui-color-interactive);
        color: var(--uui-color-interactive);
        font-weight: 600;
      }

      .step.is-done {
        color: var(--uui-color-positive-standalone);
      }

      .filters {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-4);
      }

      .inventory {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }

      .inventory-row {
        font: inherit;
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        gap: var(--uui-size-space-2);
        width: 100%;
        text-align: left;
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        cursor: pointer;
      }

      .inventory-row.is-selected {
        border-color: var(--uui-color-positive);
        background: color-mix(in srgb, var(--uui-color-positive) 8%, var(--uui-color-surface));
      }

      .name {
        font-weight: 600;
      }

      .selected-summary {
        margin-top: var(--uui-size-space-4);
      }

      .step-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      .discovery-link {
        color: var(--uui-color-interactive);
      }

      .context-meta {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
        gap: var(--uui-size-space-3);
        margin: var(--uui-size-space-3) 0;
      }

      .context-meta dt {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }

      .context-meta dd {
        margin: var(--uui-size-space-1) 0 0;
      }

      .consent-tags {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .props-header {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        margin-bottom: var(--uui-size-space-4);
      }

      .props-hint {
        margin: 0;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .props {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(260px, 1fr));
        gap: var(--uui-size-space-3);
      }

      .prop-card {
        display: grid;
        grid-template-columns: minmax(0, 1fr) auto;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        cursor: pointer;
      }

      .prop-card.is-on {
        border-color: color-mix(in srgb, var(--uui-color-positive) 45%, var(--uui-color-border));
      }

      .prop-card-title {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .role,
      .preview,
      .muted,
      .empty,
      .char-count {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .preview {
        margin: 0;
      }

      .issues {
        margin: 0;
        padding-left: var(--uui-size-space-5);
      }

      .remedy {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .unsupported,
      .warn {
        color: var(--uui-color-warning-standalone);
      }

      .failure {
        color: var(--uui-color-danger-standalone);
      }

      .pager {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-3);
      }

      .job-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-workspace": ContentStudioAiWorkspaceElement;
  }
}

export default ContentStudioAiWorkspaceElement;
export { ContentStudioAiWorkspaceElement as element };