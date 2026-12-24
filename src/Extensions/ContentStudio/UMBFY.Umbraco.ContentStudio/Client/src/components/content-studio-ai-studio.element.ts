import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { fetchAiConnections, type AiConnectionView } from "../api/content-studio-ai-connections.api.js";
import { fetchContentStudioInventoryItem } from "../api/content-studio-intelligence.api.js";
import {
  cancelGenerationJob,
  createJobIdempotencyKey,
  estimateGenerationJob,
  isCancellableJobState,
  submitGenerationJob,
  type GenerationJobView,
} from "../api/content-studio-jobs.api.js";
import { pollGenerationJobUntilTerminal } from "../api/job-polling.js";
import {
  fetchGenerationPlanPreview,
  fetchGenerationReadiness,
  postContextPreflight,
  type ContextIntelligencePreflightView,
  type GenerationPlanPreviewItem,
  type GenerationPlanPreviewView,
  type GenerationReadinessView,
  type GenerationWorkspaceOperation,
} from "../api/content-studio-workspace.api.js";
import {
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import { CONTENT_STUDIO_AI_PREFLIGHT_MODAL } from "../modals/ai-preflight.modal.token.js";
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../modals/proposal-review.modal.token.js";
import { contentStudioSelectStyles, selectOptions } from "../ui/select.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

const BRIEF_MAX = 4000;
const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

const OPERATION_OPTIONS: { value: GenerationWorkspaceOperation; term: string }[] = [
  { value: "improve-existing", term: "contentStudio_aiStudioOpImprove" },
  { value: "generate-new-text", term: "contentStudio_aiStudioOpGenerate" },
  { value: "rewrite-brand-voice", term: "contentStudio_aiStudioOpBrandVoice" },
  { value: "improve-seo-title", term: "contentStudio_aiStudioOpSeoTitle" },
  { value: "improve-seo-description", term: "contentStudio_aiStudioOpSeoDescription" },
  { value: "improve-headings", term: "contentStudio_aiStudioOpHeadings" },
  { value: "seo", term: "contentStudio_aiStudioOpSeo" },
  { value: "social", term: "contentStudio_aiStudioOpSocial" },
  { value: "health-remediate", term: "contentStudio_aiStudioOpHealth" },
];

const JOB_STATE_TERMS: Record<string, string> = {
  Queued: "contentStudio_aiStudioJobQueued",
  Running: "contentStudio_aiStudioJobRunning",
  Completed: "contentStudio_aiStudioJobCompleted",
  Failed: "contentStudio_aiStudioJobFailed",
  Cancelled: "contentStudio_aiStudioJobCancelled",
};

@customElement("umbfy-content-studio-ai-studio")
export class ContentStudioAiStudioElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _notSaved = false;
  @state() private _readiness?: GenerationReadinessView;
  @state() private _plan?: GenerationPlanPreviewView;
  @state() private _connections: AiConnectionView[] = [];
  @state() private _operation: GenerationWorkspaceOperation = "improve-existing";
  @state() private _contextPreflight?: ContextIntelligencePreflightView;
  @state() private _includeBusinessContext = false;
  @state() private _excludedKnowledgeSourceIds: string[] = [];
  @state() private _selectedRoles: string[] = [];
  @state() private _connectionId = "";
  @state() private _modelId = "";
  @state() private _brief = "";
  @state() private _job?: GenerationJobView;
  @state() private _busy = false;
  @state() private _siteRootKey = EMPTY_GUID;
  @state() private _documentName = "";
  @state() private _culture = "";

  #unique: string | undefined | null = null;
  #abort?: AbortController;
  #pollAbort?: AbortController;

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      if (!workspace) return;
      this.observe(workspace.unique, (unique) => {
        const next = unique ? String(unique) : undefined;
        if (next === this.#unique) return;
        this.#unique = next;
        void this.#load();
      });
    });
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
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

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#pollAbort?.abort();
    if (this.#unique === null) return;
    if (!this.#unique) {
      this._notSaved = true;
      this._loading = false;
      return;
    }

    const abort = new AbortController();
    this.#abort = abort;
    this._loading = true;
    this._error = undefined;
    this._notSaved = false;
    this._job = undefined;

    try {
      const inventory = await fetchContentStudioInventoryItem(
        () => this.#authConfig(),
        this.#unique,
        undefined,
        abort.signal,
      );
      this._siteRootKey = inventory.siteRootKey || EMPTY_GUID;
      this._documentName = inventory.name;
      this._culture = inventory.culture ?? "";

      const [readiness, connections] = await Promise.all([
        fetchGenerationReadiness(
          () => this.#authConfig(),
          {
            contentKey: this.#unique,
            siteRootKey: this._siteRootKey,
            culture: this._culture || undefined,
          },
          abort.signal,
        ),
        fetchAiConnections(() => this.#authConfig(), abort.signal),
      ]);
      this._readiness = readiness;
      this._connections = connections.filter(
        (c) =>
          c.enabled &&
          c.status === "Available" &&
          (c.siteScopeKey === EMPTY_GUID || c.siteScopeKey === this._siteRootKey),
      );
      const first = this._connections[0];
      this._connectionId = first?.id ?? "";
      this._modelId = first?.modelId ?? "";

      if (readiness.documentSaved) {
        await this.#loadPlan(abort.signal);
        await this.#refreshBusinessContextAvailability(abort.signal);
      }
    } catch (error) {
      if (abort.signal.aborted) return;
      if (error instanceof ContentStudioRequestError && error.status === 404) {
        this._notSaved = true;
      } else {
        this._error = requestErrorKind(error);
      }
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  async #loadPlan(signal?: AbortSignal): Promise<void> {
    if (!this.#unique) return;
    const plan = await fetchGenerationPlanPreview(
      () => this.#authConfig(),
      {
        contentKey: this.#unique,
        siteRootKey: this._siteRootKey,
        culture: this._culture || undefined,
        operation: this._operation,
        roles: this._selectedRoles.length ? this._selectedRoles : undefined,
      },
      signal,
    );
    this._plan = plan;
    if (!this._selectedRoles.length) {
      this._selectedRoles = plan.items.map((i) => i.role);
    }
  }

  async #refreshBusinessContextAvailability(signal?: AbortSignal): Promise<void> {
    if (!this.#unique || !this._connectionId) {
      this._includeBusinessContext = false;
      this._contextPreflight = undefined;
      return;
    }
    try {
      const preflight = await postContextPreflight(
        () => this.#authConfig(),
        {
          siteRootKey: this._siteRootKey,
          contentKey: this.#unique,
          culture: this._culture || undefined,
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
      this._contextPreflight = preflight;
      this._includeBusinessContext =
        preflight.businessContextAvailable && !preflight.blockers?.length && preflight.consentIncludesBusinessKnowledge;
    } catch {
      this._contextPreflight = undefined;
      this._includeBusinessContext = false;
    }
  }

  async #onOperationChange(event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    this._operation = select.value as GenerationWorkspaceOperation;
    this._selectedRoles = [];
    try {
      await this.#loadPlan();
      await this.#refreshBusinessContextAvailability();
    } catch {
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

  #truncatePreview(value: string, max = 160): string {
    const text = value?.trim() || "—";
    return text.length > max ? `${text.slice(0, max - 1)}…` : text;
  }

  #jobStateColor(state: string): "default" | "positive" | "warning" | "danger" {
    switch (state) {
      case "Completed":
        return "positive";
      case "Failed":
        return "danger";
      case "Cancelled":
        return "warning";
      case "Running":
      case "Queued":
        return "default";
      default:
        return "default";
    }
  }

  #jobStateLabel(state: string): string {
    const term = JOB_STATE_TERMS[state];
    return term ? this.localize.term(term) : state;
  }

  #headerStatusTag() {
    if (this._job) {
      return html`<uui-tag look="secondary" color=${this.#jobStateColor(this._job.state)}
        >${this.#jobStateLabel(this._job.state)}</uui-tag
      >`;
    }
    if (this._notSaved) {
      return html`<uui-tag look="secondary" color="warning"
        >${this.localize.term("contentStudio_aiStudioNotReady")}</uui-tag
      >`;
    }
    if (this._readiness?.ready) {
      return html`<uui-tag look="secondary" color="positive"
        >${this.localize.term("contentStudio_aiStudioReadyTag")}</uui-tag
      >`;
    }
    if (this._readiness) {
      return html`<uui-tag look="secondary" color="warning"
        >${this.localize.term("contentStudio_aiStudioNotReady")}</uui-tag
      >`;
    }
    return nothing;
  }

  async #openPreflightAndSubmit(): Promise<void> {
    if (!this.#unique || !this._plan || !this._readiness?.ready) return;
    const connection = this.#connection();
    if (!connection) return;

    const selected = this.#selectedItems();
    if (!selected.length) {
      this._error = "failed";
      return;
    }

    this._busy = true;
    try {
      const requestBase = {
        siteRootKey: this._siteRootKey,
        contentKey: this.#unique,
        culture: this._culture || undefined,
        scopeKind: this._plan.scopeKind,
        requestedRoles: selected.map((i) => i.role),
        providerConnectionId: connection.id,
        providerId: connection.providerId,
        modelId: this._modelId || connection.modelId,
        contentVersionId: this._plan.contentVersionId,
        schemaFingerprint: this._plan.schemaFingerprint,
        mappingRevision: this._plan.mappingRevision,
        brief: this._brief.trim() || undefined,
      };

      if (this._includeBusinessContext) {
        this._contextPreflight = await postContextPreflight(() => this.#authConfig(), {
          siteRootKey: this._siteRootKey,
          contentKey: this.#unique,
          culture: this._culture || undefined,
          providerConnectionId: connection.id,
          generationObjective: this._operation,
          includeBusinessContext: true,
          requestedRoles: selected.map((i) => i.role),
          excludedKnowledgeSourceIds: this._excludedKnowledgeSourceIds.length
            ? this._excludedKnowledgeSourceIds
            : undefined,
        });
      }

      const estimate = await estimateGenerationJob(() => this.#authConfig(), {
        ...requestBase,
        includeBusinessContext: this._includeBusinessContext,
        generationObjective: this._operation,
        excludedKnowledgeSourceIds: this._excludedKnowledgeSourceIds.length
          ? this._excludedKnowledgeSourceIds
          : undefined,
      });
      const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
      const categories = [
        this.localize.term("contentStudio_aiPreflightCategoryMapped"),
        this.localize.term("contentStudio_aiPreflightCategoryBrief"),
      ];
      if (this._includeBusinessContext) {
        categories.push(this.localize.term("contentStudio_aiPreflightCategoryBusinessKnowledge"));
      }
      const modal = modalManager?.open(this, CONTENT_STUDIO_AI_PREFLIGHT_MODAL, {
        data: {
          documentName: this._documentName,
          culture: this._culture,
          propertyLabels: selected.map((i) => `${i.role} (${i.propertyAlias})`),
          connectionHost: connection.endpointHost,
          connectionName: connection.displayName,
          modelId: this._modelId || connection.modelId,
          businessProfileName: this._contextPreflight?.businessProfileDisplayName ?? undefined,
          generationObjective: this._operation,
          dataCategories: categories,
          estimatedUsage: estimate.estimatedUsage + (this._contextPreflight?.estimatedTokens ?? 0),
          requiresConfirmation: estimate.requiresConfirmation,
        },
      });
      const result = await modal?.onSubmit().catch(() => undefined);
      if (!result?.confirmed) return;

      const job = await submitGenerationJob(() => this.#authConfig(), {
        ...requestBase,
        idempotencyKey: createJobIdempotencyKey(),
        estimatedUsage: estimate.estimatedUsage,
        confirmationBound: estimate.requiresConfirmation ? estimate.confirmationBound : undefined,
        includeBusinessContext: this._includeBusinessContext,
        generationObjective: this._operation,
        excludedKnowledgeSourceIds: this._excludedKnowledgeSourceIds.length
          ? this._excludedKnowledgeSourceIds
          : undefined,
      });
      this._job = job;
      await this.#poll(job.id);
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busy = false;
    }
  }

  async #poll(jobId: string): Promise<void> {
    this.#pollAbort?.abort();
    const abort = new AbortController();
    this.#pollAbort = abort;
    try {
      const terminal = await pollGenerationJobUntilTerminal(
        () => this.#authConfig(),
        jobId,
        {
          signal: abort.signal,
          onUpdate: (job) => {
            this._job = job;
          },
        },
      );
      this._job = terminal;
      if (terminal.state === "Completed" && terminal.proposalId && terminal.proposalId !== EMPTY_GUID) {
        await this.#openProposal(terminal.proposalId);
      }
    } catch (error) {
      if ((error as Error)?.name === "AbortError") return;
      this._error = requestErrorKind(error);
    }
  }

  async #cancelJob(): Promise<void> {
    if (!this._job) return;
    try {
      this._job = await cancelGenerationJob(() => this.#authConfig(), this._job.id);
    } catch (error) {
      this._error = requestErrorKind(error);
    }
  }

  async #openProposal(proposalId: string): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modalManager
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId } })
      ?.onSubmit()
      .catch(() => undefined);
  }

  override render() {
    return html`
      <div class="layout">
        <header class="header">
          <div class="header-text">
            <h2>${this.localize.term("contentStudio_aiStudioTitle")}</h2>
            <p class="intro">${this.localize.term("contentStudio_aiStudioIntro")}</p>
          </div>
          ${this.#headerStatusTag()}
        </header>
        ${this.#renderBody()}
      </div>
    `;
  }

  #renderBody() {
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle></uui-loader-circle>
        <span>${this.localize.term("contentStudio_statusLoading")}</span>
      </div>`;
    }
    if (this._notSaved) {
      return html`<uui-box>
        <p role="status">${this.localize.term("contentStudio_aiStudioUnsaved")}</p>
      </uui-box>`;
    }
    if (this._error) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
        <uui-button look="secondary" label=${this.localize.term("contentStudio_statusRetry")} @click=${() => void this.#load()}
          >${this.localize.term("contentStudio_statusRetry")}</uui-button
        >
      </div>`;
    }

    return html`
      ${this.#renderReadiness()}
      ${this._readiness?.ready ? this.#renderComposer() : nothing}
      ${this.#renderJobStatus()}
    `;
  }

  #renderReadiness() {
    const readiness = this._readiness;
    if (!readiness) return nothing;
    if (readiness.ready) {
      return html`<p class="ok" role="status">${this.localize.term("contentStudio_aiStudioReady")}</p>`;
    }
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiStudioReadiness")}>
        <ul class="issues">
          ${readiness.issues.map(
            (issue) => html`<li>
              <div class="issue">
                <span>${issue.message}</span>
                ${issue.remedy === "settings-ai"
                  ? html`<span class="remedy">${this.localize.term("contentStudio_aiStudioLinkSettingsAi")}</span>`
                  : nothing}
                ${issue.remedy === "settings-mappings"
                  ? html`<span class="remedy">${this.localize.term("contentStudio_aiStudioLinkMappings")}</span>`
                  : nothing}
                ${issue.remedy === "content-save"
                  ? html`<span class="remedy">${this.localize.term("contentStudio_aiStudioUnsaved")}</span>`
                  : nothing}
              </div>
            </li>`,
          )}
        </ul>
      </uui-box>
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
            aria-label=${`${item.label}: ${
              included
                ? this.localize.term("contentStudio_aiStudioInclude")
                : this.localize.term("contentStudio_aiStudioSkip")
            }`}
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
                <span class="role">${item.role}</span>
              </div>
              <p class="preview">${this.#truncatePreview(item.currentValuePreview || "")}</p>
              ${item.maxChars
                ? html`<uui-tag look="secondary"
                    >${this.localize.term("contentStudio_aiStudioMaxChars", String(item.maxChars))}</uui-tag
                  >`
                : nothing}
            </div>
            <div
              class="prop-card-side"
              @click=${(e: Event) => e.stopPropagation()}
              @keydown=${(e: Event) => e.stopPropagation()}
            >
              <uui-toggle
                label=${included
                  ? this.localize.term("contentStudio_aiStudioInclude")
                  : this.localize.term("contentStudio_aiStudioSkip")}
                .checked=${included}
                @change=${(e: Event) =>
                  this.#toggleRole(item.role, (e.target as HTMLInputElement).checked)}
              ></uui-toggle>
              <uui-tag look="secondary" color=${included ? "positive" : "default"}
                >${included
                  ? this.localize.term("contentStudio_aiStudioInclude")
                  : this.localize.term("contentStudio_aiStudioSkip")}</uui-tag
              >
            </div>
          </div>`;
        })}
      </div>
    `;
  }

  #renderComposer() {
    const operationOptions = OPERATION_OPTIONS.map((op) => ({
      name: this.localize.term(op.term),
      value: op.value,
      selected: this._operation === op.value,
    }));
    const connectionOptions = this._connections.map((c) => ({
      name: `${c.displayName} (${c.endpointHost})`,
      value: c.id,
      selected: c.id === this._connectionId,
    }));

    return html`
      <div class="composer">
        <uui-box headline=${this.localize.term("contentStudio_aiStudioOperation")}>
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-ai-operation"
              >${this.localize.term("contentStudio_aiStudioOperation")}</uui-label
            >
            <select
              id="cs-ai-operation"
              aria-label=${this.localize.term("contentStudio_aiStudioOperation")}
              @change=${(e: Event) => void this.#onOperationChange(e)}
            >${selectOptions(operationOptions)}</select>
          </uui-form-layout-item>
        </uui-box>

        <uui-box headline=${this.localize.term("contentStudio_aiStudioBusinessContext")}>
          <p class="props-hint">
            ${this._includeBusinessContext
              ? this.localize.term("contentStudio_aiStudioBusinessContextOn")
              : this.localize.term("contentStudio_aiStudioBusinessContextOff")}
          </p>
          ${this._contextPreflight?.businessProfileDisplayName
            ? html`<p>
                <strong>${this.localize.term("contentStudio_aiStudioBusinessProfile")}:</strong>
                ${this._contextPreflight.businessProfileDisplayName}
                ${this._contextPreflight.businessProfileStatus
                  ? html` (${this._contextPreflight.businessProfileStatus})`
                  : nothing}
              </p>`
            : nothing}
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
                    >${sourceId}</uui-checkbox
                  >`,
                )}
              </div>`
            : nothing}
          ${this._includeBusinessContext && this._contextPreflight
            ? html`<p>
                ${this.localize.term("contentStudio_aiStudioKnowledgeItems")}:
                ${String(
                  (this._contextPreflight.transmittedKnowledge ?? this._contextPreflight.selectedKnowledge).length,
                )}
                /
                ${String(
                  (this._contextPreflight.availableKnowledge ?? this._contextPreflight.selectedKnowledge).length,
                )}
              </p>`
            : nothing}
          ${(this._contextPreflight?.warnings ?? []).map((w) => html`<p class="unsupported">${w}</p>`)}
          ${this._contextPreflight?.blockers?.length
            ? html`<p class="unsupported" role="alert">
                ${this.localize.term("contentStudio_aiStudioContextStale")}
              </p>`
            : nothing}
        </uui-box>

        <uui-box headline=${this.localize.term("contentStudio_aiStudioProperties")}>
          ${this.#renderPropertyPicker()}
          ${(this._plan?.unsupported ?? []).length
            ? html`<div class="unsupported" role="status">
                <strong>${this.localize.term("contentStudio_aiStudioUnsupported")}</strong>
                <ul>
                  ${(this._plan?.unsupported ?? []).map(
                    (u) => html`<li>${u.role}: ${u.reason}</li>`,
                  )}
                </ul>
              </div>`
            : nothing}
        </uui-box>

        <uui-box headline=${this.localize.term("contentStudio_aiStudioConnection")}>
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-ai-connection"
              >${this.localize.term("contentStudio_aiStudioConnection")}</uui-label
            >
            <select
              id="cs-ai-connection"
              aria-label=${this.localize.term("contentStudio_aiStudioConnection")}
              @change=${(e: Event) => {
                this._connectionId = (e.target as HTMLSelectElement).value;
                this._modelId = this.#connection()?.modelId ?? "";
                void this.#refreshBusinessContextAvailability();
              }}
            >${selectOptions(connectionOptions)}</select>
          </uui-form-layout-item>
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-ai-model"
              >${this.localize.term("contentStudio_aiConnectionModel")}</uui-label
            >
            <uui-input
              id="cs-ai-model"
              label=${this.localize.term("contentStudio_aiConnectionModel")}
              .value=${this._modelId}
              @input=${(e: Event) => {
                this._modelId = (e.target as HTMLInputElement).value;
              }}
            ></uui-input>
          </uui-form-layout-item>
        </uui-box>

        <uui-box headline=${this.localize.term("contentStudio_aiStudioBrief")}>
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-ai-brief"
              >${this.localize.term("contentStudio_aiStudioBrief")}</uui-label
            >
            <uui-textarea
              id="cs-ai-brief"
              label=${this.localize.term("contentStudio_aiStudioBrief")}
              rows="4"
              maxlength=${BRIEF_MAX}
              .value=${this._brief}
              @input=${(e: Event) => {
                this._brief = (e.target as HTMLTextAreaElement).value;
              }}
            ></uui-textarea>
            <span class="char-count" slot="description"
              >${this._brief.length} / ${BRIEF_MAX}</span
            >
          </uui-form-layout-item>
        </uui-box>

        <div class="actions">
          <uui-button
            look="primary"
            color="positive"
            label=${this.localize.term("contentStudio_aiStudioGenerate")}
            ?disabled=${this._busy || !this._connectionId || !this.#selectedItems().length}
            .state=${this._busy ? "waiting" : undefined}
            @click=${() => void this.#openPreflightAndSubmit()}
            >${this.localize.term("contentStudio_aiStudioGenerate")}</uui-button
          >
        </div>
      </div>
    `;
  }

  #renderJobStatus() {
    const job = this._job;
    if (!job) return nothing;
    const cancellable = isCancellableJobState(job.state, job.cancelRequested);
    return html`
      <uui-box headline=${this.localize.term("contentStudio_aiStudioJobStatus")}>
        <div class="job" aria-live="polite">
          <div class="job-state">
            <uui-tag look="secondary" color=${this.#jobStateColor(job.state)}
              >${this.#jobStateLabel(job.state)}</uui-tag
            >
            ${job.failureKind ? html`<span class="meta">${job.failureKind}</span>` : nothing}
          </div>
          ${job.failureMessage ? html`<p class="failure" role="status">${job.failureMessage}</p>` : nothing}
          <div class="job-actions">
            ${cancellable
              ? html`<uui-button
                  look="secondary"
                  label=${this.localize.term("contentStudio_aiStudioCancel")}
                  @click=${() => void this.#cancelJob()}
                  >${this.localize.term("contentStudio_aiStudioCancel")}</uui-button
                >`
              : nothing}
            ${job.state === "Completed" && job.proposalId && job.proposalId !== EMPTY_GUID
              ? html`<uui-button
                  look="primary"
                  label=${this.localize.term("contentStudio_aiStudioOpenProposal")}
                  @click=${() => void this.#openProposal(job.proposalId)}
                  >${this.localize.term("contentStudio_aiStudioOpenProposal")}</uui-button
                >`
              : nothing}
          </div>
        </div>
      </uui-box>
    `;
  }

  static override styles = [
    contentStudioSelectStyles,
    css`
      :host {
        display: block;
        padding: var(--uui-size-layout-1);
      }

      .layout {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }

      .header {
        display: flex;
        flex-wrap: wrap;
        align-items: flex-start;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
      }

      .header h2 {
        margin: 0;
        font-size: var(--uui-type-h4-size);
        font-weight: 600;
      }

      .intro {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
        max-width: 48rem;
      }

      .ok {
        margin: 0;
        color: var(--uui-color-positive-standalone);
      }

      .composer {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }

      .issues {
        margin: 0;
        padding-left: var(--uui-size-space-5);
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }

      .issue {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
      }

      .remedy {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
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
        max-width: 36rem;
      }

      .props {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(280px, 1fr));
        gap: var(--uui-size-space-4);
      }

      .prop-card {
        --prop-accent: var(--uui-color-border-emphasis);
        display: grid;
        grid-template-columns: minmax(0, 1fr) auto;
        gap: var(--uui-size-space-4);
        align-items: start;
        padding: var(--uui-size-space-5);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        box-shadow: var(--uui-shadow-depth-1);
        cursor: pointer;
        transition:
          border-color 160ms ease,
          box-shadow 160ms ease,
          background 160ms ease;
      }

      .prop-card:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: 2px;
      }

      .prop-card.is-on {
        --prop-accent: var(--uui-color-positive);
        border-color: color-mix(in srgb, var(--prop-accent) 45%, var(--uui-color-border));
        background: color-mix(in srgb, var(--prop-accent) 6%, var(--uui-color-surface));
        box-shadow: var(--uui-shadow-depth-2);
      }

      .prop-card.is-off {
        opacity: 0.88;
      }

      .prop-card-main {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        min-width: 0;
      }

      .prop-card-title {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: baseline;
      }

      .prop-label {
        font-weight: 700;
      }

      .prop-card-side {
        display: flex;
        flex-direction: column;
        align-items: flex-end;
        gap: var(--uui-size-space-2);
      }

      .role {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .preview {
        margin: 0;
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        line-height: 1.4;
      }

      .unsupported {
        margin-top: var(--uui-size-space-4);
        padding: var(--uui-size-space-3);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface-alt);
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .unsupported ul {
        margin: var(--uui-size-space-2) 0 0;
        padding-left: var(--uui-size-space-5);
      }

      .char-count {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .actions,
      .job-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
      }

      .job {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }

      .job-state {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: center;
      }

      .meta {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .failure {
        margin: 0;
        color: var(--uui-color-danger-standalone);
      }

      .status {
        display: flex;
        gap: var(--uui-size-space-3);
        align-items: center;
      }

      @media (max-width: 720px) {
        .prop-card {
          grid-template-columns: 1fr;
        }

        .prop-card-side {
          flex-direction: row;
          align-items: center;
          justify-content: space-between;
        }
      }
    `,
  ];
}

export default ContentStudioAiStudioElement;
export { ContentStudioAiStudioElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-studio": ContentStudioAiStudioElement;
  }
}
