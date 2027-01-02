import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, property, state, nothing, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoWorkflowsApi, type WorkflowExecution, type WorkflowExecutionFilters, type WorkflowExecutionState } from "../api/inqivo-workflows.js";
import { diagnosticsError, executionDate, executionFailureLabel, executionStateLabel, EXECUTION_PAGE_SIZE, validExecutionFilters } from "../builder/workflow-diagnostics.model.js";
import { INQIVO_WORKFLOW_EXECUTION_MODAL } from "./inqivo-workflow-execution.modal.token.js";

@customElement("umbfy-inqivo-workflow-history")
export class InqivoWorkflowHistoryElement extends UmbLitElement {
  @property({ attribute: false }) root = "";
  @property({ attribute: false }) formId = "";
  @state() private _items: WorkflowExecution[] = [];
  @state() private _total = 0;
  @state() private _page = 1;
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _denied = false;
  @state() private _modalOpen = false;
  @state() private _state: WorkflowExecutionState | "" = "";
  @state() private _executionId = "";
  @state() private _from = "";
  @state() private _before = "";
  #filters: WorkflowExecutionFilters = {};
  #scope = "";
  #owner?: AbortController;
  #request?: AbortController;

  override willUpdate(): void {
    const scope = this.root + "/" + this.formId;
    if (scope === this.#scope) return;
    this.#scope = scope;
    this.#owner?.abort();
    this.#owner = new AbortController();
    this._state = ""; this._executionId = ""; this._from = ""; this._before = "";
    this.#filters = {};
    this._modalOpen = false;
    void this.#load(1);
  }

  override disconnectedCallback(): void {
    this.#scope = "";
    this.#owner?.abort();
    this.#request?.abort();
    this._items = [];
    this._total = 0;
    super.disconnectedCallback();
  }

  #current(request: AbortController) {
    return this.isConnected && this.#request === request && !request.signal.aborted && !this.#owner?.signal.aborted
      && this.#scope === this.root + "/" + this.formId;
  }

  #deny(error: FormsError) {
    this._items = [];
    this._total = 0;
    this._denied = true;
    this._error = diagnosticsError(error);
  }

  async #load(page: number) {
    const request = new AbortController();
    this.#request?.abort();
    this.#request = request;
    this._loading = true;
    this._error = "";
    this._denied = false;
    this._items = [];
    this._total = 0;
    this._page = page;
    if (!this.root || !this.formId) {
      this._loading = false;
      this._error = diagnosticsError(new FormsError("notFound"));
      return;
    }
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      request.signal.throwIfAborted();
      if (!auth) throw new FormsError("unauthorized");
      const result = await new InqivoWorkflowsApi(auth.getOpenApiConfiguration()).executions(this.root, this.formId,
        page, EXECUTION_PAGE_SIZE, this.#filters, request.signal);
      if (!this.#current(request)) return;
      if (!Array.isArray(result.items) || !Number.isSafeInteger(result.total) || result.total < 0
        || result.items.length > EXECUTION_PAGE_SIZE) throw new FormsError("failed");
      const last = Math.max(1, Math.ceil(result.total / EXECUTION_PAGE_SIZE));
      if (page > last) { void this.#load(last); return; }
      this._items = result.items;
      this._total = result.total;
    } catch (error) {
      if (!this.#current(request)) return;
      if (error instanceof FormsError && (error.kind === "unauthorized" || error.kind === "forbidden")) this.#deny(error);
      else this._error = diagnosticsError(error);
    } finally {
      if (this.#current(request)) this._loading = false;
    }
  }

  #apply(event: Event) {
    event.preventDefault();
    if (this._loading || this._modalOpen || this._denied) return;
    const filters: WorkflowExecutionFilters = {
      state: this._state || undefined, executionId: this._executionId.trim() || undefined,
      from: this._from || undefined, before: this._before || undefined,
    };
    if (!validExecutionFilters(filters)) { this._error = diagnosticsError(new FormsError("invalid")); return; }
    this.#filters = filters;
    void this.#load(1);
  }

  async #open(row: WorkflowExecution) {
    const owner = this.#owner;
    if (!owner || owner.signal.aborted || this._modalOpen || this._loading || this._denied) return;
    this._modalOpen = true;
    let refresh = true;
    try {
      const result = await umbOpenModal(this, INQIVO_WORKFLOW_EXECUTION_MODAL, { data: {
        root: this.root, formId: this.formId, executionId: row.id, ownerSignal: owner.signal,
      } });
      if (!this.isConnected || owner !== this.#owner || owner.signal.aborted) return;
      if (result?.denied) { refresh = false; this.#deny(new FormsError(result.denied)); }
    } catch { /* Closing the read-only sidebar has no side effects; refresh to avoid stale history. */ }
    finally {
      if (this.isConnected && owner === this.#owner && !owner.signal.aborted) {
        this._modalOpen = false;
        if (refresh) void this.#load(this._page);
      }
    }
  }

  override render() {
    const busy = this._loading || this._modalOpen;
    const pages = Math.max(1, Math.ceil(this._total / EXECUTION_PAGE_SIZE));
    return html`<section data-testid="inqivo-workflow-history" aria-label="Workflow execution history">
      <header><div><h2>Execution history</h2><p class="muted">Read-only records for this form allowed by the current licence. Delivery status is shown per execution.</p></div>
        <uui-button label="Refresh execution history" look="secondary" ?disabled=${busy} @click=${() => void this.#load(this._page)}>Refresh</uui-button>
      </header>
      ${this._error ? html`<p role="alert" class="alert">${this._error}</p>` : nothing}
      ${!this._denied ? html`
        <form class="filters" @submit=${(event: Event) => this.#apply(event)}>
          <label>Status<select aria-label="Execution status" .value=${this._state} ?disabled=${busy} @change=${(event: Event) => { this._state = (event.target as HTMLSelectElement).value as WorkflowExecutionState | ""; }}>
            <option value="">All statuses</option><option value="pending">Pending</option><option value="running">Running</option>
            <option value="succeeded">Succeeded</option><option value="deadLettered">Dead-lettered</option>
          </select></label>
          <label>Execution ID<input type="search" aria-label="Search execution ID" placeholder="Exact execution ID" maxlength="36"
            .value=${this._executionId} ?disabled=${busy} @input=${(event: Event) => { this._executionId = (event.target as HTMLInputElement).value; }}></label>
          <label>Created from (UTC)<input type="date" aria-label="Created from" .value=${this._from} ?disabled=${busy}
            @input=${(event: Event) => { this._from = (event.target as HTMLInputElement).value; }}></label>
          <label>Created before (UTC)<input type="date" aria-label="Created before" .value=${this._before} ?disabled=${busy}
            @input=${(event: Event) => { this._before = (event.target as HTMLInputElement).value; }}></label>
          <button class="filter-button" type="submit" ?disabled=${busy}>Apply filters</button>
        </form>
        ${this._loading ? html`<p role="status"><uui-loader></uui-loader> Loading execution history…</p>`
          : this._items.length ? html`
            <div class="table-scroll"><table data-testid="inqivo-workflow-history-table">
              <thead><tr><th>Execution ID</th><th>Status</th><th>Workflow</th><th>Form</th><th>Attempts</th><th>Created (UTC)</th><th>Failure</th><th>Details</th></tr></thead>
              <tbody>${repeat(this._items, row => row.id, row => html`<tr>
                <td class="id">${row.id}</td><td><span class="status">${executionStateLabel(row.state)}</span></td>
                <td>v${row.workflowVersionNumber}</td><td>v${row.formVersionNumber}</td><td>${row.attemptCount}</td>
                <td>${executionDate(row.createdUtc)}</td><td>${executionFailureLabel(row.failureCode)}</td>
                <td><uui-button label=${"View execution " + row.id} look="secondary" ?disabled=${busy} @click=${() => void this.#open(row)}>View</uui-button></td>
              </tr>`)}</tbody>
            </table></div>
            <footer><span>${this._total} execution${this._total === 1 ? "" : "s"} · Page ${this._page} of ${pages}</span>
              <div class="paging">
                <uui-button label="Previous page" look="secondary" ?disabled=${busy || this._page <= 1} @click=${() => void this.#load(this._page - 1)}>Previous</uui-button>
                <uui-button label="Next page" look="secondary" ?disabled=${busy || this._page >= pages || this._page >= 10000} @click=${() => void this.#load(this._page + 1)}>Next</uui-button>
              </div>
            </footer>`
            : !this._error ? html`<uui-box data-testid="inqivo-workflow-history-empty"><p>No workflow executions match these filters.</p></uui-box>` : nothing}
      ` : nothing}
    </section>`;
  }

  static override styles = [UmbTextStyles, css`
    :host { display: block; min-width: 0; }
    section { display: grid; gap: var(--uui-size-space-4); }
    header, footer, .paging { display: flex; align-items: center; flex-wrap: wrap; gap: var(--uui-size-space-3); }
    header, footer { justify-content: space-between; }
    h2, p { margin: 0; }
    .muted { color: var(--uui-color-text-alt); }
    .alert { padding: var(--uui-size-space-3); border-left: 4px solid var(--uui-color-warning); background: var(--uui-color-surface-alt); }
    .filters { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 155px), 1fr)); align-items: end; gap: var(--uui-size-space-3); }
    label { display: grid; gap: var(--uui-size-space-1); font-weight: 500; }
    input, select, .filter-button { font: inherit; box-sizing: border-box; width: 100%; min-width: 0; padding: 8px; color: var(--uui-color-text); background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 3px; }
    .filter-button { cursor: pointer; font-weight: 600; }
    .filter-button:disabled { opacity: .6; cursor: default; }
    :is(input, select, button):focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .table-scroll { width: 100%; overflow-x: auto; border: 1px solid var(--uui-color-border); background: var(--uui-color-surface); border-radius: 4px; }
    table { width: 100%; border-collapse: collapse; }
    th, td { padding: var(--uui-size-space-3); text-align: left; border-bottom: 1px solid var(--uui-color-divider); vertical-align: middle; }
    th { font-weight: 600; background: var(--uui-color-surface-alt); white-space: nowrap; }
    tr:last-child td { border-bottom: 0; }
    .id { font-family: monospace; overflow-wrap: anywhere; min-width: 130px; }
    .status { font-weight: 600; white-space: nowrap; }
  `];
}

declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-workflow-history": InqivoWorkflowHistoryElement } }
export default InqivoWorkflowHistoryElement;
