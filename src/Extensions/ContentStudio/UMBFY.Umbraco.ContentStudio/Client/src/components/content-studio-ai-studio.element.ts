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

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

const BRIEF_MAX = 4000;
const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

@customElement("umbfy-content-studio-ai-studio")
export class ContentStudioAiStudioElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _notSaved = false;
  @state() private _readiness?: GenerationReadinessView;
  @state() private _plan?: GenerationPlanPreviewView;
  @state() private _connections: AiConnectionView[] = [];
  @state() private _operation: GenerationWorkspaceOperation = "improve";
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

  async #onOperationChange(event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    this._operation = select.value as GenerationWorkspaceOperation;
    this._selectedRoles = [];
    try {
      await this.#loadPlan();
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

      const estimate = await estimateGenerationJob(() => this.#authConfig(), requestBase);
      const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
      const modal = modalManager?.open(this, CONTENT_STUDIO_AI_PREFLIGHT_MODAL, {
        data: {
          documentName: this._documentName,
          culture: this._culture,
          propertyLabels: selected.map((i) => `${i.role} (${i.propertyAlias})`),
          connectionHost: connection.endpointHost,
          connectionName: connection.displayName,
          modelId: this._modelId || connection.modelId,
          dataCategories: [
            this.localize.term("contentStudio_aiPreflightCategoryMapped"),
            this.localize.term("contentStudio_aiPreflightCategoryBrief"),
          ],
          estimatedUsage: estimate.estimatedUsage,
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
      <uui-box headline=${this.localize.term("contentStudio_aiStudioTitle")}>
        <p class="meta">${this.localize.term("contentStudio_aiStudioIntro")}</p>
        ${this.#renderBody()}
      </uui-box>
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
      return html`<p role="status">${this.localize.term("contentStudio_aiStudioUnsaved")}</p>`;
    }
    if (this._error) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
        <uui-button look="secondary" @click=${() => void this.#load()}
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
      <section class="readiness" aria-label=${this.localize.term("contentStudio_aiStudioReadiness")}>
        <h3>${this.localize.term("contentStudio_aiStudioReadiness")}</h3>
        <ul>
          ${readiness.issues.map(
            (issue) => html`<li>
              ${issue.message}
              ${issue.remedy === "settings-ai"
                ? html` · ${this.localize.term("contentStudio_aiStudioLinkSettingsAi")}`
                : nothing}
              ${issue.remedy === "settings-mappings"
                ? html` · ${this.localize.term("contentStudio_aiStudioLinkMappings")}`
                : nothing}
              ${issue.remedy === "content-save"
                ? html` · ${this.localize.term("contentStudio_aiStudioUnsaved")}`
                : nothing}
            </li>`,
          )}
        </ul>
      </section>
    `;
  }

  #renderComposer() {
    return html`
      <div class="composer">
        <label>
          ${this.localize.term("contentStudio_aiStudioOperation")}
          <select .value=${this._operation} @change=${(e: Event) => void this.#onOperationChange(e)}>
            <option value="improve">${this.localize.term("contentStudio_aiStudioOpImprove")}</option>
            <option value="generate">${this.localize.term("contentStudio_aiStudioOpGenerate")}</option>
            <option value="seo">${this.localize.term("contentStudio_aiStudioOpSeo")}</option>
            <option value="social">${this.localize.term("contentStudio_aiStudioOpSocial")}</option>
            <option value="health-remediate">${this.localize.term("contentStudio_aiStudioOpHealth")}</option>
          </select>
        </label>

        <fieldset>
          <legend>${this.localize.term("contentStudio_aiStudioProperties")}</legend>
          ${(this._plan?.items ?? []).map(
            (item) => html`<label class="prop">
              <input
                type="checkbox"
                .checked=${this._selectedRoles.includes(item.role)}
                @change=${(e: Event) =>
                  this.#toggleRole(item.role, (e.target as HTMLInputElement).checked)}
              />
              <span
                >${item.label} · ${item.role}
                ${item.maxChars
                  ? html` (${this.localize.term("contentStudio_aiStudioMaxChars", String(item.maxChars))})`
                  : nothing}</span
              >
              <span class="preview">${item.currentValuePreview || "—"}</span>
            </label>`,
          )}
          ${(this._plan?.unsupported ?? []).map(
            (u) =>
              html`<p class="meta" role="status">
                ${u.role}: ${u.reason}
              </p>`,
          )}
        </fieldset>

        <label>
          ${this.localize.term("contentStudio_aiStudioConnection")}
          <select
            .value=${this._connectionId}
            @change=${(e: Event) => {
              this._connectionId = (e.target as HTMLSelectElement).value;
              this._modelId = this.#connection()?.modelId ?? "";
            }}
          >
            ${this._connections.map(
              (c) => html`<option value=${c.id}>${c.displayName} (${c.endpointHost})</option>`,
            )}
          </select>
        </label>

        <label>
          ${this.localize.term("contentStudio_aiConnectionModel")}
          <input
            type="text"
            .value=${this._modelId}
            @input=${(e: Event) => {
              this._modelId = (e.target as HTMLInputElement).value;
            }}
          />
        </label>

        <label>
          ${this.localize.term("contentStudio_aiStudioBrief")}
          <textarea
            rows="4"
            maxlength=${BRIEF_MAX}
            .value=${this._brief}
            @input=${(e: Event) => {
              this._brief = (e.target as HTMLTextAreaElement).value;
            }}
          ></textarea>
          <span class="meta"
            >${this._brief.length} / ${BRIEF_MAX}</span
          >
        </label>

        <uui-button
          look="primary"
          ?disabled=${this._busy || !this._connectionId || !this.#selectedItems().length}
          @click=${() => void this.#openPreflightAndSubmit()}
          >${this.localize.term("contentStudio_aiStudioGenerate")}</uui-button
        >
      </div>
    `;
  }

  #renderJobStatus() {
    const job = this._job;
    if (!job) return nothing;
    const cancellable = isCancellableJobState(job.state, job.cancelRequested);
    return html`
      <section class="job" aria-live="polite">
        <h3>${this.localize.term("contentStudio_aiStudioJobStatus")}</h3>
        <p>
          ${job.state}
          ${job.failureKind ? html` · ${job.failureKind}` : nothing}
          ${job.failureMessage ? html` — ${job.failureMessage}` : nothing}
        </p>
        ${cancellable
          ? html`<uui-button look="secondary" @click=${() => void this.#cancelJob()}
              >${this.localize.term("contentStudio_aiStudioCancel")}</uui-button
            >`
          : nothing}
        ${job.state === "Completed" && job.proposalId && job.proposalId !== EMPTY_GUID
          ? html`<uui-button look="primary" @click=${() => void this.#openProposal(job.proposalId)}
              >${this.localize.term("contentStudio_aiStudioOpenProposal")}</uui-button
            >`
          : nothing}
      </section>
    `;
  }

  static override styles = [
    css`
      :host {
        display: block;
        padding: var(--uui-size-layout-1);
      }
      .meta {
        color: var(--uui-color-text-alt);
      }
      .ok {
        color: var(--uui-color-positive-standalone);
      }
      .composer,
      .readiness,
      .job {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        margin-top: var(--uui-size-space-4);
      }
      label {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
      }
      .prop {
        display: grid;
        grid-template-columns: auto 1fr;
        gap: var(--uui-size-space-2);
        align-items: start;
      }
      .prop .preview {
        grid-column: 2;
        color: var(--uui-color-text-alt);
        font-size: 0.9em;
      }
      .status {
        display: flex;
        gap: var(--uui-size-space-3);
        align-items: center;
      }
      textarea,
      input,
      select {
        width: 100%;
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
