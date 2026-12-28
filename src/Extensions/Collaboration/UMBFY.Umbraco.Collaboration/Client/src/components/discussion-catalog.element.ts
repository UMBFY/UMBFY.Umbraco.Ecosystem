import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { requestDiscussion } from "../services/discussions-api.js";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import { discussionTargetLabel, discussionScopeLabel, requestTypeLabel, statusLabel } from "../services/property-discussion.model.js";
import "./editorial-task-board.element.js";
import "./discussion-inbox.element.js";
import "./team-workspace-overview.element.js";
import "./activity-history.element.js";
import { WORKSPACE_TASK_FILTERS, type WorkspaceQueue, type WorkspaceTaskFilter } from "../services/team-workspace.model.js";
import { DASHBOARD_VIEWS, DASHBOARD_LABELS, dashboardView, type CollaborationDashboardView } from "../services/collaboration-dashboard.model.js";
import type { DiscussionTarget } from "../services/discussion-inbox.model.js";

interface CatalogItem extends DiscussionTarget {
  preview: string; authorName: string; status: string; createdUtc: string; updatedUtc: string;
}
interface CatalogPage { items: CatalogItem[]; hasMore: boolean }

@customElement("umbfy-collaboration-discussion-catalog")
export class DiscussionCatalogElement extends UmbLitElement {
  @state() private _view: CollaborationDashboardView = dashboardView(location.hash);
  @state() private _items: CatalogItem[] = [];
  @state() private _filter = "all";
  @state() private _kind = "all";
  @state() private _skip = 0;
  @state() private _more = false;
  @state() private _loading = false;
  @state() private _loaded = false;
  @state() private _error = "";
  #request?: AbortController;
  @state() private _taskFilter?: WorkspaceTaskFilter;

  override connectedCallback(): void {
    super.connectedCallback();
    this._view = dashboardView(location.hash);
    window.addEventListener("hashchange", this.#syncView);
    window.addEventListener("changestate", this.#syncView);
    if (this._view === "discussions") void this.#load();
  }
  override disconnectedCallback(): void {
    this.#request?.abort();
    window.removeEventListener("hashchange", this.#syncView);
    window.removeEventListener("changestate", this.#syncView);
    super.disconnectedCallback();
  }
  #syncView = (): void => {
    if (/^\/umbraco\/section\/(content|media)\/dashboard\/collaboration-discussions\/?$/.test(location.pathname))
      this.#selectView(dashboardView(location.hash), false);
  };
  #selectView(view: CollaborationDashboardView, updateUrl = true): void {
    if (view === this._view) return;
    this._view = view;
    if (view !== "tasks") this._taskFilter = undefined;
    if (updateUrl) {
      const url = new URL(location.href);
      url.hash = view;
      history.replaceState(history.state, "", url.pathname + url.search + url.hash);
    }
    if (view === "discussions") void this.#load();
    else this.#request?.abort();
  }

  #overviewNavigate(event: CustomEvent<WorkspaceQueue>): void {
    switch (event.detail) {
      case "assigned": case "reviews":
        this._taskFilter = WORKSPACE_TASK_FILTERS[event.detail];
        this.#selectView("tasks");
        break;
      case "discussions":
        this._filter = "open"; this._kind = "all"; this._skip = 0;
        this.#selectView("discussions");
        break;
      case "inbox": this.#selectView("inbox"); break;
    }
  }

  async #load(): Promise<void> {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    this._items = [];
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const query = new URLSearchParams({ skip: String(this._skip), take: "25" });
      if (this._filter !== "all") query.set("status", this._filter);
      if (this._kind !== "all") query.set("kind", this._kind);
      const result = await requestDiscussion<CatalogPage>(await auth.getOpenApiConfiguration(),
        "umbfy/collaboration/discussion-catalog?" + query.toString(), "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      this._items = result.items;
      this._more = result.hasMore;
      this._loaded = true;
    } catch {
      if (!request.signal.aborted) { this._error = "Could not load discussions. Please refresh."; this._more = false; }
    } finally { if (!request.signal.aborted) this._loading = false; }
  }

  async #open(item: CatalogItem): Promise<void> {
    try { await umbOpenModal(this, DISCUSSION_CATALOG_MODAL, { data: item }); }
    catch { /* Closing a sidebar without changes is normal. */ }
    if (this.isConnected && this._view === "discussions") await this.#load();
  }

  #filter(value: string, kind = false) {
    if (kind) this._kind = value;
    else this._filter = value;
    this._skip = 0;
    void this.#load();
  }

  override render() {
    return html`
      <uui-tab-group aria-label="Collaboration navigation" class="view-switch">
        ${DASHBOARD_VIEWS.map(view => {
          const label = DASHBOARD_LABELS[view];
          return html`<uui-tab label=${label} ?active=${this._view === view}
            @click=${() => this.#selectView(view)}>${label}</uui-tab>`;
        })}
      </uui-tab-group>
      <div class="page" role="tabpanel" aria-label=${DASHBOARD_LABELS[this._view]}>
        <uui-box>
        ${this._view === "overview" ? html`<umbfy-collaboration-overview @collaboration-overview-navigate=${this.#overviewNavigate}></umbfy-collaboration-overview>` :
          this._view === "inbox" ? html`<umbfy-collaboration-inbox></umbfy-collaboration-inbox>` :
          this._view === "activity" ? html`<umbfy-collaboration-activity></umbfy-collaboration-activity>` :
          this._view === "tasks" ? html`<umbfy-editorial-task-board .initialFilter=${this._taskFilter}></umbfy-editorial-task-board>` : html`
        <div class="toolbar">
          <div class="filters" role="group" aria-label="Discussion status">
            ${["all", "open", "resolved", "removed"].map(value => html`<uui-button look=${this._filter === value ? "primary" : "secondary"}
              aria-pressed=${this._filter === value} label=${"Show " + value + " discussions"} @click=${() => this.#filter(value)}>
              ${value === "all" ? "All" : value === "open" ? "Open" : value === "resolved" ? "Resolved" : "Removed"}</uui-button>`)}
          </div>
          <div class="filters" role="group" aria-label="Resource type">
            ${["all", "content", "media"].map(value => html`<uui-button compact look=${this._kind === value ? "secondary" : "default"}
              aria-pressed=${this._kind === value} label=${"Show " + value + " resource types"} @click=${() => this.#filter(value, true)}>
              ${value === "all" ? "All types" : value === "content" ? "Content" : "Media"}</uui-button>`)}
            <uui-button label="Refresh discussion list" ?disabled=${this._loading} @click=${() => void this.#load()}><uui-icon name="icon-refresh"></uui-icon> Refresh</uui-button>
          </div>
        </div>
        <div role="status">${this._error}</div>
        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : ""}
        ${this._loaded && !this._items.length && !this._loading && !this._error ? html`<p>No accessible discussions match this filter.</p>` : ""}
        ${this._items.length ? html`<div class="table-scroll"><uui-table>
          <uui-table-head>
            <uui-table-head-cell>Discussion</uui-table-head-cell><uui-table-head-cell>Resource</uui-table-head-cell>
            <uui-table-head-cell>Started by</uui-table-head-cell><uui-table-head-cell>Last activity</uui-table-head-cell><uui-table-head-cell>Status</uui-table-head-cell>
            <uui-table-head-cell>Details</uui-table-head-cell>
          </uui-table-head>
          ${this._items.map(item => html`<uui-table-row>
            <uui-table-cell><button type="button" class="title" @click=${() => void this.#open(item)}>${item.preview}</button></uui-table-cell>
            <uui-table-cell><strong>${item.resourceName}</strong><div class="caption">${item.resourceKind === "content" ? "Content" : "Media"}</div>
              ${item.property ? html`<div class="caption">${discussionTargetLabel(item.property.target)} · ${requestTypeLabel(item.property.requestType)}</div>${item.property.assigneeName ? html`<div class="caption">Assigned to ${item.property.assigneeName}</div>` : ""}` : ""}<div class="caption" data-discussion-scope>${discussionScopeLabel(item.property?.target, item.resourceCulture)}</div></uui-table-cell>
            <uui-table-cell>${item.authorName}</uui-table-cell>
            <uui-table-cell>${new Date(item.updatedUtc).toLocaleString()}</uui-table-cell>
            <uui-table-cell><uui-tag color=${item.status === "resolved" ? "positive" : item.status === "removed" ? "default" : "warning"}>
              ${statusLabel(item.status)}</uui-tag></uui-table-cell>
              <uui-table-cell><uui-button compact label="View discussion activity" @click=${() => void this.#open(item)}>
                View</uui-button></uui-table-cell>
          </uui-table-row>`)}
        </uui-table></div>` : ""}
        <div class="pagination">
          <uui-button label="Previous discussions" ?disabled=${this._skip === 0 || this._loading}
            @click=${() => { this._skip = Math.max(0, this._skip - 25); void this.#load(); }}>Previous</uui-button>
          <span>Page ${Math.floor(this._skip / 25) + 1}</span>
          <uui-button label="Next discussions" ?disabled=${!this._more || this._loading}
            @click=${() => { this._skip += 25; void this.#load(); }}>Next</uui-button>
        </div>
      `}</uui-box>
      </div>`;
  }
  static override styles = css`
    :host { display: block; }
    .view-switch {
      background: var(--uui-color-surface);
      border-bottom: 1px solid var(--uui-color-border);
      padding: 0 var(--uui-size-layout-1);
    }
    .page { padding: var(--uui-size-layout-1); }
    .toolbar, .filters, .pagination { display: flex; gap: 6px; align-items: center; flex-wrap: wrap; }
    .toolbar { justify-content: space-between; margin-bottom: 16px; }
    .pagination { justify-content: flex-end; margin-top: 16px; }
    .table-scroll { overflow-x: auto; }
    uui-table-cell { vertical-align: middle; }
    .title { border: 0; background: transparent; color: var(--uui-color-interactive); font: inherit; font-weight: 600;
      cursor: pointer; text-align: left; overflow-wrap: anywhere; max-width: 300px; padding: 4px 0; }
    .title:hover { text-decoration: underline; }
    .caption { color: var(--uui-color-text-alt); font-size: .8rem; }
  `;
}
export default DiscussionCatalogElement;
export { DiscussionCatalogElement as element };
