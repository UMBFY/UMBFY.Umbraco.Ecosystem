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
  knowledgeSourceStatusTermKey,
  pollKnowledgeExtractionJobUntilTerminal,
  preflightKnowledgeExtraction,
  reextractKnowledgeSource,
  startKnowledgeExtractionJob,
  summarizeKnowledgeCoverage,
  type KnowledgeDiscoverResponse,
  type KnowledgeEligibleContentView,
  type KnowledgeExtractionJobView,
  type KnowledgeExtractionPreflightResult,
  type KnowledgeInventoryPage,
  type KnowledgeItemView,
  type KnowledgeSourceDetailView,
} from "../api/content-studio-knowledge-extraction.api.js";
import {
  entityLabelOrShort,
  resolveDocumentLabels,
  type ContentStudioEntityLabel,
} from "../api/content-studio-entity-labels.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import type { ContentStudioLanguage } from "../api/content-studio-languages.js";

type KnowledgeFormState = {
  sourceKind: string;
  contentKey: string;
  siteRootKey: string;
  culture: string;
  displayLabel: string;
  manualText: string;
};

const EMPTY_KNOWLEDGE_FORM: KnowledgeFormState = {
  sourceKind: "Manual",
  contentKey: "",
  siteRootKey: "",
  culture: "",
  displayLabel: "",
  manualText: "",
};

export type BiKnowledgeNotifyDetail = {
  kind: "message" | "validation" | "forbidden" | "conflict" | "failed";
  text?: string;
};

/**
 * Knowledge sources + deterministic extraction UX for Business Intelligence.
 * Owns its load lifecycle for sources/inventory/jobs; shell keeps Business/Brand dirty tracking.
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

  @state() private _sources: KnowledgeSourceView[] = [];
  @state() private _sourcesLoadFailed = false;
  @state() private _loading = false;
  @state() private _busy = false;
  @state() private _documentLabels: Record<string, ContentStudioEntityLabel> = {};

  @state() private _knowledgeForm: KnowledgeFormState = { ...EMPTY_KNOWLEDGE_FORM };
  @state() private _knowledgeFormOpen = false;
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
    if (changed.has("profileId") && !this.profileId) {
      this.#reset();
    }
    if (changed.has("assignments") && !this._extractSiteRootKey && this.assignments[0]?.siteRootKey) {
      this._extractSiteRootKey = this.assignments[0].siteRootKey;
    }
  }

  override disconnectedCallback(): void {
    this.#loadAbort?.abort();
    this.#pollAbort?.abort();
    super.disconnectedCallback();
  }

  #notify(detail: BiKnowledgeNotifyDetail): void {
    this.dispatchEvent(new CustomEvent<BiKnowledgeNotifyDetail>("umbfy-bi-knowledge-notify", { detail, bubbles: true, composed: true }));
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
    this.#loadedProfileId = "";
    this._sources = [];
    this._sourcesLoadFailed = false;
    this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM };
    this._knowledgeFormOpen = false;
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._extractSiteRootKey = this.assignments[0]?.siteRootKey ?? "";
    this._extractCulture = "";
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
    this.#loadAbort?.abort();
    const abort = new AbortController();
    this.#loadAbort = abort;
    this._loading = true;
    this._sourcesLoadFailed = false;
    this._discover = undefined;
    this._preflight = undefined;
    this._detail = undefined;
    try {
      await Promise.all([
        this.#loadSources(abort.signal),
        this.#loadInventory(abort.signal),
      ]);
      if (!abort.signal.aborted) this.#loadedProfileId = this.profileId;
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  async #loadSources(signal?: AbortSignal): Promise<void> {
    if (!this.profileId) return;
    try {
      this._sources = await fetchKnowledgeSources(this.profileId, () => this.#authConfig(), signal);
      if (!signal?.aborted) await this.#refreshEntityLabels(signal);
    } catch (e) {
      if (signal?.aborted) return;
      this._sources = [];
      this._sourcesLoadFailed = true;
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this.#notify({ kind: "forbidden", text: this.localize.term("contentStudio_biForbidden") });
      }
    }
  }

  async #loadInventory(signal?: AbortSignal): Promise<void> {
    if (!this.profileId) return;
    this._inventoryLoading = true;
    try {
      this._inventory = await fetchKnowledgeInventory(
        this.profileId,
        {
          skip: 0,
          take: 50,
          q: this._inventoryQuery.trim() || null,
          sourceId: this._inventorySourceId.trim() || null,
        },
        () => this.#authConfig(),
        signal,
      );
    } catch (e) {
      if (signal?.aborted) return;
      this._inventory = { items: [], total: 0, skip: 0, take: 50 };
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this._sourcesLoadFailed = true;
      }
    } finally {
      if (!signal?.aborted) this._inventoryLoading = false;
    }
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

  #labelDocument(id: string): string {
    return entityLabelOrShort(this._documentLabels, id);
  }

  #sourceDisplayLabel(source: KnowledgeSourceView): string {
    if (source.contentAccessible === false) {
      return this.localize.term("contentStudio_biContentInaccessible");
    }
    if (source.displayLabel?.trim()) return source.displayLabel.trim();
    if (source.contentKey) return this.#labelDocument(source.contentKey);
    return source.sourceKind;
  }

  #statusLabel(status: string): string {
    return this.localize.term(`contentStudio_${knowledgeSourceStatusTermKey(status)}`);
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

  async #pickExtractSiteRoot(): Promise<void> {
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

  #removeExtractContent(key: string): void {
    this._extractContentKeys = this._extractContentKeys.filter((k) => k !== key);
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
        (this._discover.candidates ?? [])
          .filter((c) => !c.alreadyRegistered)
          .map((c) => c.contentKey),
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
    this._detailLoading = true;
    this._detail = undefined;
    this._inventorySourceId = source.id;
    try {
      this._detail = await fetchKnowledgeSourceDetail(source.id, () => this.#authConfig());
      await this.#loadInventory();
      await this.#refreshEntityLabels();
    } catch (e) {
      this.#handleMutateError(e);
    } finally {
      this._detailLoading = false;
    }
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

  #toggleCandidate(key: string): void {
    const next = new Set(this._selectedCandidateKeys);
    if (next.has(key)) next.delete(key);
    else next.add(key);
    this._selectedCandidateKeys = next;
    this._preflight = undefined;
  }

  #startKnowledgeRegister(kind: "Manual" | "ContentNode"): void {
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._knowledgeForm = {
      ...EMPTY_KNOWLEDGE_FORM,
      sourceKind: kind,
      siteRootKey: this._extractSiteRootKey || this.assignments[0]?.siteRootKey || "",
      culture: this._extractCulture,
    };
    this._knowledgeFormOpen = true;
  }

  #startKnowledgeEdit(source: KnowledgeSourceView): void {
    if (source.contentAccessible === false) return;
    this._editingKnowledgeId = source.id;
    this._editingKnowledgeRevision = source.revision;
    this._knowledgeForm = {
      sourceKind: source.sourceKind,
      contentKey: source.contentKey ?? "",
      siteRootKey: source.siteRootKey,
      culture: source.culture,
      displayLabel: source.displayLabel ?? "",
      manualText: source.manualText ?? "",
    };
    this._knowledgeFormOpen = true;
  }

  async #saveKnowledge(): Promise<void> {
    if (!this.profileId || !this.canManage || this._busy || this.readonly) return;
    const form = this._knowledgeForm;
    const payload = {
      sourceKind: form.sourceKind,
      contentKey: form.sourceKind === "ContentNode" ? form.contentKey.trim() || null : null,
      siteRootKey: form.siteRootKey.trim(),
      culture: form.culture.trim() || null,
      displayLabel: form.displayLabel.trim() || null,
      manualText: form.sourceKind === "Manual" ? form.manualText : null,
      expectedRevision: this._editingKnowledgeRevision ?? null,
    };
    if (!payload.siteRootKey) {
      this.#notify({ kind: "validation", text: this.localize.term("contentStudio_biKnowledgeSiteRequired") });
      return;
    }

    this._busy = true;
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

  async #pickFormSiteRoot(): Promise<void> {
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

    const coverage = summarizeKnowledgeCoverage(this._sources);

    return html`
      ${this.#renderExtractionPanel(coverage)}
      ${this.#renderSources()}
      ${this.#renderInventory()}
      ${this.#renderDetail()}
    `;
  }

  #renderExtractionPanel(coverage: ReturnType<typeof summarizeKnowledgeCoverage>) {
    const ro = this.readonly;
    const jobActive = this._job ? isActiveKnowledgeJobState(this._job.state) || this._jobPolling : false;

    return html`
      <uui-box headline=${this.localize.term("contentStudio_biKnowledgeExtraction")}>
        <p class="meta">${this.localize.term("contentStudio_biKnowledgeExtractionHelp")}</p>

        <section class="coverage" aria-label=${this.localize.term("contentStudio_biKnowledgeCoverage")}>
          <h3>${this.localize.term("contentStudio_biKnowledgeCoverage")}</h3>
          <ul class="coverage-list">
            <li>${this.localize.term("contentStudio_biKnowledgeCoverageTotal")}: <strong>${coverage.total}</strong></li>
            <li>${this.#statusLabel("Extracted")}: <strong>${coverage.extracted}</strong></li>
            <li>${this.#statusLabel("Stale")}: <strong>${coverage.stale}</strong></li>
            <li>${this.#statusLabel("Registered")}: <strong>${coverage.registered}</strong></li>
            <li>${this.#statusLabel("Failed")}: <strong>${coverage.failed}</strong></li>
            <li>${this.localize.term("contentStudio_biKnowledgeCoverageItems")}: <strong>${coverage.itemCount}</strong></li>
          </ul>
        </section>

        ${this.canManage && !ro
          ? html`
              <div class="grid">
                <uui-form-layout-item>
                  <uui-label slot="label">${this.localize.term("contentStudio_biAssignments")}</uui-label>
                  <div class="row">
                    ${this.documentPickerAvailable
                      ? html`<uui-button look="secondary" .disabled=${this._busy || jobActive} @click=${() => void this.#pickExtractSiteRoot()}
                          >${this.localize.term("contentStudio_biPickWebsite")}</uui-button
                        >`
                      : nothing}
                    ${this.assignments.length
                      ? html`<select
                          .value=${this._extractSiteRootKey}
                          ?disabled=${this._busy || jobActive}
                          @change=${(e: Event) => {
                            this._extractSiteRootKey = (e.target as HTMLSelectElement).value;
                            void this.#refreshEntityLabels();
                          }}
                        >
                          <option value=""></option>
                          ${this.assignments.map(
                            (a) => html`<option value=${a.siteRootKey} ?selected=${a.siteRootKey === this._extractSiteRootKey}>
                              ${this.#labelDocument(a.siteRootKey)}
                            </option>`,
                          )}
                        </select>`
                      : nothing}
                  </div>
                  ${this._extractSiteRootKey
                    ? html`<span class="meta"
                        >${this.localize.term("contentStudio_biSelectedEntity")}:
                        ${this.#labelDocument(this._extractSiteRootKey)}</span
                      >`
                    : nothing}
                </uui-form-layout-item>

                <uui-form-layout-item>
                  <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
                  ${this.languages.length
                    ? html`<select
                        .value=${this._extractCulture}
                        ?disabled=${this._busy || jobActive}
                        @change=${(e: Event) => {
                          this._extractCulture = (e.target as HTMLSelectElement).value;
                        }}
                      >
                        <option value=""></option>
                        ${this.languages.map(
                          (lang) => html`<option value=${lang.isoCode} ?selected=${lang.isoCode === this._extractCulture}>
                            ${lang.name} (${lang.isoCode})
                          </option>`,
                        )}
                      </select>`
                    : html`<uui-input
                        label=${this.localize.term("contentStudio_biLanguage")}
                        .value=${this._extractCulture}
                        ?readonly=${this._busy || jobActive}
                        @input=${(e: Event) => {
                          this._extractCulture = (e.target as HTMLInputElement).value;
                        }}
                      ></uui-input>`}
                </uui-form-layout-item>
              </div>

              <uui-form-layout-item>
                <uui-label slot="label">${this.localize.term("contentStudio_biKnowledgeContentScope")}</uui-label>
                <div class="row">
                  ${this.documentPickerAvailable
                    ? html`<uui-button look="secondary" .disabled=${this._busy || jobActive} @click=${() => void this.#pickExtractContent()}
                        >${this.localize.term("contentStudio_biPickContent")}</uui-button
                      >`
                    : nothing}
                  <label class="check">
                    <input
                      type="checkbox"
                      .checked=${this._includeDescendants}
                      ?disabled=${this._busy || jobActive}
                      @change=${(e: Event) => {
                        this._includeDescendants = (e.target as HTMLInputElement).checked;
                      }}
                    />
                    ${this.localize.term("contentStudio_biKnowledgeIncludeDescendants")}
                  </label>
                </div>
                ${this._extractContentKeys.length
                  ? html`<ul class="chips">
                      ${this._extractContentKeys.map(
                        (key) => html`<li>
                          ${this.#labelDocument(key)}
                          <uui-button look="secondary" .disabled=${this._busy || jobActive} @click=${() => this.#removeExtractContent(key)}
                            >×</uui-button
                          >
                        </li>`,
                      )}
                    </ul>`
                  : html`<p class="meta">${this.localize.term("contentStudio_biKnowledgeContentScopeHint")}</p>`}
              </uui-form-layout-item>

              <div class="actions">
                <uui-button look="secondary" .disabled=${this._busy || jobActive} @click=${() => void this.#runDiscover()}
                  >${this.localize.term("contentStudio_biKnowledgeDiscover")}</uui-button
                >
                <uui-button look="secondary" .disabled=${this._busy || jobActive} @click=${() => void this.#runPreflight()}
                  >${this.localize.term("contentStudio_biKnowledgePreflight")}</uui-button
                >
                <uui-button look="primary" .disabled=${this._busy || jobActive} @click=${() => void this.#runExtract()}
                  >${this.localize.term("contentStudio_biKnowledgeExtract")}</uui-button
                >
                ${jobActive
                  ? html`<uui-button look="secondary" color="danger" .disabled=${this._busy} @click=${() => void this.#cancelJob()}
                      >${this.localize.term("contentStudio_biKnowledgeCancel")}</uui-button
                    >`
                  : nothing}
              </div>
            `
          : nothing}

        ${this.#renderDiscoverPreview()}
        ${this.#renderPreflight()}
        ${this.#renderJobProgress()}
      </uui-box>
    `;
  }

  #renderDiscoverPreview() {
    const discover = this._discover;
    if (!discover) return nothing;
    return html`
      <section class="panel">
        <h3>${this.localize.term("contentStudio_biKnowledgeDiscoverPreview")}</h3>
        ${discover.truncated
          ? html`<p class="warn" role="status">
              ${this.localize.term("contentStudio_biKnowledgeDiscoverTruncated", String(discover.truncatedAt))}
            </p>`
          : nothing}
        ${!discover.candidates.length
          ? html`<p class="meta">${this.localize.term("contentStudio_biKnowledgeDiscoverEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th></th>
                  <th>${this.localize.term("contentStudio_biPickContent")}</th>
                  <th>${this.localize.term("contentStudio_biFieldKind")}</th>
                  <th>${this.localize.term("contentStudio_biStatus")}</th>
                </tr>
              </thead>
              <tbody>
                ${discover.candidates.map((c) => this.#renderCandidateRow(c))}
              </tbody>
            </table>`}
      </section>
    `;
  }

  #renderCandidateRow(c: KnowledgeEligibleContentView) {
    const selected = this._selectedCandidateKeys.has(c.contentKey);
    return html`<tr>
      <td>
        <input
          type="checkbox"
          .checked=${selected}
          ?disabled=${!this.canManage || this.readonly || this._busy}
          @change=${() => this.#toggleCandidate(c.contentKey)}
          aria-label=${c.name || this.#labelDocument(c.contentKey)}
        />
      </td>
      <td>
        <strong>${c.name || this.#labelDocument(c.contentKey)}</strong>
        <div class="meta">${c.contentTypeAlias}</div>
      </td>
      <td>${c.contentTypeAlias}</td>
      <td>
        ${c.alreadyRegistered
          ? this.localize.term("contentStudio_biKnowledgeAlreadyRegistered")
          : this.localize.term("contentStudio_biKnowledgeEligible")}
      </td>
    </tr>`;
  }

  #renderPreflight() {
    const p = this._preflight;
    if (!p) return nothing;
    return html`
      <section class="panel">
        <h3>${this.localize.term("contentStudio_biKnowledgePreflight")}</h3>
        <ul class="coverage-list">
          <li>${this.localize.term("contentStudio_biKnowledgeEligibleSources")}: <strong>${p.eligibleSources}</strong></li>
          <li>${this.localize.term("contentStudio_biKnowledgeEligibleNodes")}: <strong>${p.eligibleContentNodes}</strong></li>
          <li>${this.localize.term("contentStudio_biKnowledgeEstimatedItems")}: <strong>${p.estimatedMaxItems}</strong></li>
          <li>
            ${this.localize.term("contentStudio_biKnowledgeCanExtract")}:
            <strong>${p.canExtract ? this.localize.term("contentStudio_biKnowledgeYes") : this.localize.term("contentStudio_biKnowledgeNo")}</strong>
          </li>
        </ul>
        ${p.blockingReasons.length
          ? html`<ul class="warn-list" role="alert">
              ${p.blockingReasons.map((r) => html`<li>${r}</li>`)}
            </ul>`
          : nothing}
        ${p.warnings.length
          ? html`<ul class="meta-list">
              ${p.warnings.map((r) => html`<li>${r}</li>`)}
            </ul>`
          : nothing}
      </section>
    `;
  }

  #renderJobProgress() {
    const job = this._job;
    if (!job) return nothing;
    const p = job.progress;
    return html`
      <section class="panel" role="status">
        <h3>${this.localize.term("contentStudio_biKnowledgeJobProgress")}</h3>
        <p>
          ${this.localize.term("contentStudio_biStatus")}: <strong>${job.state}</strong>
          ${job.cancelRequested ? html` · ${this.localize.term("contentStudio_biKnowledgeCancelRequested")}` : nothing}
        </p>
        <ul class="coverage-list">
          <li>${this.localize.term("contentStudio_biKnowledgeProgressDiscovered")}: <strong>${p.discovered}</strong></li>
          <li>${this.localize.term("contentStudio_biKnowledgeProgressExtracted")}: <strong>${p.extracted}</strong></li>
          <li>${this.localize.term("contentStudio_biKnowledgeProgressSkipped")}: <strong>${p.skipped}</strong></li>
          <li>${this.localize.term("contentStudio_biKnowledgeProgressFailed")}: <strong>${p.failed}</strong></li>
          <li>${this.localize.term("contentStudio_biKnowledgeProgressSources")}: <strong>${p.sourcesCompleted}</strong> /
            ${p.sourcesFailed}</li>
        </ul>
        ${job.failureMessage ? html`<p class="warn">${job.failureMessage}</p>` : nothing}
        ${this._jobPolling
          ? html`<div class="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>`
          : nothing}
      </section>
    `;
  }

  #renderSources() {
    const ro = this.readonly;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biTabKnowledge")}>
        ${this.canManage && !ro
          ? html`<div class="actions">
              <uui-button look="secondary" @click=${() => this.#startKnowledgeRegister("Manual")}
                >${this.localize.term("contentStudio_biRegisterManual")}</uui-button
              >
              <uui-button look="secondary" @click=${() => this.#startKnowledgeRegister("ContentNode")}
                >${this.localize.term("contentStudio_biRegisterContent")}</uui-button
              >
            </div>`
          : nothing}

        ${this._knowledgeFormOpen ? this.#renderKnowledgeForm() : nothing}

        ${!this._sources.length
          ? html`<p class="empty" role="status">${this.localize.term("contentStudio_biKnowledgeEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_biFieldKind")}</th>
                  <th>${this.localize.term("contentStudio_biFieldLabel")}</th>
                  <th>${this.localize.term("contentStudio_biLanguage")}</th>
                  <th>${this.localize.term("contentStudio_biStatus")}</th>
                  <th>${this.localize.term("contentStudio_biKnowledgeCoverageItems")}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                ${this._sources.map((s) => this.#renderSourceRow(s, ro))}
              </tbody>
            </table>`}
      </uui-box>
    `;
  }

  #renderSourceRow(s: KnowledgeSourceView, ro: boolean) {
    const inaccessible = s.contentAccessible === false;
    return html`<tr>
      <td>${s.sourceKind}</td>
      <td>
        <strong>${this.#sourceDisplayLabel(s)}</strong>
        ${inaccessible
          ? html`<div class="warn" role="status">${this.localize.term("contentStudio_biContentInaccessible")}</div>`
          : nothing}
        ${!inaccessible && s.contentKey
          ? html`<div class="meta">${this.#labelDocument(s.siteRootKey)}</div>`
          : nothing}
      </td>
      <td>${s.culture || "—"}</td>
      <td>${this.#statusLabel(s.status)}</td>
      <td>${s.itemCount ?? 0}</td>
      <td>
        <div class="actions">
          <uui-button look="secondary" @click=${() => void this.#openSourceDetail(s)}
            >${this.localize.term("contentStudio_biKnowledgeViewEvidence")}</uui-button
          >
          ${this.canManage && !ro
            ? html`
                ${!inaccessible && (s.status === "Stale" || s.status === "Failed" || s.status === "Registered" || s.status === "PartiallyExtracted")
                  ? html`<uui-button look="secondary" .disabled=${this._busy || this._jobPolling} @click=${() => void this.#reextract(s)}
                      >${this.localize.term("contentStudio_biKnowledgeReextract")}</uui-button
                    >`
                  : nothing}
                ${!inaccessible
                  ? html`<uui-button look="secondary" @click=${() => this.#startKnowledgeEdit(s)}
                      >${this.localize.term("contentStudio_biOverride")}</uui-button
                    >`
                  : nothing}
                ${(s.itemCount ?? 0) > 0
                  ? html`<uui-button look="secondary" .disabled=${this._busy} @click=${() => void this.#deleteExtracted(s, false)}
                      >${this.localize.term("contentStudio_biKnowledgeDeleteItems")}</uui-button
                    >`
                  : nothing}
                <uui-button look="secondary" color="danger" .disabled=${this._busy} @click=${() => void this.#deleteKnowledge(s)}
                  >${this.localize.term("contentStudio_biKnowledgeDelete")}</uui-button
                >
              `
            : nothing}
        </div>
      </td>
    </tr>`;
  }

  #renderKnowledgeForm() {
    const form = this._knowledgeForm;
    const ro = this.readonly;
    return html`
      <section class="knowledge-form">
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biFieldKind")}</uui-label>
          <uui-input label=${this.localize.term("contentStudio_biFieldKind")} .value=${form.sourceKind} readonly></uui-input>
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biAssignments")}</uui-label>
          <div class="row">
            ${this.documentPickerAvailable && !ro
              ? html`<uui-button look="secondary" @click=${() => void this.#pickFormSiteRoot()}
                  >${this.localize.term("contentStudio_biPickWebsite")}</uui-button
                >`
              : html`<uui-input
                  class="grow"
                  label=${this.localize.term("contentStudio_biSiteRootKey")}
                  .value=${form.siteRootKey}
                  ?readonly=${ro}
                  @input=${(e: Event) => {
                    this._knowledgeForm = { ...form, siteRootKey: (e.target as HTMLInputElement).value };
                  }}
                ></uui-input>`}
          </div>
          ${form.siteRootKey
            ? html`<span class="meta"
                >${this.localize.term("contentStudio_biSelectedEntity")}: ${this.#labelDocument(form.siteRootKey)}</span
              >`
            : nothing}
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
          ${this.languages.length
            ? html`<select
                .value=${form.culture}
                ?disabled=${ro}
                @change=${(e: Event) => {
                  this._knowledgeForm = { ...form, culture: (e.target as HTMLSelectElement).value };
                }}
              >
                <option value=""></option>
                ${this.languages.map(
                  (lang) => html`<option value=${lang.isoCode} ?selected=${lang.isoCode === form.culture}>
                    ${lang.name} (${lang.isoCode})
                  </option>`,
                )}
              </select>`
            : html`<uui-input
                label=${this.localize.term("contentStudio_biLanguage")}
                .value=${form.culture}
                ?readonly=${ro}
                @input=${(e: Event) => {
                  this._knowledgeForm = { ...form, culture: (e.target as HTMLInputElement).value };
                }}
              ></uui-input>`}
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biFieldLabel")}</uui-label>
          <uui-input
            label=${this.localize.term("contentStudio_biFieldLabel")}
            .value=${form.displayLabel}
            ?readonly=${ro}
            @input=${(e: Event) => {
              this._knowledgeForm = { ...form, displayLabel: (e.target as HTMLInputElement).value };
            }}
          ></uui-input>
        </uui-form-layout-item>
        ${form.sourceKind === "ContentNode"
          ? html`<uui-form-layout-item>
              <uui-label slot="label">${this.localize.term("contentStudio_biRegisterContent")}</uui-label>
              <div class="row">
                ${this.documentPickerAvailable && !ro
                  ? html`<uui-button look="secondary" @click=${() => void this.#pickFormContent()}
                      >${this.localize.term("contentStudio_biPickContent")}</uui-button
                    >`
                  : html`<uui-input
                      class="grow"
                      label=${this.localize.term("contentStudio_biRegisterContent")}
                      .value=${form.contentKey}
                      ?readonly=${ro}
                      @input=${(e: Event) => {
                        this._knowledgeForm = { ...form, contentKey: (e.target as HTMLInputElement).value };
                      }}
                    ></uui-input>`}
              </div>
              ${form.contentKey
                ? html`<span class="meta"
                    >${this.localize.term("contentStudio_biSelectedEntity")}:
                    ${this.#labelDocument(form.contentKey)}</span
                  >`
                : nothing}
            </uui-form-layout-item>`
          : html`<uui-form-layout-item>
              <uui-label slot="label">${this.localize.term("contentStudio_biRegisterManual")}</uui-label>
              <uui-textarea
                label=${this.localize.term("contentStudio_biRegisterManual")}
                .value=${form.manualText}
                ?readonly=${ro}
                @input=${(e: Event) => {
                  this._knowledgeForm = { ...form, manualText: (e.target as HTMLTextAreaElement).value };
                }}
              ></uui-textarea>
            </uui-form-layout-item>`}
        ${this.canManage && !ro
          ? html`<div class="actions">
              <uui-button look="primary" .disabled=${this._busy} @click=${() => void this.#saveKnowledge()}
                >${this.localize.term("contentStudio_biSaveKnowledge")}</uui-button
              >
              <uui-button
                look="secondary"
                @click=${() => {
                  this._knowledgeFormOpen = false;
                }}
                >${this.localize.term("contentStudio_biDiscard")}</uui-button
              >
            </div>`
          : nothing}
      </section>
    `;
  }

  #renderInventory() {
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biKnowledgeInventory")}>
        <div class="row">
          <uui-form-layout-item class="grow">
            <uui-label slot="label" for="bi-knowledge-search">${this.localize.term("contentStudio_biKnowledgeSearch")}</uui-label>
            <uui-input
              id="bi-knowledge-search"
              label=${this.localize.term("contentStudio_biKnowledgeSearch")}
              .value=${this._inventoryQuery}
              @input=${(e: Event) => {
                this._inventoryQuery = (e.target as HTMLInputElement).value;
              }}
              @keydown=${(e: KeyboardEvent) => {
                if (e.key === "Enter") void this.#loadInventory();
              }}
            ></uui-input>
          </uui-form-layout-item>
          <uui-button look="secondary" .disabled=${this._inventoryLoading} @click=${() => void this.#loadInventory()}
            >${this.localize.term("contentStudio_biKnowledgeSearch")}</uui-button
          >
          ${this._inventorySourceId
            ? html`<uui-button
                look="secondary"
                @click=${() => {
                  this._inventorySourceId = "";
                  this._detail = undefined;
                  void this.#loadInventory();
                }}
                >${this.localize.term("contentStudio_biKnowledgeClearFilter")}</uui-button
              >`
            : nothing}
        </div>

        ${this._inventoryLoading
          ? html`<div class="status" role="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>`
          : !this._inventory?.items.length
            ? html`<p class="empty" role="status">${this.localize.term("contentStudio_biKnowledgeInventoryEmpty")}</p>`
            : html`
                <p class="meta">
                  ${this.localize.term("contentStudio_biKnowledgeInventoryCount", String(this._inventory.total))}
                </p>
                <table class="table">
                  <thead>
                    <tr>
                      <th>${this.localize.term("contentStudio_biKnowledgeProperty")}</th>
                      <th>${this.localize.term("contentStudio_biKnowledgeCategory")}</th>
                      <th>${this.localize.term("contentStudio_biKnowledgeExtractedText")}</th>
                      <th>${this.localize.term("contentStudio_biStatus")}</th>
                    </tr>
                  </thead>
                  <tbody>
                    ${this._inventory.items.map((item) => this.#renderInventoryRow(item))}
                  </tbody>
                </table>
              `}
      </uui-box>
    `;
  }

  #renderInventoryRow(item: KnowledgeItemView) {
    const inaccessible = item.contentAccessible === false;
    const text = inaccessible
      ? this.localize.term("contentStudio_biContentInaccessible")
      : item.extractedText.length > 160
        ? `${item.extractedText.slice(0, 160)}…`
        : item.extractedText;
    return html`<tr>
      <td>
        <strong>${item.propertyAlias}</strong>
        ${item.contentKey && !inaccessible
          ? html`<div class="meta">${this.#labelDocument(item.contentKey)}</div>`
          : nothing}
      </td>
      <td>${item.knowledgeCategory || item.semanticRole || "—"}</td>
      <td>${text}</td>
      <td>${item.extractionStatus}</td>
    </tr>`;
  }

  #renderDetail() {
    if (this._detailLoading) {
      return html`<uui-box headline=${this.localize.term("contentStudio_biKnowledgeEvidence")}>
        <div class="status" role="status"><uui-loader-circle aria-hidden="true"></uui-loader-circle></div>
      </uui-box>`;
    }
    const detail = this._detail;
    if (!detail) return nothing;
    const source = detail.source;
    const inaccessible = source.contentAccessible === false;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biKnowledgeEvidence")}>
        <p>
          <strong>${this.#sourceDisplayLabel(source)}</strong>
          · ${this.#statusLabel(source.status)}
          ${detail.isStale ? html` · ${this.localize.term("contentStudio_biKnowledgeStatusStale")}` : nothing}
        </p>
        ${inaccessible
          ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biContentInaccessible")}</p>`
          : html`<p class="meta">
              ${this.localize.term("contentStudio_biKnowledgeCoverageItems")}: ${detail.itemCount}
              ${source.extractedUtc ? html` · ${source.extractedUtc}` : nothing}
            </p>`}
        ${source.lastError && !inaccessible ? html`<p class="warn">${source.lastError}</p>` : nothing}
        ${!inaccessible && detail.sampleItems.length
          ? html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_biKnowledgeProperty")}</th>
                  <th>${this.localize.term("contentStudio_biKnowledgeExtractedText")}</th>
                </tr>
              </thead>
              <tbody>
                ${detail.sampleItems.map(
                  (item) => html`<tr>
                    <td>${item.propertyAlias}</td>
                    <td>${item.extractedText}</td>
                  </tr>`,
                )}
              </tbody>
            </table>`
          : nothing}
      </uui-box>
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .status {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-4);
    }
    .empty {
      padding: var(--uui-size-space-4) 0;
    }
    .row {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
      align-items: end;
    }
    .grow {
      flex: 1;
      min-width: 12rem;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin: var(--uui-size-space-3) 0;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      gap: var(--uui-size-space-4);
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
    .knowledge-form,
    .panel {
      margin: var(--uui-size-space-4) 0;
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }
    .coverage-list,
    .warn-list,
    .meta-list {
      margin: 0;
      padding-left: 1.2rem;
    }
    .chips {
      list-style: none;
      padding: 0;
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin: var(--uui-size-space-2) 0;
    }
    .chips li {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      background: var(--uui-color-surface-alt);
      padding: var(--uui-size-space-1) var(--uui-size-space-2);
      border-radius: var(--uui-border-radius);
    }
    .check {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
    }
    .warn {
      color: var(--uui-color-danger);
    }
    select {
      width: 100%;
      min-height: var(--uui-size-11);
    }
    uui-box + uui-box {
      margin-top: var(--uui-size-space-4);
    }
    h3 {
      margin: var(--uui-size-space-3) 0 var(--uui-size-space-2);
    }
  `;
}

export default ContentStudioBiKnowledgeElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-knowledge": ContentStudioBiKnowledgeElement;
  }
}
