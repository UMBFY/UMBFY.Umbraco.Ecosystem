import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion } from "../services/discussions-api.js";

interface InboxItem {
  key: string;
  resourceKind: "content" | "media";
  resourceKey: string;
  resourceName: string;
  threadKey: string;
  eventType: "mention" | "reply";
  createdUtc: string;
  read: boolean;
}
interface InboxPage { items: InboxItem[]; next?: string | null }
const PATH = "umbfy/collaboration/inbox";
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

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
    } catch {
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
    if (this._busy) return;
    this._busy = true;
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      await requestDiscussion<void>(await auth.getOpenApiConfiguration(), PATH + "/" + item.key, "PUT", { action });
      await this.#load();
    } catch {
      await this.#load();
      this._error = "Could not update this notification. It may no longer be available.";
    } finally {
      this._busy = false;
    }
  }

  #link(item: InboxItem): string | undefined {
    if (!GUID.test(item.resourceKey) || !GUID.test(item.threadKey)) return undefined;
    const base = item.resourceKind === "content"
      ? "/umbraco/section/content/workspace/document/edit/" + item.resourceKey + "/invariant"
      : "/umbraco/section/media/workspace/media/edit/" + item.resourceKey + "/invariant";
    return base + "/view/collaboration-discussions#discussion=" + item.threadKey;
  }

  override render() {
    return html`
      <uui-box headline="Collaboration inbox">
        <p>Replies to your discussions and mentions appear here. Only you can see your notifications.</p>
        <div class="actions">
          <uui-button look=${this._unread ? "secondary" : "primary"} label="All notifications" ?disabled=${this._busy}
            @click=${() => { this._unread = false; void this.#load(); }}>All</uui-button>
          <uui-button look=${this._unread ? "primary" : "secondary"} label="Unread notifications" ?disabled=${this._busy}
            @click=${() => { this._unread = true; void this.#load(); }}>Unread${this._unreadCount === undefined ? "" : " (" + this._unreadCount + ")"}</uui-button>
          <uui-button label="Refresh inbox" ?disabled=${this._busy || this._loading}
            @click=${() => void this.#load()}>Refresh</uui-button>
        </div>
        <div role="status" aria-live="polite">${this._error}</div>
        ${this._loading ? html`<uui-loader></uui-loader>` : ""}
        ${this._loaded && !this._items.length && !this._loading ? html`<p>You're all caught up.</p>` : ""}
        ${this._items.map(item => html`
          <article class="notification">
            <div>
              <strong>${item.eventType === "mention" ? "You were mentioned" : "New reply to your discussion"}</strong>
              ${!item.read ? html`<uui-tag color="positive">Unread</uui-tag>` : ""}
              <p>${item.resourceName} · ${item.resourceKind === "content" ? "Content" : "Media"}</p>
              <small>${new Date(item.createdUtc).toLocaleString()}</small>
            </div>
            <div class="actions">
              <uui-button look="primary" label="Open discussion" href=${this.#link(item) ?? ""} ?disabled=${!this.#link(item)}>Open discussion</uui-button>
              <uui-button label=${item.read ? "Mark unread" : "Mark read"} ?disabled=${this._busy}
                @click=${() => void this.#change(item, item.read ? "unread" : "read")}>${item.read ? "Mark unread" : "Mark read"}</uui-button>
              <uui-button label="Dismiss notification" ?disabled=${this._busy}
                @click=${() => void this.#change(item, "dismiss")}>Dismiss</uui-button>
            </div>
          </article>
        `)}
        ${this._next ? html`<uui-button label="Load more notifications" ?disabled=${this._loading || this._busy}
          @click=${() => void this.#load(this._next ?? undefined)}>Load more</uui-button>` : ""}
      </uui-box>
    `;
  }

  static override styles = css`
    :host { display: block; padding: var(--uui-size-layout-1); max-width: 1100px; }
    .actions { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    .notification { display: flex; gap: 16px; justify-content: space-between; align-items: center; flex-wrap: wrap;
      border-top: 1px solid var(--uui-color-border); padding: 16px 0; }
    p { margin: 8px 0; }
    small { color: var(--uui-color-text-alt); }
    uui-tag { margin-left: 8px; }
  `;
}
export default DiscussionInboxElement;
export { DiscussionInboxElement as element };
