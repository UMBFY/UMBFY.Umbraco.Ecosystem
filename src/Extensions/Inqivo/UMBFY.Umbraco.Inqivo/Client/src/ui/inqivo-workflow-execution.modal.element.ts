import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoWorkflowsApi, type WorkflowExecutionDetail } from "../api/inqivo-workflows.js";
import { workflowActionName } from "../builder/workflow-builder.model.js";
import { diagnosticsError, executionDate, executionFailureLabel, executionStateLabel } from "../builder/workflow-diagnostics.model.js";
import type { WorkflowExecutionModalData, WorkflowExecutionModalValue } from "./inqivo-workflow-execution.modal.token.js";

@customElement("umbfy-inqivo-workflow-execution-modal")
export class InqivoWorkflowExecutionModalElement extends UmbModalBaseElement<WorkflowExecutionModalData, WorkflowExecutionModalValue> {
  @state() private _detail?: WorkflowExecutionDetail;
  @state() private _loading = true;
  @state() private _error = "";
  #request?: AbortController;
  #owner?: AbortSignal;
  #closed = false;
  #refresh = false;
  readonly #ownerAbort = () => {
    this.#clear();
    if (!this.#closed && this.isConnected) { this.#closed = true; this._rejectModal(); }
  };

  override connectedCallback(): void {
    super.connectedCallback();
    this.#closed = false;
    this.#refresh = false;
    this.#owner = this.data?.ownerSignal;
    if (this.#owner?.aborted) { this.#ownerAbort(); return; }
    this.#owner?.addEventListener("abort", this.#ownerAbort, { once: true });
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#closed = true;
    this.#owner?.removeEventListener("abort", this.#ownerAbort);
    this.#owner = undefined;
    this.#clear();
    super.disconnectedCallback();
  }

  #clear() {
    this.#request?.abort();
    this.#request = undefined;
    this._detail = undefined;
    this._error = "";
    this._loading = false;
  }

  #current(request: AbortController) {
    return this.isConnected && !this.#closed && !this.#owner?.aborted && this.#request === request && !request.signal.aborted;
  }

  #close(denied?: WorkflowExecutionModalValue["denied"]) {
    if (this.#closed) return;
    this.#closed = true;
    this.#clear();
    this.value = denied ? { denied } : { refresh: this.#refresh };
    this._submitModal();
  }

  async #load() {
    if (this.#closed || this.#owner?.aborted) return;
    this.#clear();
    const data = this.data;
    if (!data?.root || !data.formId || !data.executionId) { this._error = diagnosticsError(new FormsError("notFound")); return; }
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      request.signal.throwIfAborted();
      if (!auth) throw new FormsError("unauthorized");
      const detail = await new InqivoWorkflowsApi(auth.getOpenApiConfiguration()).execution(data.root, data.formId, data.executionId, request.signal);
      if (!this.#current(request)) return;
      if (detail.execution.id.toLowerCase() !== data.executionId.toLowerCase() || !Array.isArray(detail.steps)) throw new FormsError("failed");
      this._detail = detail;
    } catch (error) {
      if (!this.#current(request)) return;
      if (error instanceof FormsError && (error.kind === "unauthorized" || error.kind === "forbidden")) {
        this.#close(error.kind);
        return;
      }
      this._error = diagnosticsError(error);
      if (error instanceof FormsError && error.kind === "notFound") this.#refresh = true;
    } finally {
      if (this.#current(request)) this._loading = false;
    }
  }

  override render() {
    const detail = this._detail, execution = detail?.execution;
    return html`<umb-body-layout headline="Workflow execution">
      <div class="content" data-testid="inqivo-workflow-execution-sidebar">
        <p class="muted">Read-only diagnostics. Email and webhook delivery outcomes may be uncertain; no manual retry is available.</p>
        ${this._loading ? html`<p role="status"><uui-loader></uui-loader> Loading execution…</p>` : nothing}
        ${this._error ? html`<p role="alert" class="alert">${this._error}</p>` : nothing}
        ${execution && detail ? html`
          <uui-box headline="Execution summary">
            <dl>
              <dt>Execution ID</dt><dd class="id">${execution.id}</dd>
              <dt>Status</dt><dd>${executionStateLabel(execution.state)}</dd>
              <dt>Form version</dt><dd>${execution.formVersionNumber}</dd>
              <dt>Workflow version</dt><dd>${execution.workflowVersionNumber}</dd>
              <dt>Attempts</dt><dd>${execution.attemptCount}</dd>
              <dt>Created (UTC)</dt><dd>${executionDate(execution.createdUtc)}</dd>
              <dt>Updated (UTC)</dt><dd>${executionDate(execution.updatedUtc)}</dd>
              <dt>Completed (UTC)</dt><dd>${executionDate(execution.completedUtc)}</dd>
              <dt>Failure</dt><dd>${executionFailureLabel(execution.failureCode)}</dd>
            </dl>
          </uui-box>
          <h3>Action checkpoints</h3>
          ${!detail.configurationAvailable ? html`<p class="alert">Historical action names are unavailable; only stored checkpoint metadata is shown.</p>` : nothing}
          ${detail.steps.length ? detail.steps.map(step => html`
            <uui-box data-testid="inqivo-workflow-checkpoint">
              <div class="heading"><strong>Step ${step.number} · ${step.providerAlias ? workflowActionName(step.providerAlias) : "Action type unavailable"}</strong>
                <span class="status">${executionStateLabel(step.state)}</span></div>
              <dl>
                <dt>Attempts</dt><dd>${step.attemptCount}</dd>
                <dt>Updated (UTC)</dt><dd>${executionDate(step.updatedUtc)}</dd>
                <dt>Completed (UTC)</dt><dd>${executionDate(step.completedUtc)}</dd>
                <dt>Failure</dt><dd>${executionFailureLabel(step.failureCode)}</dd>
              </dl>
            </uui-box>`) : html`<p class="muted">No action checkpoints are available.</p>`}
        ` : nothing}
      </div>
      <uui-button slot="actions" label="Refresh execution" look="secondary" ?disabled=${this._loading} @click=${() => void this.#load()}>Refresh</uui-button>
      <uui-button slot="actions" label="Close execution" look="primary" @click=${() => this.#close()}>Close</uui-button>
    </umb-body-layout>`;
  }

  static override styles = [UmbTextStyles, css`
    .content { display: grid; gap: var(--uui-size-space-4); padding: var(--uui-size-space-4); min-width: 0; }
    p, h3 { margin: 0; }
    .muted { color: var(--uui-color-text-alt); }
    .alert { padding: var(--uui-size-space-3); border-left: 4px solid var(--uui-color-warning); background: var(--uui-color-surface-alt); }
    dl { display: grid; grid-template-columns: minmax(100px, 1fr) minmax(0, 2fr); gap: var(--uui-size-space-2); margin: var(--uui-size-space-3) 0 0; }
    dt { font-size: var(--uui-type-small-size); color: var(--uui-color-text-alt); }
    dd { margin: 0; overflow-wrap: anywhere; }
    .heading { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--uui-size-space-2); }
    .status { background: var(--uui-color-surface-alt); border-radius: 3px; padding: 3px 7px; }
    .id { font-family: monospace; }
  `];
}

declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-workflow-execution-modal": InqivoWorkflowExecutionModalElement } }
export default InqivoWorkflowExecutionModalElement;
