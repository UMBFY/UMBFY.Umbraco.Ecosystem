import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import {
  deleteKnowledgeSource,
  fetchKnowledgeSources,
  registerKnowledgeSource,
  updateKnowledgeSource,
  type BusinessSiteAssignmentView,
  type KnowledgeSourceView,
} from "../api/content-studio-business-profiles.api.js";
import {
  cancelKnowledgeExtractionJob,
  deleteKnowledgeItems,
  discoverKnowledgeSources,
  fetchKnowledgeInventory,
  fetchKnowledgeSourceDetail,
  isActiveKnowledgeJobState,
  pollKnowledgeExtractionJobUntilTerminal,
  preflightKnowledgeExtraction,
  reextractKnowledgeSource,
  startKnowledgeExtractionJob,
  type KnowledgeDiscoverResponse,
  type KnowledgeExtractionJobView,
  type KnowledgeExtractionPreflightResult,
  type KnowledgeInventoryPage,
  type KnowledgeSourceDetailView,
} from "../api/content-studio-knowledge-extraction.api.js";
import { resolveDocumentLabels } from "../api/content-studio-entity-labels.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import type { ContentStudioLanguage } from "../api/content-studio-languages.js";
import {
  DestinationRequestGate,
  commitKnowledgeLoadResults,
  filterKnowledgeSourcesForStudioScope,
  isSharedProfileKnowledgeSource,
  isWebsiteSharedKnowledgeSource,
  type StudioCultureFilter,
} from "./studio/studio-destination.shared.js";
import {
  EMPTY_KNOWLEDGE_FORM,
  type BiKnowledgeNotifyDetail,
  type KnowledgeFormState,
} from "./knowledge/knowledge-types.js";
import "./knowledge/content-studio-bi-knowledge-extraction-panel.element.js";
import "./knowledge/content-studio-bi-knowledge-source-selection.element.js";
import "./knowledge/content-studio-bi-knowledge-inventory.element.js";
import "../ui/content-studio-sidebar.element.js";
import "./knowledge/content-studio-bi-knowledge-source-detail.element.js";
import { knowledgeSharedStyles } from "./knowledge/knowledge-shared.styles.js";

export type { BiKnowledgeNotifyDetail };

/**
 * Knowledge sources + deterministic extraction UX for Business Intelligence.
 * Owns its load lifecycle for sources/inventory/jobs; shell keeps Business/Brand dirty tracking.
 * When lockScope is set (Studio Knowledge destination), results are filtered to the selected
 * website/culture so a shared business profile cannot leak cross-site knowledge.
 */
@customElement("umbfy-content-studio-bi-knowledge")
export class ContentStudioBiKnowledgeElement extends UmbLitElement {
  @property({ attribute: false }) profileId = "";
  @property({ type: Boolean }) canManage = false;
  @property({ type: Boolean }) readonly = false;
  @property({ type: Boolean }) active = false;
  @property({ type: Boolean }) documentPickerAvailable = false;
  @property({ attribute: false }) languages: ContentStudioLanguage[] = [];
  @property({ attribute: false }) assignments: BusinessSiteAssignmentView[] = [];
  /** When true, prefer preferredSiteRootKey/culture and filter displayed knowledge to that scope. */
  @property({ type: Boolean }) lockScope = false;
  @property({ attribute: false }) preferredSiteRootKey = "";
  @property({ attribute: false }) preferredCulture = "";
  /** Fail-closed culture filter from Studio; defaults from preferredCulture when lockScope. */
  @property({ attribute: false }) cultureFilter: StudioCultureFilter | undefined;

  @state() private _sources: KnowledgeSourceView[] = [];
  /** True when editing a website-shared (empty-culture) source — do not force a culture. */
  @state() private _editingCultureSharedSource = false;
  /** Original site for an in-progress edit — do not rebind to another website. */
  #editingOriginalSiteRootKey = "";
  #editingOriginalCulture: string | null = null;
  #editingSharedProfileSource = false;
  @state() private _sourcesLoadFailed = false;
  @state() private _loading = false;
  @state() private _busy = false;
  @state() private _documentLabels: Record<string, import("../api/content-studio-entity-labels.js").ContentStudioEntityLabel> =
    {};

  @state() private _knowledgeForm: KnowledgeFormState = { ...EMPTY_KNOWLEDGE_FORM };
  @state() private _knowledgeFormOpen = false;
  @state() private _formProblem = "";
  @state() private _editingKnowledgeId?: string;
  @state() private _editingKnowledgeRevision?: number;

  @state() private _extractSiteRootKey = "";
  @state() private _extractCulture = "";
  @state() private _extractContentKeys: string[] = [];
  @state() private _includeDescendants = true;
  @state() private _discover?: KnowledgeDiscoverResponse;
  @state() private _preflight?: KnowledgeExtractionPreflightResult;
  @state() private _selectedCandidateKeys = new Set<string>();
  @state() private _job?: KnowledgeExtractionJobView;
  @state() private _jobPolling = false;

  @state() private _inventory?: KnowledgeInventoryPage;
  @state() private _inventoryQuery = "";
  @state() private _inventoryLoading = false;
  @state() private _inventorySourceId = "";

  @state() private _detail?: KnowledgeSourceDetailView;
  @state() private _detailLoading = false;

  #loadAbort?: AbortController;
  #pollAbort?: AbortController;
  #gate = new DestinationRequestGate();
  #loadedKey = "";

  #scopeKey(): string {
    if (!this.profileId) return "";
    if (!this.lockScope) return this.profileId;
    const filter = this.#cultureFilter();
    return `${this.profileId}|${this.preferredSiteRootKey.trim()}|${filter.kind}:${filter.kind === "culture" ? filter.culture : ""}`;
  }

  #cultureFilter(): StudioCultureFilter {
    if (!this.lockScope) return { kind: "unscoped" };
    if (this.cultureFilter) return this.cultureFilter;
    const culture = this.preferredCulture.trim();
    return culture ? { kind: "culture", culture } : { kind: "invariant" };
  }

  #scopedAssignments(): BusinessSiteAssignmentView[] {
    if (!this.lockScope) return this.assignments;
    const site = this.preferredSiteRootKey.trim();
    if (!site) return [];
    return this.assignments.filter((a) => (a.siteRootKey ?? "").trim() === site);
  }

  #visibleSources(sources: KnowledgeSourceView[] = this._sources): KnowledgeSourceView[] {
    if (!this.lockScope) return sources;
    return filterKnowledgeSourcesForStudioScope(
      sources,
      this.preferredSiteRootKey,
      undefined,
      this.#cultureFilter(),
    );
  }

  #applyPreferredExtractScope(): void {
    if (!this.lockScope) return;
    const site = this.preferredSiteRootKey.trim();
    if (site) this._extractSiteRootKey = site;
    const filter = this.#cultureFilter();
    this._extractCulture = filter.kind === "culture" ? filter.culture : "";
  }

  #clearScopeDependentUi(): void {
    this.#pollAbort?.abort();
    this._job = undefined;
    this._jobPolling = false;
    this._discover = undefined;
    this._preflight = undefined;
    this._selectedCandidateKeys = new Set();
    this._extractContentKeys = [];
    this._detail = undefined;
    this._inventory = undefined;
    this._inventoryQuery = "";
    this._inventorySourceId = "";
    this._knowledgeFormOpen = false;
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._editingCultureSharedSource = false;
    this.#editingOriginalSiteRootKey = "";
    this.#editingOriginalCulture = null;
    this.#editingSharedProfileSource = false;
    this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM };
  }

  override updated(changed: Map<string, unknown>): void {
    if (changed.has("profileId") && !this.profileId) {
      this.#reset();
      return;
    }

    const scopeChanged =
      changed.has("profileId") ||
      changed.has("active") ||
      changed.has("lockScope") ||
      changed.has("preferredSiteRootKey") ||
      changed.has("preferredCulture") ||
      changed.has("cultureFilter");

    if (scopeChanged && this.active && this.profileId) {
      const key = this.#scopeKey();
      if (key !== this.#loadedKey) {
        this.#clearScopeDependentUi();
        this.#applyPreferredExtractScope();
        void this.#reloadAll();
      } else {
        this.#applyPreferredExtractScope();
      }
    }

    if (
      !this.lockScope &&
      changed.has("assignments") &&
      !this._extractSiteRootKey &&
      this.assignments[0]?.siteRootKey
    ) {
      this._extractSiteRootKey = this.assignments[0].siteRootKey;
    }
  }

  override disconnectedCallback(): void {
    this.#loadAbort?.abort();
    this.#pollAbort?.abort();
    this.#gate.abort();
    super.disconnectedCallback();
  }

  #notify(detail: BiKnowledgeNotifyDetail): void {
    if (this._knowledgeFormOpen && detail.kind !== "message") {
      this._formProblem = detail.text ?? this.localize.term("contentStudio_biFailed");
    }
    this.dispatchEvent(
      new CustomEvent<BiKnowledgeNotifyDetail>("umbfy-bi-knowledge-notify", { detail, bubbles: true, composed: true }),
    );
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

  #reset(): void {
    this.#loadAbort?.abort();
    this.#pollAbort?.abort();
    this.#gate.abort();
    this.#loadedKey = "";
    this._sources = [];
    this._sourcesLoadFailed = false;
    this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM };
    this._knowledgeFormOpen = false;
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._extractSiteRootKey = this.lockScope
      ? this.preferredSiteRootKey.trim()
      : (this.assignments[0]?.siteRootKey ?? "");
    this._extractCulture = this.lockScope ? this.preferredCulture.trim() : "";
    this._extractContentKeys = [];
    this._includeDescendants = true;
    this._discover = undefined;
    this._preflight = undefined;
    this._selectedCandidateKeys = new Set();
    this._job = undefined;
    this._jobPolling = false;
    this._inventory = undefined;
    this._inventoryQuery = "";
    this._inventorySourceId = "";
    this._detail = undefined;
    this._documentLabels = {};
  }

  async #reloadAll(): Promise<void> {
    if (!this.profileId) return;
    const cultureFilter = this.#cultureFilter();
    if (this.lockScope && (!this.preferredSiteRootKey.trim() || cultureFilter.kind === "unresolved")) {
      this.#clearScopeDependentUi();
      this._sources = [];
      this._inventory = { items: [], total: 0, skip: 0, take: 50 };
      this.#loadedKey = this.#scopeKey();
      this._loading = false;
      return;
    }

    this.#loadAbort?.abort();
    const abort = new AbortController();
    this.#loadAbort = abort;
    const req = this.#gate.begin(abort.signal);
    this._loading = true;
    this._inventoryLoading = true;
    this._sourcesLoadFailed = false;
    this._discover = undefined;
    this._preflight = undefined;
    this._detail = undefined;
    try {
      // Fetch in parallel; commit uses the same completed source collection for any client filters.
      const [sourcesResult, inventoryResult] = await Promise.all([
        this.#fetchSources(req.signal),
        this.#fetchInventory(req.signal),
      ]);
      if (!req.isCurrent()) return;

      const sources = sourcesResult.sources;
      const inventory = inventoryResult;
      commitKnowledgeLoadResults({
        isCurrent: () => req.isCurrent(),
        sources,
        inventory,
        apply: (nextSources, nextInventory) => {
          this._sources = nextSources;
          this._inventory = nextInventory;
          if (sourcesResult.failed) this._sourcesLoadFailed = true;
        },
      });
      if (!req.isCurrent()) return;
      this.#loadedKey = this.#scopeKey();
      await this.#refreshEntityLabels(req.signal);
    } finally {
      if (req.isCurrent()) {
        this._loading = false;
        this._inventoryLoading = false;
      }
    }
  }

  async #fetchSources(signal?: AbortSignal): Promise<{ sources: KnowledgeSourceView[]; failed: boolean }> {
    if (!this.profileId) return { sources: [], failed: false };
    try {
      const sources = await fetchKnowledgeSources(this.profileId, () => this.#authConfig(), signal);
      return { sources, failed: false };
    } catch (e) {
      if (signal?.aborted) return { sources: [], failed: false };
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this.#notify({ kind: "forbidden", text: this.localize.term("contentStudio_biForbidden") });
      }
      return { sources: [], failed: true };
    }
  }

  #inventoryScopeQuery(): {
    siteRootKey?: string | null;
    culture?: string | null;
    cultureScoped?: boolean | null;
  } {
    if (!this.lockScope) return {};
    const site = this.preferredSiteRootKey.trim();
    const filter = this.#cultureFilter();
    if (!site || filter.kind === "unresolved") {
      return { siteRootKey: site || null, cultureScoped: true, culture: null };
    }
    if (filter.kind === "invariant") {
      return { siteRootKey: site, cultureScoped: true, culture: null };
    }
    if (filter.kind === "culture") {
      return { siteRootKey: site, cultureScoped: true, culture: filter.culture };
    }
    return { siteRootKey: site };
  }

  async #fetchInventory(signal?: AbortSignal): Promise<KnowledgeInventoryPage> {
    if (!this.profileId) return { items: [], total: 0, skip: 0, take: 50 };
    try {
      return await fetchKnowledgeInventory(
        this.profileId,
        {
          skip: 0,
          take: 50,
          q: this._inventoryQuery.trim() || null,
          sourceId: this._inventorySourceId.trim() || null,
          ...this.#inventoryScopeQuery(),
        },
        () => this.#authConfig(),
        signal,
      );
    } catch (e) {
      if (signal?.aborted) return { items: [], total: 0, skip: 0, take: 50 };
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this._sourcesLoadFailed = true;
      }
      return { items: [], total: 0, skip: 0, take: 50 };
    }
  }

  async #loadInventory(signal?: AbortSignal): Promise<void> {
    if (!this.profileId) return;
    this._inventoryLoading = true;
    try {
      const page = await this.#fetchInventory(signal);
      if (signal?.aborted) return;
      this._inventory = page;
    } finally {
      if (!signal?.aborted) this._inventoryLoading = false;
    }
  }

  async #loadSources(signal?: AbortSignal): Promise<void> {
    const result = await this.#fetchSources(signal);
    if (signal?.aborted) return;
    this._sources = result.sources;
    this._sourcesLoadFailed = result.failed;
    await this.#refreshEntityLabels(signal);
  }

  async #refreshEntityLabels(signal?: AbortSignal): Promise<void> {
    const ids = new Set<string>();
    for (const a of this.assignments) {
      if (a.siteRootKey) ids.add(a.siteRootKey);
    }
    if (this._extractSiteRootKey) ids.add(this._extractSiteRootKey);
    for (const key of this._extractContentKeys) ids.add(key);
    for (const source of this._sources) {
      if (source.siteRootKey) ids.add(source.siteRootKey);
      if (source.contentKey) ids.add(source.contentKey);
    }
    if (this._knowledgeForm.siteRootKey.trim()) ids.add(this._knowledgeForm.siteRootKey.trim());
    if (this._knowledgeForm.contentKey.trim()) ids.add(this._knowledgeForm.contentKey.trim());
    for (const c of this._discover?.candidates ?? []) {
      if (c.contentKey) ids.add(c.contentKey);
      if (c.siteRootKey) ids.add(c.siteRootKey);
    }
    const labels = await resolveDocumentLabels([...ids], () => this.#authConfig(), signal);
    if (!signal?.aborted) this._documentLabels = labels;
  }

  async #confirm(headline: string, content: string, confirmLabel: string, color: "danger" | "warning" = "danger") {
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: { headline, content, confirmLabel, color },
      });
      return true;
    } catch {
      return false;
    }
  }

  #handleMutateError(e: unknown): void {
    if (e instanceof ContentStudioRequestError) {
      if (e.status === 403) {
        this.#notify({ kind: "forbidden", text: this.localize.term("contentStudio_biForbidden") });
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
    this.#notify({ kind: "failed", text: this.localize.term("contentStudio_biFailed") });
  }

  async #pickDocumentKey(multiple = false): Promise<string[] | undefined> {
    if (!this.documentPickerAvailable) return undefined;
    try {
      const { UMB_DOCUMENT_PICKER_MODAL } = await import("@umbraco-cms/backoffice/document");
      const value = await umbOpenModal(this, UMB_DOCUMENT_PICKER_MODAL, {
        data: { multiple },
      });
      const selection = (value as { selection?: string[] } | undefined)?.selection;
      return selection?.filter(Boolean);
    } catch {
      return undefined;
    }
  }

  #scopeRequest() {
    return {
      siteRootKey: this._extractSiteRootKey.trim(),
      culture: this._extractCulture.trim() || null,
      contentKeys: this._extractContentKeys.length ? this._extractContentKeys : null,
      includeDescendants: this._includeDescendants,
    };
  }

  async #runDiscover(): Promise<void> {
    if (!this.profileId || !this.canManage || this._busy || this.readonly) return;
    const scope = this.#scopeRequest();
    if (!scope.siteRootKey) {
      this.#notify({ kind: "validation", text: this.localize.term("contentStudio_biKnowledgeSiteRequired") });
      return;
    }
    this._busy = true;
    this._preflight = undefined;
    try {
      this._discover = await discoverKnowledgeSources(this.profileId, scope, () => this.#authConfig());
      this._selectedCandidateKeys = new Set(
        (this._discover.candidates ?? []).filter((c) => !c.alreadyRegistered).map((c) => c.contentKey),
      );
      await this.#refreshEntityLabels();
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biKnowledgeDiscoverDone") });
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #runPreflight(): Promise<void> {
    if (!this.profileId || !this.canManage || this._busy || this.readonly) return;
    const scope = this.#scopeRequest();
    if (!scope.siteRootKey) {
      this.#notify({ kind: "validation", text: this.localize.term("contentStudio_biKnowledgeSiteRequired") });
      return;
    }
    this._busy = true;
    try {
      const selected = [...this._selectedCandidateKeys];
      this._preflight = await preflightKnowledgeExtraction(
        this.profileId,
        {
          ...scope,
          contentKeys: selected.length ? selected : scope.contentKeys,
        },
        () => this.#authConfig(),
      );
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #runExtract(): Promise<void> {
    if (!this.profileId || !this.canManage || this._busy || this.readonly || this._jobPolling) return;
    const scope = this.#scopeRequest();
    if (!scope.siteRootKey) {
      this.#notify({ kind: "validation", text: this.localize.term("contentStudio_biKnowledgeSiteRequired") });
      return;
    }

    const ok = await this.#confirm(
      this.localize.term("contentStudio_biKnowledgeExtractConfirmTitle"),
      this.localize.term("contentStudio_biKnowledgeExtractConfirmBody"),
      this.localize.term("contentStudio_biKnowledgeExtract"),
      "warning",
    );
    if (!ok) return;

    this._busy = true;
    try {
      if (!this._preflight) {
        const selected = [...this._selectedCandidateKeys];
        this._preflight = await preflightKnowledgeExtraction(
          this.profileId,
          {
            ...scope,
            contentKeys: selected.length ? selected : scope.contentKeys,
          },
          () => this.#authConfig(),
        );
      }
      if (!this._preflight.canExtract) {
        this.#notify({
          kind: "validation",
          text:
            this._preflight.blockingReasons.join("\n") ||
            this.localize.term("contentStudio_biKnowledgeCannotExtract"),
        });
        return;
      }

      const selected = [...this._selectedCandidateKeys];
      const job = await startKnowledgeExtractionJob(
        this.profileId,
        {
          ...scope,
          contentKeys: selected.length ? selected : scope.contentKeys,
          idempotencyKey: crypto.randomUUID(),
        },
        () => this.#authConfig(),
      );
      this._job = job;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biKnowledgeExtractStarted") });
      await this.#pollJob(job.id);
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #pollJob(jobId: string): Promise<void> {
    if (!this.profileId) return;
    this.#pollAbort?.abort();
    const abort = new AbortController();
    this.#pollAbort = abort;
    this._jobPolling = true;
    try {
      const terminal = await pollKnowledgeExtractionJobUntilTerminal(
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
      await Promise.all([this.#loadSources(abort.signal), this.#loadInventory(abort.signal)]);
      if (terminal.state === "Completed") {
        this.#notify({ kind: "message", text: this.localize.term("contentStudio_biKnowledgeExtractCompleted") });
      } else if (terminal.state === "Cancelled") {
        this.#notify({ kind: "message", text: this.localize.term("contentStudio_biKnowledgeExtractCancelled") });
      } else {
        this.#notify({
          kind: "validation",
          text: terminal.failureMessage || this.localize.term("contentStudio_biKnowledgeExtractFailed"),
        });
      }
    } catch (e) {
      if (abort.signal.aborted) return;
      this.#handleMutateError(e);
    } finally {
      if (!abort.signal.aborted) this._jobPolling = false;
    }
  }

  async #cancelJob(): Promise<void> {
    if (!this.profileId || !this._job || !this.canManage || this._busy) return;
    if (!isActiveKnowledgeJobState(this._job.state) && !this._job.cancelRequested) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biKnowledgeCancelTitle"),
      this.localize.term("contentStudio_biKnowledgeCancelBody"),
      this.localize.term("contentStudio_biKnowledgeCancel"),
      "warning",
    );
    if (!ok) return;
    this._busy = true;
    try {
      this._job = await cancelKnowledgeExtractionJob(this.profileId, this._job.id, () => this.#authConfig());
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biKnowledgeCancelRequested") });
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #reextract(source: KnowledgeSourceView): Promise<void> {
    if (!this.canManage || this.readonly || this._busy || this._jobPolling) return;
    if (source.contentAccessible === false) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biKnowledgeReextractTitle"),
      this.localize.term("contentStudio_biKnowledgeReextractBody"),
      this.localize.term("contentStudio_biKnowledgeReextract"),
      "warning",
    );
    if (!ok) return;
    this._busy = true;
    try {
      const job = await reextractKnowledgeSource(source.id, () => this.#authConfig());
      this._job = job;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biKnowledgeExtractStarted") });
      await this.#pollJob(job.id);
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #openSourceDetail(source: KnowledgeSourceView): Promise<void> {
    if (this.lockScope && !this.#visibleSources().some((s) => s.id === source.id)) {
      return;
    }
    this._detailLoading = true;
    this._detail = undefined;
    this._inventorySourceId = source.id;
    const req = this.#gate.begin();
    try {
      this._detail = await fetchKnowledgeSourceDetail(source.id, () => this.#authConfig(), req.signal);
      if (!req.isCurrent()) return;
      await this.#loadInventory(req.signal);
      if (!req.isCurrent()) return;
      await this.#refreshEntityLabels(req.signal);
    } catch (e) {
      if (req.signal.aborted) return;
      this.#handleMutateError(e);
    } finally {
      if (req.isCurrent()) this._detailLoading = false;
    }
  }

  /** The list below showed only what was read from this source; without the sidebar it shows everything again. */
  #closeSourceDetail(): void {
    this._detail = undefined;
    this._detailLoading = false;
    this._inventorySourceId = "";
    void this.#loadInventory(this.#gate.begin().signal);
  }

  async #deleteExtracted(source: KnowledgeSourceView, deleteSource: boolean): Promise<void> {
    if (!this.canManage || this.readonly || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term(
        deleteSource ? "contentStudio_biKnowledgeDeleteSourceTitle" : "contentStudio_biKnowledgeDeleteItemsTitle",
      ),
      this.localize.term(
        deleteSource ? "contentStudio_biKnowledgeDeleteSourceBody" : "contentStudio_biKnowledgeDeleteItemsBody",
      ),
      this.localize.term("contentStudio_biKnowledgeDelete"),
    );
    if (!ok) return;
    this._busy = true;
    try {
      await deleteKnowledgeItems(
        source.id,
        { expectedSourceRevision: source.revision, deleteSource },
        () => this.#authConfig(),
      );
      if (this._detail?.source.id === source.id) this._detail = undefined;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biSaved") });
      await Promise.all([this.#loadSources(), this.#loadInventory()]);
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  #toggleCandidate(contentKey: string): void {
    const next = new Set(this._selectedCandidateKeys);
    if (next.has(contentKey)) next.delete(contentKey);
    else next.add(contentKey);
    this._selectedCandidateKeys = next;
    this._preflight = undefined;
  }

  #startKnowledgeRegister(kind: "Manual" | "ContentNode"): void {
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._editingCultureSharedSource = false;
    this.#editingOriginalSiteRootKey = "";
    this.#editingOriginalCulture = null;
    this.#editingSharedProfileSource = false;
    const site =
      (this.lockScope ? this.preferredSiteRootKey.trim() : "") ||
      this._extractSiteRootKey ||
      this.assignments[0]?.siteRootKey ||
      "";
    const filter = this.#cultureFilter();
    const culture = this.lockScope
      ? filter.kind === "culture"
        ? filter.culture
        : ""
      : this._extractCulture;
    this._knowledgeForm = {
      ...EMPTY_KNOWLEDGE_FORM,
      sourceKind: kind,
      siteRootKey: site,
      culture,
    };
    this._formProblem = "";
    this._knowledgeFormOpen = true;
  }

  #startKnowledgeEdit(source: KnowledgeSourceView): void {
    if (source.contentAccessible === false) return;
    this._editingKnowledgeId = source.id;
    this._editingKnowledgeRevision = source.revision;
    // Website-shared (site + empty culture) keeps empty culture. Profile-shared may keep a specific culture.
    this._editingCultureSharedSource = isWebsiteSharedKnowledgeSource(source);
    this.#editingSharedProfileSource = isSharedProfileKnowledgeSource(source);
    this.#editingOriginalSiteRootKey = (source.siteRootKey ?? "").trim();
    this.#editingOriginalCulture = (source.culture ?? "").trim() || null;
    this._knowledgeForm = {
      sourceKind: source.sourceKind,
      contentKey: source.contentKey ?? "",
      siteRootKey: source.siteRootKey,
      culture: source.culture,
      displayLabel: source.displayLabel ?? "",
      manualText: source.manualText ?? "",
    };
    this._formProblem = "";
    this._knowledgeFormOpen = true;
  }

  async #saveKnowledge(): Promise<void> {
    if (!this.profileId || !this.canManage || this._busy || this.readonly) return;
    const form = this._knowledgeForm;
    // Edits preserve original website independently; website-shared keeps empty culture;
    // profile-shared keeps its own culture (not converted to the Studio selection).
    const siteRootKey = this._editingKnowledgeId
      ? this.#editingSharedProfileSource
        ? ""
        : this.#editingOriginalSiteRootKey || form.siteRootKey.trim()
      : form.siteRootKey.trim();
    let culture: string | null;
    if (this._editingCultureSharedSource) {
      culture = null;
    } else if (this._editingKnowledgeId && this.#editingSharedProfileSource) {
      culture = this.#editingOriginalCulture;
    } else {
      culture = form.culture.trim() || null;
    }
    const payload = {
      sourceKind: form.sourceKind,
      contentKey: form.sourceKind === "ContentNode" ? form.contentKey.trim() || null : null,
      siteRootKey,
      culture,
      displayLabel: form.displayLabel.trim() || null,
      manualText: form.sourceKind === "Manual" ? form.manualText : null,
      expectedRevision: this._editingKnowledgeRevision ?? null,
    };
    if (!payload.siteRootKey && !(this._editingKnowledgeId && this.#editingSharedProfileSource)) {
      this.#notify({ kind: "validation", text: this.localize.term("contentStudio_biKnowledgeSiteRequired") });
      return;
    }

    this._busy = true;
    this._formProblem = "";
    try {
      if (this._editingKnowledgeId) {
        await updateKnowledgeSource(this._editingKnowledgeId, payload, () => this.#authConfig());
      } else {
        await registerKnowledgeSource(this.profileId, payload, () => this.#authConfig());
      }
      this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM };
      this._editingKnowledgeId = undefined;
      this._knowledgeFormOpen = false;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biSaved") });
      await this.#loadSources();
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #deleteKnowledge(source: KnowledgeSourceView): Promise<void> {
    if (!this.canManage || this._busy || this.readonly) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biKnowledgeDeleteSourceTitle"),
      this.localize.term("contentStudio_biKnowledgeDeleteSourceBody"),
      this.localize.term("contentStudio_biKnowledgeDelete"),
    );
    if (!ok) return;
    this._busy = true;
    try {
      await deleteKnowledgeSource(source.id, source.revision, () => this.#authConfig());
      if (this._detail?.source.id === source.id) this._detail = undefined;
      this.#notify({ kind: "message", text: this.localize.term("contentStudio_biSaved") });
      await Promise.all([this.#loadSources(), this.#loadInventory()]);
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._busy = false;
    }
  }

  async #pickExtractSiteRoot(): Promise<void> {
    if (this.lockScope) {
      this.#applyPreferredExtractScope();
      return;
    }
    const keys = await this.#pickDocumentKey(false);
    const key = keys?.[0];
    if (!key) return;
    this._extractSiteRootKey = key;
    void this.#refreshEntityLabels();
  }

  async #pickExtractContent(): Promise<void> {
    const keys = await this.#pickDocumentKey(true);
    if (!keys?.length) return;
    const merged = new Set([...this._extractContentKeys, ...keys]);
    this._extractContentKeys = [...merged];
    void this.#refreshEntityLabels();
  }

  async #pickFormSiteRoot(): Promise<void> {
    if (this._editingKnowledgeId) {
      if (this.#editingSharedProfileSource) {
        this._knowledgeForm = {
          ...this._knowledgeForm,
          siteRootKey: "",
          culture: this.#editingOriginalCulture ?? "",
        };
        return;
      }
      if (this.#editingOriginalSiteRootKey) {
        this._knowledgeForm = { ...this._knowledgeForm, siteRootKey: this.#editingOriginalSiteRootKey };
        return;
      }
    }
    if (this.lockScope) {
      const site = this.preferredSiteRootKey.trim();
      if (site) this._knowledgeForm = { ...this._knowledgeForm, siteRootKey: site };
      return;
    }
    const keys = await this.#pickDocumentKey(false);
    const key = keys?.[0];
    if (!key) return;
    this._knowledgeForm = { ...this._knowledgeForm, siteRootKey: key };
    void this.#refreshEntityLabels();
  }

  async #pickFormContent(): Promise<void> {
    const keys = await this.#pickDocumentKey(false);
    const key = keys?.[0];
    if (!key) return;
    this._knowledgeForm = { ...this._knowledgeForm, contentKey: key, sourceKind: "ContentNode" };
    void this.#refreshEntityLabels();
  }

  #onChildEvent(e: Event): void {
    const type = e.type;
    const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;

    switch (type) {
      case "umbfy-bi-knowledge-extract-site-change":
        if (this.lockScope) {
          this.#applyPreferredExtractScope();
          break;
        }
        this._extractSiteRootKey = String(detail?.siteRootKey ?? "");
        void this.#refreshEntityLabels();
        break;
      case "umbfy-bi-knowledge-extract-culture-change":
        if (this.lockScope) {
          this._extractCulture = this.preferredCulture.trim();
          break;
        }
        this._extractCulture = String(detail?.culture ?? "");
        break;
      case "umbfy-bi-knowledge-include-descendants-change":
        this._includeDescendants = Boolean(detail?.includeDescendants);
        break;
      case "umbfy-bi-knowledge-remove-extract-content":
        this._extractContentKeys = this._extractContentKeys.filter((k) => k !== detail?.contentKey);
        break;
      case "umbfy-bi-knowledge-pick-extract-site":
        void this.#pickExtractSiteRoot();
        break;
      case "umbfy-bi-knowledge-pick-extract-content":
        void this.#pickExtractContent();
        break;
      case "umbfy-bi-knowledge-discover":
        void this.#runDiscover();
        break;
      case "umbfy-bi-knowledge-preflight":
        void this.#runPreflight();
        break;
      case "umbfy-bi-knowledge-extract":
        void this.#runExtract();
        break;
      case "umbfy-bi-knowledge-cancel-job":
        void this.#cancelJob();
        break;
      case "umbfy-bi-knowledge-toggle-candidate":
        this.#toggleCandidate(String(detail?.contentKey ?? ""));
        break;
      case "umbfy-bi-knowledge-register":
        this.#startKnowledgeRegister(detail?.kind as "Manual" | "ContentNode");
        break;
      case "umbfy-bi-knowledge-edit":
        this.#startKnowledgeEdit(detail?.source as KnowledgeSourceView);
        break;
      case "umbfy-bi-knowledge-open-detail":
        void this.#openSourceDetail(detail?.source as KnowledgeSourceView);
        break;
      case "umbfy-bi-knowledge-reextract":
        void this.#reextract(detail?.source as KnowledgeSourceView);
        break;
      case "umbfy-bi-knowledge-delete-items":
        void this.#deleteExtracted(detail?.source as KnowledgeSourceView, false);
        break;
      case "umbfy-bi-knowledge-delete-source":
        void this.#deleteKnowledge(detail?.source as KnowledgeSourceView);
        break;
      case "umbfy-bi-knowledge-form-change": {
        const patch = { ...(detail?.patch as Partial<KnowledgeFormState>) };
        if (this._editingKnowledgeId) {
          if (this.#editingSharedProfileSource) {
            patch.siteRootKey = "";
            patch.culture = this.#editingOriginalCulture ?? "";
          } else {
            if (this.#editingOriginalSiteRootKey) patch.siteRootKey = this.#editingOriginalSiteRootKey;
            if (this._editingCultureSharedSource) patch.culture = "";
          }
        } else if (this.lockScope) {
          const site = this.preferredSiteRootKey.trim();
          if (site) patch.siteRootKey = site;
          const filter = this.#cultureFilter();
          if (filter.kind === "culture") patch.culture = filter.culture;
        }
        this._knowledgeForm = { ...this._knowledgeForm, ...patch };
        break;
      }
      case "umbfy-bi-knowledge-save":
        void this.#saveKnowledge();
        break;
      case "umbfy-bi-knowledge-discard-form":
        this._knowledgeFormOpen = false;
        break;
      case "umbfy-bi-knowledge-pick-form-site":
        void this.#pickFormSiteRoot();
        break;
      case "umbfy-bi-knowledge-pick-form-content":
        void this.#pickFormContent();
        break;
      case "umbfy-bi-knowledge-inventory-query-change":
        this._inventoryQuery = String(detail?.query ?? "");
        break;
      case "umbfy-bi-knowledge-inventory-reload": {
        const req = this.#gate.begin();
        void this.#loadInventory(req.signal);
        break;
      }
      case "umbfy-bi-knowledge-inventory-clear-filter": {
        this._inventorySourceId = "";
        this._detail = undefined;
        const req = this.#gate.begin();
        void this.#loadInventory(req.signal);
        break;
      }
      default:
        break;
    }
  }

  override render() {
    if (!this.profileId) return nothing;
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_biLoading")}</span>
      </div>`;
    }
    if (this._sourcesLoadFailed && !this.canManage) {
      return html`<uui-box>
        <p class="warn" role="status">${this.localize.term("contentStudio_biKnowledgePermissionDenied")}</p>
      </uui-box>`;
    }

    const jobActive = this._job ? isActiveKnowledgeJobState(this._job.state) || this._jobPolling : false;
    const childEvents = this.#onChildEvent.bind(this);
    const visibleSources = this.#visibleSources();
    const scopedAssignments = this.#scopedAssignments();

    return html`
      <div @umbfy-bi-knowledge-extract-site-change=${childEvents} @umbfy-bi-knowledge-extract-culture-change=${childEvents}
        @umbfy-bi-knowledge-include-descendants-change=${childEvents}
        @umbfy-bi-knowledge-remove-extract-content=${childEvents} @umbfy-bi-knowledge-pick-extract-site=${childEvents}
        @umbfy-bi-knowledge-pick-extract-content=${childEvents} @umbfy-bi-knowledge-discover=${childEvents}
        @umbfy-bi-knowledge-preflight=${childEvents} @umbfy-bi-knowledge-extract=${childEvents}
        @umbfy-bi-knowledge-cancel-job=${childEvents} @umbfy-bi-knowledge-toggle-candidate=${childEvents}
        @umbfy-bi-knowledge-register=${childEvents} @umbfy-bi-knowledge-edit=${childEvents}
        @umbfy-bi-knowledge-open-detail=${childEvents} @umbfy-bi-knowledge-reextract=${childEvents}
        @umbfy-bi-knowledge-delete-items=${childEvents} @umbfy-bi-knowledge-delete-source=${childEvents}
        @umbfy-bi-knowledge-form-change=${childEvents} @umbfy-bi-knowledge-save=${childEvents}
        @umbfy-bi-knowledge-discard-form=${childEvents} @umbfy-bi-knowledge-pick-form-site=${childEvents}
        @umbfy-bi-knowledge-pick-form-content=${childEvents} @umbfy-bi-knowledge-inventory-query-change=${childEvents}
        @umbfy-bi-knowledge-inventory-reload=${childEvents} @umbfy-bi-knowledge-inventory-clear-filter=${childEvents}
      >
        <umbfy-content-studio-bi-knowledge-extraction-panel
          .canManage=${this.canManage}
          .readonly=${this.readonly}
          .busy=${this._busy}
          .jobActive=${jobActive}
          .jobPolling=${this._jobPolling}
          .documentPickerAvailable=${this.documentPickerAvailable}
          .assignments=${scopedAssignments}
          .languages=${this.languages}
          .extractSiteRootKey=${this._extractSiteRootKey}
          .extractCulture=${this._extractCulture}
          .extractContentKeys=${this._extractContentKeys}
          .includeDescendants=${this._includeDescendants}
          .discover=${this._discover}
          .preflight=${this._preflight}
          .job=${this._job}
          .selectedCandidateKeys=${[...this._selectedCandidateKeys]}
          .documentLabels=${this._documentLabels}
          .coverageSources=${visibleSources}
        ></umbfy-content-studio-bi-knowledge-extraction-panel>

        <umbfy-content-studio-bi-knowledge-source-selection
          .sources=${visibleSources}
          .canManage=${this.canManage}
          .readonly=${this.readonly}
          .busy=${this._busy}
          .jobPolling=${this._jobPolling}
          .knowledgeFormOpen=${this._knowledgeFormOpen}
          .formProblem=${this._formProblem}
          .knowledgeForm=${this._knowledgeForm}
          .documentPickerAvailable=${this.documentPickerAvailable}
          .languages=${this.languages}
          .documentLabels=${this._documentLabels}
          .distinguishSharedScope=${this.lockScope}
        ></umbfy-content-studio-bi-knowledge-source-selection>

        <umbfy-content-studio-bi-knowledge-inventory
          .inventory=${this._inventory}
          .inventoryQuery=${this._inventoryQuery}
          .inventoryLoading=${this._inventoryLoading}
          .inventorySourceId=${this._inventorySourceId}
          .documentLabels=${this._documentLabels}
        ></umbfy-content-studio-bi-knowledge-inventory>

        ${this._detailLoading || this._detail
          ? html`<umbfy-content-studio-sidebar
              .headline=${this.localize.term("contentStudio_biKnowledgeEvidence")}
              @sidebar-close=${() => this.#closeSourceDetail()}
            >
              <umbfy-content-studio-bi-knowledge-source-detail
                .detailLoading=${this._detailLoading}
                .detail=${this._detail}
                .documentLabels=${this._documentLabels}
              ></umbfy-content-studio-bi-knowledge-source-detail>
            </umbfy-content-studio-sidebar>`
          : nothing}
      </div>
    `;
  }

  static override styles = [
    knowledgeSharedStyles,
    css`
      .warn {
        color: var(--uui-color-danger);
      }
    `,
  ];
}

export default ContentStudioBiKnowledgeElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge": ContentStudioBiKnowledgeElement;
  }
}