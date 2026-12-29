import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { requestDiscussion } from "../services/discussions-api.js";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import { discussionScopeLabel, statusLabel } from "../services/property-discussion.model.js";
import { inboxEventLabel, type DiscussionTarget, type InboxItem, type InboxPage } from "../services/discussion-inbox.model.js";
import { taskStatus } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";
import { WORKSPACE_QUERIES, inboxWorkspacePage, workspaceCount, type WorkspaceDiscussion, type WorkspacePage,
  type WorkspaceQueue, type WorkspaceResult, type WorkspaceTask } from "../services/team-workspace.model.js";

@customElement("umbfy-collaboration-overview")
export class CollaborationOverviewElement extends UmbLitElement {
  @state() private _assigned: WorkspaceResult<WorkspaceTask> = { state: "loading" };
  @state() private _reviews: WorkspaceResult<WorkspaceTask> = { state: "loading" };
  @state() private _discussions: WorkspaceResult<WorkspaceDiscussion> = { state: "loading" };
  @state() private _inbox: WorkspaceResult<InboxItem> = { state: "loading" };
  @state() private _opening = false;
  #request?: AbortController;
  #deadline = new TaskDeadlineClock(this);

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._assigned = { state: "loading" };
    this._reviews = { state: "loading" };
    this._discussions = { state: "loading" };
    this._inbox = { state: "loading" };
    // Separate responses so inbox outages cannot hide otherwise available work queues.
    const load = async <T>(fetchPage: () => Promise<WorkspacePage<T>>, update: (result: WorkspaceResult<T>) => void) => {
      try {
        const page = await fetchPage();
        if (!request.signal.aborted) update({ state: "ready", page });
      } catch {
        if (!request.signal.aborted) update({ state: "error" });
      }
    };
    const fetchPage = async <T>(path: string): Promise<T> => {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      return requestDiscussion<T>(await auth.getOpenApiConfiguration(), path, "GET", undefined, request.signal);
    };
    await Promise.all([
      load(() => fetchPage<WorkspacePage<WorkspaceTask>>(WORKSPACE_QUERIES.assigned), result => { this._assigned = result; }),
      load(() => fetchPage<WorkspacePage<WorkspaceTask>>(WORKSPACE_QUERIES.reviews), result => { this._reviews = result; }),
      load(() => fetchPage<WorkspacePage<WorkspaceDiscussion>>(WORKSPACE_QUERIES.discussions), result => { this._discussions = result; }),
      load(async () => inboxWorkspacePage(await fetchPage<InboxPage>(WORKSPACE_QUERIES.inbox)), result => { this._inbox = result; }),
    ]);
  }

  async #open(item: DiscussionTarget): Promise<void> {
    if (this._opening || !this.isConnected) return;
    this._opening = true;
    try { await umbOpenModal(this, DISCUSSION_CATALOG_MODAL, { data: item }); }
    catch { /* Closing a native sidebar is normal. */ }
    finally {
      this._opening = false;
      if (this.isConnected) await this.#load();
    }
  }

  #navigate(queue: WorkspaceQueue): void {
    this.dispatchEvent(new CustomEvent<WorkspaceQueue>("collaboration-overview-navigate", { detail: queue, bubbles: true, composed: true }));
  }

  #row(item: DiscussionTarget, title: string, extra: unknown) {
    return html`<li><button type="button" class="item" ?disabled=${this._opening} @click=${() => void this.#open(item)}>
      <strong>${title}</strong>
      <span class="resource">${item.resourceName} · ${discussionScopeLabel(item.property?.target, item.resourceCulture)}</span>
      <span class="meta">${extra}</span>
    </button></li>`;
  }

  #panel<T>(queue: WorkspaceQueue, title: string, icon: string, result: WorkspaceResult<T>,
    empty: string, action: string, renderItem: (item: T) => unknown) {
    return html`<section class="panel" aria-label=${title} data-queue=${queue}>
      <header class="panel-header">
        <h3><uui-icon name=${icon}></uui-icon> ${title}</h3>
        ${result.state === "ready" ? html`<span class="count" title="Number shown; + means more results are available">${workspaceCount(result.page)}</span>` : nothing}
      </header>
      <div class="body" aria-live="polite" aria-busy=${String(result.state === "loading")}>
        ${result.state === "loading" ? html`<uui-loader-bar></uui-loader-bar><p>Loading…</p>` :
          result.state === "error" ? html`<p role="alert">Could not load this queue. Refresh to try again.</p>` :
          result.page.items.length ? html`<ul>${result.page.items.map(renderItem)}</ul>` : html`<p>${empty}</p>`}
      </div>
      <footer><uui-button look="secondary" label=${action} @click=${() => this.#navigate(queue)}>${action} <uui-icon name="icon-arrow-right"></uui-icon></uui-button></footer>
    </section>`;
  }

  override render() {
    const loading = [this._assigned, this._reviews, this._discussions, this._inbox].some(result => result.state === "loading");
    const task = (item: WorkspaceTask) => this.#row(item, item.task.title,
      html`${taskStatus(item.task.status)} · ${item.task.assigneeName} ${renderTaskDeadline(item.task, this.#deadline.today)}`);
    return html`
      <div class="top">
        <p>Your assigned work, review requests and recent activity.</p>
        <uui-button label="Refresh overview" ?disabled=${loading} @click=${() => void this.#load()}><uui-icon name="icon-refresh"></uui-icon> Refresh</uui-button>
      </div>
      <div class="grid">
        ${this.#panel("assigned", "My active tasks", "icon-list", this._assigned, "You have no active assigned tasks.", "View my tasks", task)}
        ${this.#panel("reviews", "Awaiting my review", "icon-check", this._reviews, "None of the tasks you created are awaiting review.", "View tasks in review", task)}
        ${this.#panel("discussions", "Open discussions", "icon-chat", this._discussions, "No accessible open discussions.", "View open discussions",
          item => this.#row(item, item.preview, html`${item.authorName} · ${statusLabel(item.status)} · ${new Date(item.updatedUtc).toLocaleDateString()}`))}
        ${this.#panel("inbox", "Recent notifications", "icon-bell", this._inbox, "No notifications yet.", "View inbox",
          item => this.#row(item, inboxEventLabel(item.eventType), html`${item.task?.title ?? ""} ${new Date(item.createdUtc).toLocaleString()} ${!item.read ? html`<uui-tag color="positive">Unread</uui-tag>` : nothing}`))}
      </div>
      <p class="note">Showing up to three items per queue. A + indicates more results are available.</p>
    `;
  }

  static override styles = [taskDeadlineStyles, css`
    :host { display: block; color: var(--uui-color-text); container-type: inline-size; }
    .top { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--uui-size-space-3); margin-bottom: var(--uui-size-space-4); }
    .top p { margin: 0; }
    .grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--uui-size-space-4); }
    @container (max-width: 700px) { .grid { grid-template-columns: minmax(0, 1fr); } }
    .panel { min-width: 0; display: flex; flex-direction: column; border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); background: var(--uui-color-surface); }
    .panel-header { display: flex; justify-content: space-between; align-items: center; gap: 8px; padding: 12px 16px; border-bottom: 1px solid var(--uui-color-border); }
    h3 { margin: 0; display: flex; align-items: center; gap: 8px; font-size: var(--uui-type-default-size); font-weight: 600; }
    .count { font-weight: 600; font-variant-numeric: tabular-nums; }
    .body { flex: 1; min-height: 88px; }
    .body p { padding: 8px 16px; color: var(--uui-color-text-alt); }
    ul { list-style: none; margin: 0; padding: 0; }
    li + li { border-top: 1px solid var(--uui-color-border); }
    .item { display: grid; gap: 5px; width: 100%; border: 0; padding: 12px 16px; background: none; color: inherit; text-align: start; font: inherit; cursor: pointer; overflow-wrap: anywhere; }
    .item:hover { background: var(--uui-color-surface-alt); }
    .item:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: -2px; }
    .resource, .meta, .note { color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
    .meta { display: flex; gap: 5px; flex-wrap: wrap; align-items: center; }
    footer { border-top: 1px solid var(--uui-color-border); padding: 8px 12px; }
    .note { margin-top: var(--uui-size-space-4); }
  `];
}

declare global {
  interface HTMLElementTagNameMap { "umbfy-collaboration-overview": CollaborationOverviewElement; }
}
