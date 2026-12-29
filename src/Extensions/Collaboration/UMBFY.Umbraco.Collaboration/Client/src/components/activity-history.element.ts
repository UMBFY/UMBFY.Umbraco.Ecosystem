import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { requestDiscussion } from "../services/discussions-api.js";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import type { DiscussionTarget } from "../services/discussion-inbox.model.js";
import type { ResourceKind } from "../services/discussions-api.js";

const LABELS: Record<string, string> = {
  saved: "Saved", published: "Published", unpublished: "Unpublished",
  "discussion-created": "Discussion started", "discussion-resolved": "Discussion resolved",
  "discussion-reopened": "Discussion reopened", "task-created": "Task created",
  "task-updated": "Task updated", "task-status-changed": "Task status changed",
};
interface ActivityItem {
  resourceKind: ResourceKind; resourceKey: string; resourceName: string; threadKey?: string | null;
  resourceCulture?: string | null; eventType: string; editor: string; createdUtc: string;
}
interface ActivityPage { enabled: boolean; items: ActivityItem[]; hasMore: boolean }

@customElement("umbfy-collaboration-activity")
export class ActivityHistoryElement extends UmbLitElement {
  @state() private _page?: ActivityPage;
  @state() private _loading = false;
  @state() private _error = "";
  @state() private _kind = "";
  @state() private _event = "";
  @state() private _mine = false;
  @state() private _from = "";
  @state() private _to = "";
  @state() private _skip = 0;
  #request?: AbortController;

  override connectedCallback() { super.connectedCallback(); void this.#load(); }
  override disconnectedCallback() { this.#request?.abort(); super.disconnectedCallback(); }

  async #load() {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    this._page = undefined;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const q = new URLSearchParams({ skip: String(this._skip), take: "25", mine: String(this._mine) });
      if (this._kind) q.set("kind", this._kind);
      if (this._event) q.set("eventType", this._event);
      if (this._from) q.set("from", this._from);
      if (this._to) q.set("to", this._to);
      const result = await requestDiscussion<ActivityPage>(await auth.getOpenApiConfiguration(),
        "umbfy/collaboration/activity?" + q, "GET", undefined, request.signal);
      if (!request.signal.aborted) this._page = result;
    } catch { if (!request.signal.aborted) this._error = "Could not load activity. Please refresh."; }
    finally { if (!request.signal.aborted) this._loading = false; }
  }

  #apply() { this._skip = 0; void this.#load(); }
  async #open(item: ActivityItem) {
    if (!item.threadKey) return;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) return;
      const current = await requestDiscussion<Pick<DiscussionTarget, "property" | "task" | "resourceCulture">>(
        await auth.getOpenApiConfiguration(), "umbfy/collaboration/discussions/" + item.resourceKind + "/" +
        item.resourceKey + "/" + item.threadKey, "GET");
      await umbOpenModal(this, DISCUSSION_CATALOG_MODAL, { data: {
        resourceKind: item.resourceKind, resourceKey: item.resourceKey, resourceName: item.resourceName,
        threadKey: item.threadKey, ...current,
      } });
    } catch { /* The conversation may have been removed or the sidebar closed. */ }
    if (this.isConnected) void this.#load();
  }

  override render() {
    return html`
      <div class="heading"><div><h2>Activity history</h2><p>Recent editorial events on resources you can access.</p></div>
        <uui-button label="Refresh activity" look="secondary" ?disabled=${this._loading} @click=${() => void this.#load()}><uui-icon name="icon-refresh"></uui-icon> Refresh</uui-button></div>
      ${this._page?.enabled === false ? html`<p role="status">Activity history is disabled. An administrator can enable it in Hub → Configuration → Collaboration.</p>` : html`
        <div class="filters">
          <label>Resource type<select aria-label="Activity resource type" .value=${this._kind} @change=${(e: Event) => { this._kind = (e.target as HTMLSelectElement).value; this.#apply(); }}>
            <option value="">All types</option><option value="content">Content</option><option value="media">Media</option></select></label>
          <label>Event<select aria-label="Activity event" .value=${this._event} @change=${(e: Event) => { this._event = (e.target as HTMLSelectElement).value; this.#apply(); }}>
            <option value="">All events</option>${Object.entries(LABELS).map(([key, label]) => html`<option value=${key}>${label}</option>`)}</select></label>
          <label>From (UTC)<input aria-label="Activity from date" type="date" .value=${this._from} @change=${(e: Event) => { this._from = (e.target as HTMLInputElement).value; this.#apply(); }}></label>
          <label>To (UTC)<input aria-label="Activity to date" type="date" .value=${this._to} @change=${(e: Event) => { this._to = (e.target as HTMLInputElement).value; this.#apply(); }}></label>
          <label class="mine"><input type="checkbox" .checked=${this._mine} @change=${(e: Event) => { this._mine = (e.target as HTMLInputElement).checked; this.#apply(); }}> My activity only</label>
        </div>
        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : ""}
        <div role="status">${this._error}</div>
        ${this._page?.enabled && !this._page.items.length ? html`<p>No accessible activity matches these filters.</p>` : ""}
        ${this._page?.items.length ? html`<div class="scroll"><uui-table>
          <uui-table-head><uui-table-head-cell>Event</uui-table-head-cell><uui-table-head-cell>Resource</uui-table-head-cell><uui-table-head-cell>Editor</uui-table-head-cell><uui-table-head-cell>Language</uui-table-head-cell><uui-table-head-cell>Date</uui-table-head-cell><uui-table-head-cell>Details</uui-table-head-cell></uui-table-head>
          ${this._page.items.map(item => html`<uui-table-row data-thread-key=${item.threadKey ?? ""} data-event-type=${item.eventType}>
            <uui-table-cell><strong>${LABELS[item.eventType] ?? item.eventType}</strong></uui-table-cell>
            <uui-table-cell>${item.resourceName}<div class="muted">${item.resourceKind === "content" ? "Content" : "Media"}</div></uui-table-cell>
            <uui-table-cell>${item.editor}</uui-table-cell><uui-table-cell>${item.resourceCulture ?? "Invariant"}</uui-table-cell>
            <uui-table-cell>${new Date(item.createdUtc).toLocaleString()}</uui-table-cell>
            <uui-table-cell>${item.threadKey ? html`<uui-button label="View activity discussion" look="secondary" @click=${() => void this.#open(item)}>View</uui-button>` : "—"}</uui-table-cell>
          </uui-table-row>`)}
        </uui-table></div>` : ""}
        ${this._page && (this._skip > 0 || this._page.hasMore) ? html`<div class="pager"><uui-button label="Previous activity page" ?disabled=${!this._skip} @click=${() => { this._skip -= 25; void this.#load(); }}>Previous</uui-button>
          <span>Page ${this._skip / 25 + 1}</span><uui-button label="Next activity page" ?disabled=${!this._page?.hasMore} @click=${() => { this._skip += 25; void this.#load(); }}>Next</uui-button></div>` : ""}
      `}`;
  }
  static override styles = css`
    :host { display: block; }
    .heading, .filters, .pager { display: flex; gap: var(--uui-size-space-4); align-items: center; flex-wrap: wrap; }
    .heading { justify-content: space-between; }
    h2 { margin: 0; font-size: 1.25rem; }
    p { color: var(--uui-color-text-alt); }
    .filters { padding: var(--uui-size-space-4) 0; }
    label { display: flex; flex-direction: column; gap: 4px; font-weight: 600; }
    select, input { font: inherit; color: var(--uui-color-text); background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); padding: 6px; border-radius: 3px; }
    .mine { flex-direction: row; align-items: center; }
    .scroll { overflow-x: auto; }
    uui-table { min-width: 670px; }
    .muted { color: var(--uui-color-text-alt); font-size: .85em; }
    .pager { justify-content: flex-end; margin-top: var(--uui-size-space-4); }
  `;
}
