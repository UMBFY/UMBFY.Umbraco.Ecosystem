import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { requestDiscussion } from "../services/discussions-api.js";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import { requestTypeLabel, statusLabel } from "../services/property-discussion.model.js";
import "./editorial-task-board.element.js";
import type { DiscussionTarget } from "../services/discussion-inbox.model.js";

interface CatalogItem extends DiscussionTarget {
  preview: string; authorName: string; status: string; createdUtc: string; updatedUtc: string;
}
interface CatalogPage { items: CatalogItem[]; hasMore: boolean }

@customElement("umbfy-collaboration-discussion-catalog")
export class DiscussionCatalogElement extends UmbLitElement {
  @state() private _view = location.hash === "#tasks" ? "tasks" : "discussions";
  @state() private _items: CatalogItem[] = [];
  @state() private _filter = "all";
  @state() private _kind = "all";
  @state() private _skip = 0;
  @state() private _more = false;
  @state() private _loading = false;
  @state() private _loaded = false;
  @state() private _error = "";
  #request?: AbortController;

  override connectedCallback(): void { super.connectedCallback(); void this.#load(); }
  override disconnectedCallback(): void { this.#request?.abort(); super.disconnectedCallback(); }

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
    await this.#load();
  }

  #filter(value: string, kind = false) {
    if (kind) this._kind = value;
    else this._filter = value;
    this._skip = 0;
    void this.#load();
  }

  override render() {
    return html`
      <uui-box headline="Collaboration">
        <uui-button-group role="group" aria-label="Collaboration dashboard view" class="view-switch">
          ${["discussions", "tasks"].map(view => html`<uui-button look=${this._view === view ? "primary" : "outline"}
            label=${view === "tasks" ? "Tasks" : "Discussions"} aria-pressed=${String(this._view === view)} @click=${() => { this._view = view; if (view === "discussions") void this.#load(); }}>
            ${view === "tasks" ? "Tasks" : "Discussions"}</uui-button>`)}
        </uui-button-group>
        ${this._view === "tasks" ? html`<umbfy-editorial-task-board></umbfy-editorial-task-board>` : html`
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
              ${item.property ? html`<div class="caption">${item.property.target.propertyName} · ${requestTypeLabel(item.property.requestType)}${item.property.target.culture ? " · " + item.property.target.culture : ""}</div>${item.property.assigneeName ? html`<div class="caption">Assigned to ${item.property.assigneeName}</div>` : ""}` : ""}</uui-table-cell>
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
      `}</uui-box>`;
  }
  static override styles = css`
    :host { display: block; padding: var(--uui-size-layout-1); }
    .view-switch { margin-bottom:16px; }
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
