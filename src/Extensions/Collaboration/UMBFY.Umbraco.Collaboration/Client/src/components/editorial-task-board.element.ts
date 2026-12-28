import { css, html, customElement, property, state, nothing, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { requestDiscussion } from "../services/discussions-api.js";
import { EDITORIAL_TASK_MODAL } from "../services/editorial-task-modal.token.js";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import { localDate, taskDeadline, taskStatus, taskPriority, type EditorialTask } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";
import { discussionTargetLabel, discussionScopeLabel } from "../services/property-discussion.model.js";
import type { WorkspaceTaskFilter } from "../services/team-workspace.model.js";
import type { DiscussionTarget } from "../services/discussion-inbox.model.js";

interface TaskItem extends DiscussionTarget { task: EditorialTask; authorName: string; }
interface TaskPage { items: TaskItem[]; hasMore: boolean }
const STATES = ["open", "in-progress", "awaiting-review", "resolved", "cancelled"];
const PAGE_SIZE = 25;

@customElement("umbfy-editorial-task-board")
export class EditorialTaskBoardElement extends UmbLitElement {
  @property({ attribute: false }) initialFilter?: WorkspaceTaskFilter;
  @state() private _scope = "assigned";
  @state() private _status = "active";
  @state() private _search = "";
  @state() private _overdue = false;
  @state() private _layout = "list";
  @state() private _page: TaskPage = { items: [], hasMore: false };
  @state() private _skip = 0;
  @state() private _loading = false;
  @state() private _error = "";
  #request?: AbortController;
  #deadlineClock = new TaskDeadlineClock(this);

  override connectedCallback(): void {
    super.connectedCallback();
    if (this.initialFilter) { this._scope = this.initialFilter.scope; this._status = this.initialFilter.status; }
    void this.#load();
  }
  override disconnectedCallback(): void { this.#request?.abort(); super.disconnectedCallback(); }
  protected override updated(changedProperties: PropertyValues): void {
    super.updated(changedProperties);
    // A native select assigned before its dynamic options are inserted falls back to its first option.
    // Reconcile after Lit has committed the option nodes so the visible filter matches the API query.
    const select = this.shadowRoot?.querySelector<HTMLSelectElement>('select[aria-label="Task status filter"]');
    if (select && select.value !== this._status) select.value = this._status;
  }
  async #load(reset = false): Promise<void> {
    if (reset) this._skip = 0;
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    this._page = { items: [], hasMore: false };
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const query = new URLSearchParams({ scope: this._scope, skip: String(this._skip), take: String(PAGE_SIZE) });
      if (this._status !== "all") query.set("status", this._status);
      if (this._search.trim()) query.set("search", this._search.trim());
      if (this._overdue) query.set("overdueBefore", localDate());
      const page = await requestDiscussion<TaskPage>(await auth.getOpenApiConfiguration(),
        "umbfy/collaboration/tasks?" + query, "GET", undefined, request.signal);
      if (!request.signal.aborted) {
        this._page = page;
        if (!page.items.length && this._skip > 0) { this._skip = Math.max(0, this._skip - PAGE_SIZE); void this.#load(); }
      }
    } catch {
      if (!request.signal.aborted) this._error = "Could not load tasks. Refresh to try again.";
    } finally { if (!request.signal.aborted) this._loading = false; }
  }
  async #open(item: TaskItem): Promise<void> {
    try { await umbOpenModal(this, DISCUSSION_CATALOG_MODAL, { data: item }); }
    catch { /* Sidebar dismissal is normal. */ }
    if (this.isConnected) await this.#load();
  }
  async #create(): Promise<void> {
    try {
      await umbOpenModal(this, EDITORIAL_TASK_MODAL, { data: {} });
      if (!this.isConnected) return;
      this._scope = "created";
      this._status = "active";
      this._overdue = false;
      this._search = "";
      await this.#load(true);
    } catch { /* Dismissed without creation. */ }
  }
  #due(task: EditorialTask) {
    return renderTaskDeadline(task, this.#deadlineClock.today);
  }
  #card(item: TaskItem) {
    return html`<button type="button" class="task-card" data-task-deadline=${taskDeadline(item.task, this.#deadlineClock.today)?.kind ?? nothing} @click=${() => void this.#open(item)}>
      <strong>${item.task.title}</strong>
      <span>${item.resourceName}${item.property ? " · " + discussionTargetLabel(item.property.target) : ""}</span>
      <small data-discussion-scope>${discussionScopeLabel(item.property?.target, item.resourceCulture)}</small>
      <span>${item.task.assigneeName} · ${taskPriority(item.task.priority)}</span>
      <span>${this.#due(item.task)}</span>
    </button>`;
  }
  override render() {
    return html`<div class="toolbar">
      <uui-button-group role="group" aria-label="Task ownership">
        ${[["assigned", "My tasks"], ["created", "Assigned by me"], ["all", "Both"]].map(([value,label]) =>
          html`<uui-button look=${this._scope === value ? "primary" : "outline"} label=${label} aria-pressed=${String(this._scope === value)} @click=${() => { this._scope = value; void this.#load(true); }}>${label}</uui-button>`)}
      </uui-button-group>
      <div class="view-actions"><uui-button-group role="group" aria-label="Task layout">
        ${["list","board"].map(value => html`<uui-button look=${this._layout === value ? "primary" : "outline"} label=${value === "list" ? "List view" : "Board view"} aria-pressed=${String(this._layout === value)}
          @click=${() => { this._layout = value; }}>${value === "list" ? "List" : "Board"}</uui-button>`)}
      </uui-button-group>
      <uui-button look="primary" label="New editorial task" @click=${() => void this.#create()}><uui-icon name="icon-add"></uui-icon> New task</uui-button></div>
    </div>
    <div class="filters">
      <label>Status<select aria-label="Task status filter" .value=${this._status} @change=${(e: Event) => { this._status = (e.target as HTMLSelectElement).value; void this.#load(true); }}>
        <option value="active">Active</option><option value="all">All statuses</option>
        ${STATES.map(status => html`<option value=${status}>${taskStatus(status)}</option>`)}
      </select></label>
      <label>Search<uui-input label="Search tasks" maxlength="80" .value=${this._search}
        @input=${(e: Event) => { this._search = (e.target as HTMLInputElement).value; }}
        @keydown=${(e: KeyboardEvent) => { if (e.key === "Enter") void this.#load(true); }}></uui-input></label>
      <uui-button look="secondary" label="Search task list" @click=${() => void this.#load(true)}>Search</uui-button>
      <label class="check"><input type="checkbox" .checked=${this._overdue} @change=${(e: Event) => { this._overdue = (e.target as HTMLInputElement).checked; void this.#load(true); }}> Overdue only</label>
      <uui-button label="Refresh tasks" ?disabled=${this._loading} @click=${() => void this.#load()}><uui-icon name="icon-refresh"></uui-icon> Refresh</uui-button>
    </div>

    <div role="status">${this._error}</div>
    ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
    ${!this._loading && !this._error && this._page.items.length === 0 ? html`<p>No tasks match these filters.</p>` : nothing}
    ${this._page.items.length && this._layout === "list" ? html`<div class="table-scroll"><uui-table>
      <uui-table-head><uui-table-head-cell>Task</uui-table-head-cell><uui-table-head-cell>Resource</uui-table-head-cell><uui-table-head-cell>Assignee</uui-table-head-cell>
        <uui-table-head-cell>Priority</uui-table-head-cell><uui-table-head-cell>Due date</uui-table-head-cell><uui-table-head-cell>Status</uui-table-head-cell></uui-table-head>
      ${this._page.items.map(item => html`<uui-table-row data-task-deadline=${taskDeadline(item.task, this.#deadlineClock.today)?.kind ?? nothing}>
        <uui-table-cell><button class="title" type="button" @click=${() => void this.#open(item)}>${item.task.title}</button></uui-table-cell>
        <uui-table-cell>${item.resourceName}${item.property ? html`<small>${discussionTargetLabel(item.property.target)}</small>` : nothing}<small data-discussion-scope>${discussionScopeLabel(item.property?.target, item.resourceCulture)}</small></uui-table-cell>
        <uui-table-cell>${item.task.assigneeName}</uui-table-cell>
        <uui-table-cell><uui-tag color=${item.task.priority === "high" ? "danger" : "default"}>${taskPriority(item.task.priority)}</uui-tag></uui-table-cell>
        <uui-table-cell>${this.#due(item.task)}</uui-table-cell>
        <uui-table-cell><uui-tag color=${item.task.status === "resolved" ? "positive" : "default"}>${taskStatus(item.task.status)}</uui-tag></uui-table-cell>
      </uui-table-row>`)}
    </uui-table></div>` : nothing}
    ${this._page.items.length && this._layout === "board" ? html`<p class="hint">Board shows tasks on this page. Open a task to change its status.</p>
      <div class="board">${STATES.filter(status => this._status === "all" || this._status === status || (this._status === "active" && !["resolved","cancelled"].includes(status))).map(status => {
        const items = this._page.items.filter(item => item.task.status === status);
        return html`<section class="column"><h3>${taskStatus(status)} <uui-tag>${items.length}</uui-tag></h3>
          ${items.map(item => this.#card(item))}${!items.length ? html`<p class="hint">No tasks</p>` : nothing}</section>`;
      })}</div>` : nothing}
    <nav class="pagination" aria-label="Task pages">
      <uui-button label="Previous tasks" ?disabled=${this._skip === 0 || this._loading} @click=${() => { this._skip -= PAGE_SIZE; void this.#load(); }}>Previous</uui-button>
      <span>Page ${Math.floor(this._skip / PAGE_SIZE) + 1}</span>
      <uui-button label="Next tasks" ?disabled=${!this._page.hasMore || this._loading} @click=${() => { this._skip += PAGE_SIZE; void this.#load(); }}>Next</uui-button>
    </nav>`;
  }
  static override styles = [taskDeadlineStyles, css`
    :host { display:block; }
    .toolbar,.view-actions,.filters,.pagination { display:flex; flex-wrap:wrap; align-items:center; gap:10px; }
    .toolbar { justify-content:space-between; margin-bottom:14px; }
    .filters { align-items:flex-end; }
    label { display:grid; gap:4px; }
    label.check { display:flex; align-items:center; gap:4px; padding:10px; }
    select { font:inherit; padding:8px; color:var(--uui-color-text); background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:4px; }
    .hint,small { display:block; color:var(--uui-color-text-alt); }
    .table-scroll,.board { overflow-x:auto; }
    .title { background:none; border:0; color:var(--uui-color-interactive); font:inherit; font-weight:600; cursor:pointer; text-align:left; overflow-wrap:anywhere; }
    .board { display:flex; align-items:flex-start; gap:12px; }
    .column { flex:1 0 210px; min-width:210px; background:var(--uui-color-surface-alt); padding:12px; border-radius:6px; }
    h3 { display:flex; justify-content:space-between; align-items:center; font-size:1rem; margin:0 0 10px; }
    .task-card { display:grid; gap:6px; box-sizing:border-box; text-align:left; width:100%; padding:12px; margin-bottom:10px; border:1px solid var(--uui-color-border); border-radius:6px; background:var(--uui-color-surface); color:var(--uui-color-text); font:inherit; cursor:pointer; overflow-wrap:anywhere; }
    uui-table-row[data-task-deadline] { background: var(--deadline-tint); }
    uui-table-row[data-task-deadline] uui-table-cell:first-child { box-shadow: inset 3px 0 0 var(--deadline-accent); }
    .task-card[data-task-deadline] { background:var(--deadline-tint); border-inline-start:3px solid var(--deadline-accent); }
    .task-card:hover,.title:hover { text-decoration:underline; }
    .task-card span { font-size:.82rem; color:var(--uui-color-text-alt); }
    .pagination { justify-content:flex-end; margin-top:12px; }
  `];
}
