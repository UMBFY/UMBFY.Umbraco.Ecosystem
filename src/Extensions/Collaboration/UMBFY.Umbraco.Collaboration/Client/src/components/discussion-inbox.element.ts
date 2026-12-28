import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import { DiscussionApiError, requestDiscussion } from "../services/discussions-api.js";
import { NOTIFICATION_PREFERENCES_MODAL } from "../services/notification-preferences-modal.token.js";

import { discussionLink, inboxEventLabel, INBOX_PATH as PATH, type InboxItem, type InboxPage } from "../services/discussion-inbox.model.js";
import { taskDeadline } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";
import { discussionTargetLabel, discussionScopeLabel, fieldLink, statusLabel } from "../services/property-discussion.model.js";

@customElement("umbfy-collaboration-inbox")
export class DiscussionInboxElement extends UmbLitElement {
  @state() private _items: InboxItem[] = [];
  @state() private _next?: string | null;
  @state() private _unread = false;
  @state() private _unreadCount?: number;
  @state() private _loading = false;
  @state() private _loaded = false;
  @state() private _error = "";
  @state() private _busy = false;
  #request?: AbortController;
  #deadlineClock = new TaskDeadlineClock(this);

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    super.disconnectedCallback();
  }

  async #load(after?: string): Promise<void> {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    if (!after) { this._items = []; this._loaded = false; this._next = undefined; this._unreadCount = undefined; }
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const query = new URLSearchParams({ unreadOnly: String(this._unread) });
      if (after) query.set("after", after);
      const page = await requestDiscussion<InboxPage>(await auth.getOpenApiConfiguration(),
        PATH + "?" + query.toString(), "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      this._items = after ? [...this._items, ...page.items] : page.items;
      this._next = page.next;
      this._loaded = true;
      if (!after) {
        try {
          const count = await requestDiscussion<{ count: number }>(await auth.getOpenApiConfiguration(),
            PATH + "/unread-count", "GET", undefined, request.signal);
          if (!request.signal.aborted) this._unreadCount = count.count;
        } catch { /* Keep the list usable; do not display an unverified count. */ }
      }
    } catch (error) {
      // An expired notification may have been the old page cursor. Start again rather than
      // losing the whole inbox with a stale deep link.
      if (!request.signal.aborted && after && error instanceof DiscussionApiError && error.status === 404) {
        await this.#load();
        return;
      }
      if (!request.signal.aborted) {
        this._items = [];
        this._next = undefined;
        this._error = "Could not load your inbox. Refresh and try again.";
      }
    } finally {
      if (!request.signal.aborted) this._loading = false;
    }
  }

  async #change(item: InboxItem, action: "read" | "unread" | "dismiss"): Promise<void> {
    if (this._busy || !this.isConnected) return;
    this._busy = true;
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      await requestDiscussion<void>(await auth.getOpenApiConfiguration(), PATH + "/" + item.key, "PUT", { action });
      if (this.isConnected) await this.#load();
    } catch {
      if (!this.isConnected) return;
      await this.#load();
      this._error = "Could not update this notification. It may no longer be available.";
    } finally {
      this._busy = false;
    }
  }

  async #preferences(): Promise<void> {
    if (this._busy || !this.isConnected) return;
    this._busy = true;
    try { await umbOpenModal(this, NOTIFICATION_PREFERENCES_MODAL, { data: {} }); }
    catch { /* Closing the preferences sidebar is normal. */ }
    finally { this._busy = false; }
  }

  async #open(item: InboxItem): Promise<void> {
    if (this._busy || !this.isConnected || !discussionLink(item)) return;
    this._busy = true;
    try { await umbOpenModal(this, DISCUSSION_CATALOG_MODAL, { data: item }); }
    catch { /* Closing the sidebar is normal. */ }
    finally {
      this._busy = false;
      if (this.isConnected) await this.#load();
    }
  }

  override render() {
    return html`
      <section aria-label="Personal inbox">
        <div class="actions">
          <uui-button-group role="group" aria-label="Inbox filter">
          <uui-button look=${this._unread ? "outline" : "primary"} label="All notifications" aria-pressed=${String(!this._unread)} ?disabled=${this._busy}
            @click=${() => { this._unread = false; void this.#load(); }}>All</uui-button>
          <uui-button look=${this._unread ? "primary" : "outline"} label="Unread notifications" aria-pressed=${String(this._unread)} ?disabled=${this._busy}
            @click=${() => { this._unread = true; void this.#load(); }}>Unread${this._unreadCount === undefined ? "" : " (" + this._unreadCount + ")"}</uui-button>
          </uui-button-group>
          <uui-button label="Refresh inbox" ?disabled=${this._busy || this._loading}
            @click=${() => void this.#load()}>Refresh</uui-button>
          <uui-button label="Notification preferences" ?disabled=${this._busy}
            @click=${() => void this.#preferences()}><uui-icon name="icon-settings"></uui-icon> Preferences</uui-button>
        </div>
        <div role="status" aria-live="polite">${this._error}</div>
        ${this._loading ? html`<uui-loader></uui-loader>` : ""}
        ${this._loaded && !this._items.length && !this._loading ? html`<p>You're all caught up.</p>` : ""}
        ${this._items.map(item => html`
          <article class="notification" data-task-deadline=${taskDeadline(item.task, this.#deadlineClock.today)?.kind ?? nothing}>
            <div>
              <strong>${inboxEventLabel(item.eventType)}</strong>
              ${!item.read ? html`<uui-tag color="positive">Unread</uui-tag>` : ""}
              ${item.task && item.task.dueDate ? html`
                <p class="notification-task"><strong>${item.task.title}</strong> ${renderTaskDeadline(item.task, this.#deadlineClock.today)}</p>` : ""}
              <p>${item.resourceName} · ${item.resourceKind === "content" ? "Content" : "Media"}${item.property ? " · " + discussionTargetLabel(item.property.target) : ""}</p>
              <p data-discussion-scope>${discussionScopeLabel(item.property?.target, item.resourceCulture)}</p>
              ${item.property ? html`<uui-tag>${statusLabel(item.property.status)}</uui-tag>` : ""}
              <small>${new Date(item.createdUtc).toLocaleString()}</small>
            </div>
            <div class="actions">
              <uui-button look="primary" label=${item.task ? "Open task" : "Open discussion"} ?disabled=${this._busy || !discussionLink(item)}
                @click=${() => void this.#open(item)}>${item.task ? "Open task" : "Open discussion"}</uui-button>
              ${item.property && fieldLink(item.resourceKind, item.resourceKey, item.property.target) ? html`<uui-button label=${item.property.target.blockKey ? "Open block field" : "Open property"} href=${fieldLink(item.resourceKind, item.resourceKey, item.property.target)!}>${item.property.target.blockKey ? "Open block field" : "Open property"}</uui-button>` : ""}
              <uui-button label=${item.read ? "Mark unread" : "Mark read"} ?disabled=${this._busy}
                @click=${() => void this.#change(item, item.read ? "unread" : "read")}>${item.read ? "Mark unread" : "Mark read"}</uui-button>
              <uui-button label="Dismiss notification" ?disabled=${this._busy}
                @click=${() => void this.#change(item, "dismiss")}>Dismiss</uui-button>
            </div>
          </article>
        `)}
        ${this._next ? html`<uui-button label="Load more notifications" ?disabled=${this._loading || this._busy}
          @click=${() => void this.#load(this._next ?? undefined)}>Load more</uui-button>` : ""}
      </section>
    `;
  }

  static override styles = [taskDeadlineStyles, css`
    :host { display: block; }
    .actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    .notification { display: flex; gap: 16px; justify-content: space-between; align-items: center; flex-wrap: wrap;
      border-top: 1px solid var(--uui-color-border); border-inline-start:3px solid transparent; padding: 16px 10px; }
    .notification[data-task-deadline] { background: var(--deadline-tint); border-inline-start-color: var(--deadline-accent); }
    .notification-task { display:flex; flex-wrap:wrap; align-items:center; gap:8px; }
    p { margin: 8px 0; }
    small { color: var(--uui-color-text-alt); }
    uui-tag { margin-left: 8px; }
    .task-deadline uui-tag { margin-left:0; }
  `];
}
export default DiscussionInboxElement;
export { DiscussionInboxElement as element };
