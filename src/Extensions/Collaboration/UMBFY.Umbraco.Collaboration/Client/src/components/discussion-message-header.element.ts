import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbHeaderAppButtonElement } from "@umbraco-cms/backoffice/components";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { requestDiscussion } from "../services/discussions-api.js";
import { INBOX_PATH, groupConversations, newUnreadEvents, inboxEventLabel, type InboxItem, type InboxPage, type InboxConversation, type DiscussionTarget } from "../services/discussion-inbox.model.js";
import { collaborationRealtimeClient } from "../services/collaboration-realtime.client.js";
import { statusLabel } from "../services/property-discussion.model.js";
import "./discussion-conversation.element.js";
import type { DiscussionConversationElement } from "./discussion-conversation.element.js";

const POPOVER = "umbfy-discussion-messages";

@customElement("umbfy-discussion-messages-header")
export class DiscussionMessageHeaderElement extends UmbHeaderAppButtonElement {
  @state() private _items: InboxItem[] = [];
  @state() private _count?: number;
  @state() private _selected?: DiscussionTarget;
  @state() private _requests: DiscussionTarget[] = [];
  @state() private _requestsOnly = false;
  @state() private _requestMore = false;
  @state() private _unreadOnly = false;
  @state() private _loading = false;
  @state() private _error = "";
  #previous?: InboxItem[];
  #request?: AbortController;
  #unsubs: Array<() => void> = [];
  #timer?: number;
  #peek?: () => void;
  #refreshAgain = false;

  constructor() {
    super();
    this.consumeContext(UMB_NOTIFICATION_CONTEXT, notifications => {
      this.#peek = notifications ? () => notifications.peek("default", {
        data: { headline: "New collaboration message", message: "Open Collaboration messages in the header to read and reply." },
      }) : undefined;
    });
  }

  override connectedCallback(): void {
    super.connectedCallback();
    this.#unsubs.push(collaborationRealtimeClient.onDiscussionInboxChanged(() => void this.#load(true)));
    this.#unsubs.push(collaborationRealtimeClient.onStateChange(state => { if (state === "Connected") void this.#load(true); }));
    document.addEventListener("visibilitychange", this.#onVisibility);
    this.#timer = window.setInterval(() => {
      if (!document.hidden) void this.#load(true);
    }, 30_000);
    void this.#load(false);
  }

  override disconnectedCallback(): void {
    this.#request?.abort();
    this.#unsubs.forEach(unsubscribe => unsubscribe());
    this.#unsubs = [];
    window.clearInterval(this.#timer);
    document.removeEventListener("visibilitychange", this.#onVisibility);
    this.#previous = undefined;
    this._items = [];
    this._requests = [];
    this._selected = undefined;
    super.disconnectedCallback();
  }
  #onVisibility = (): void => { if (!document.hidden) void this.#load(true); };

  async #api<T>(path: string, method: "GET" | "PUT" = "GET", body?: unknown, signal?: AbortSignal): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Not authenticated");
    return requestDiscussion<T>(await auth.getOpenApiConfiguration(), path, method, body, signal);
  }

  async #load(notify: boolean): Promise<void> {
    if (!this.isConnected) return;
    if (this._loading) { this.#refreshAgain = true; return; }
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    try {
      const page = await this.#api<InboxPage>(INBOX_PATH + "?take=50", "GET", undefined, request.signal);
      const count = await this.#api<{ count: number }>(INBOX_PATH + "/unread-count", "GET", undefined, request.signal);
      if (request.signal.aborted) return;
      const incoming = newUnreadEvents(this.#previous, page.items);
      this.#previous = page.items;
      this._items = page.items;
      this._count = count.count;
      if (this._requestsOnly) {
        const requests = await this.#api<{ items: DiscussionTarget[]; hasMore: boolean }>(
          "umbfy/collaboration/discussion-catalog?mine=true&status=open&take=25", "GET", undefined, request.signal);
        if (request.signal.aborted) return;
        this._requests = requests.items;
        this._requestMore = requests.hasMore;
      }
      this._error = "";
      if (notify && incoming.length && !document.hidden) this.#peek?.();
      // An invalidation or focus refresh rechecks the open discussion before rendering old text.
      if (this._selected) {
        await this.shadowRoot?.querySelector<DiscussionConversationElement>("umbfy-discussion-conversation")?.refresh();
      }
    } catch {
      if (!request.signal.aborted) {
        this._items = [];
        this._requests = [];
        this._requestMore = false;
        this._count = undefined;
        this._selected = undefined;
        this._error = "Messages unavailable. Try refreshing.";
      }
    } finally {
      if (!request.signal.aborted) {
        this._loading = false;
        if (this.#refreshAgain) { this.#refreshAgain = false; void this.#load(true); }
      }
    }
  }

  async #openConversation(group: InboxConversation): Promise<void> {
    this._selected = group.latest;
    try {
      for (const item of group.notifications.filter(item => !item.read))
        await this.#api(INBOX_PATH + "/" + item.key, "PUT", { action: "read" });
      await this.#load(false);
    } catch { await this.#load(false); }
  }

  #close(): void {
    const container = this.shadowRoot?.getElementById(POPOVER);
    if (container?.matches(":popover-open")) container.hidePopover();
  }

  override render() {
    const groups = groupConversations(this._items).filter(group => !this._unreadOnly || group.unread > 0);
    return html`
      <uui-button compact look="primary" class="message-trigger" popovertarget=${POPOVER}
        label=${"Collaboration messages" + (this._count ? " (" + this._count + " unread)" : "")}
        @click=${() => { void this.#load(false); }}>
        <span class="trigger"><uui-icon name="icon-chat"></uui-icon>
          ${this._count ? html`<uui-badge color="danger">${this._count > 99 ? "99+" : this._count}</uui-badge>` : nothing}</span>
      </uui-button>
      <uui-popover-container id=${POPOVER} placement="bottom-end" margin="8">
        <umb-popover-layout>
          <section class="panel" role="dialog" aria-label="Collaboration messages">
            <header class="panel-header"><div class="heading">
              ${this._selected ? html`<uui-button compact label="Back to messages" @click=${() => { this._selected = undefined; }}><uui-icon name="icon-arrow-left"></uui-icon></uui-button>` : nothing}
              <strong>${this._selected ? "Discussion" : "Collaboration messages"}</strong></div>
              <uui-button compact label="Close messages" @click=${() => this.#close()}>Close</uui-button>
            </header>
            ${this._selected ? html`<umbfy-discussion-conversation .target=${this._selected}
              @discussion-updated=${() => void this.#load(false)}></umbfy-discussion-conversation>` : html`
              <div class="action-bar">
                <uui-button compact look=${this._unreadOnly || this._requestsOnly ? "secondary" : "primary"} label="All messages" @click=${() => { this._unreadOnly = false; this._requestsOnly = false; }}>All</uui-button>
                <uui-button compact look=${this._unreadOnly && !this._requestsOnly ? "primary" : "secondary"} label="Unread messages" @click=${() => { this._unreadOnly = true; this._requestsOnly = false; }}>Unread${this._count ? " (" + this._count + ")" : ""}</uui-button>
                <uui-button compact look=${this._requestsOnly ? "primary" : "secondary"} label="Pending field requests" @click=${() => {
                  this._requestsOnly = true; this._unreadOnly = false; void this.#load(false);
                }}>Requests</uui-button>
                <uui-button compact label="Refresh messages" ?disabled=${this._loading} @click=${() => void this.#load(false)}><uui-icon name="icon-refresh"></uui-icon></uui-button>
              </div>
              <div role="status">${this._error}</div>
              ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
              <div class="rows">
                ${this._requestsOnly ? html`
                  ${this._requests.map(item => html`<button type="button" class="message-row" @click=${() => { this._selected = item; }}>
                    <span class="avatar"><uui-icon name="icon-chat"></uui-icon></span>
                    <span class="row-copy"><strong>${item.resourceName}</strong><span>${item.property?.target.propertyName}</span>
                    <small>${item.property?.isAssignee ? "Assigned to you" : "Requested by you"}</small></span>
                    <uui-tag color="warning">${statusLabel(item.property?.status ?? "open")}</uui-tag>
                  </button>`)}
                  ${!this._requests.length && !this._loading && !this._error ? html`<div class="empty"><strong>No pending field requests</strong></div>` : nothing}
                  ${this._requestMore ? html`<small>More requests are available in Discussions.</small>` : nothing}
                ` : html`
                ${groups.map(group => html`<button type="button" class="message-row" @click=${() => void this.#openConversation(group)}>
                  <span class="avatar"><uui-icon name=${group.latest.resourceKind === "media" ? "icon-picture" : "icon-document"}></uui-icon></span>
                  <span class="row-copy"><strong>${group.latest.resourceName}</strong>
                    <span>${inboxEventLabel(group.latest.eventType)}${group.latest.property ? " · " + group.latest.property.target.propertyName : ""}</span>
                    <small>${new Date(group.latest.createdUtc).toLocaleString()}${group.latest.property ? " · " + statusLabel(group.latest.property.status) : ""}</small></span>
                  ${group.unread ? html`<span class="row-unread" aria-label=${group.unread + " unread messages"}>${group.unread}</span>` : nothing}
                </button>`)}
                ${!groups.length && !this._loading && !this._error ? html`<div class="empty"><uui-icon name="icon-chat"></uui-icon><strong>You're all caught up.</strong><span>Discussion mentions and replies appear here.</span></div>` : nothing}
                `}
              </div>
              <div class="footer"><uui-button look="secondary" label="Open full collaboration inbox"
                href=${"/umbraco/section/" + (location.pathname.includes("/section/media") ? "media" : "content") + "/dashboard/collaboration-inbox"}>Open full inbox</uui-button></div>
            `}
          </section>
        </umb-popover-layout>
      </uui-popover-container>`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host { display: inline-flex; align-items: center; }
      .message-trigger { font-size: 19px; --uui-button-background-color: var(--umb-header-app-button-background-color, transparent);
        --uui-button-background-color-hover: var(--umb-header-app-button-background-color-hover, var(--uui-color-emphasis)); }
      .trigger { display: inline-flex; align-items: center; position: relative; }
      .trigger uui-badge { position: absolute; left: 65%; bottom: 55%; }
      .panel { display: grid; gap: 12px; width: min(420px, calc(100vw - 46px)); padding: 12px; box-sizing: border-box; color: var(--uui-color-text); }
      .panel-header, .heading, .action-bar { display: flex; align-items: center; gap: 6px; }
      .panel-header { justify-content: space-between; border-bottom: 1px solid var(--uui-color-border); padding-bottom: 9px; }
      .panel-header strong { font-size: 1.02rem; }
      .rows { display: grid; gap: 3px; max-height: 48vh; overflow: auto; }
      .message-row { border: 0; background: var(--uui-color-surface); color: var(--uui-color-text); border-radius: 8px;
        padding: 10px; display: flex; align-items: center; gap: 10px; text-align: left; cursor: pointer; }
      .message-row:hover, .message-row:focus-visible { background: var(--uui-color-surface-alt); }
      .avatar { background: var(--uui-color-surface-alt); border-radius: 50%; width: 38px; height: 38px; display: grid; place-items: center; flex: 0 0 auto; }
      .row-unread { flex: 0 0 auto; min-width: 20px; height: 20px; border-radius: 10px; padding: 0 5px; display: grid; place-items: center; box-sizing: border-box; color: var(--uui-color-danger-contrast); background: var(--uui-color-danger); font-size: .75rem; font-weight: 600; }
      .row-copy { display: grid; flex: 1; min-width: 0; gap: 3px; }
      .row-copy strong { text-overflow: ellipsis; white-space: nowrap; overflow: hidden; }
      small, .row-copy span, .empty span { color: var(--uui-color-text-alt); font-size: .82rem; }
      .empty { display: grid; justify-items: center; text-align: center; gap: 6px; padding: 30px 6px; }
      .empty uui-icon { font-size: 32px; margin-bottom: 4px; }
      .footer { display: flex; justify-content: center; border-top: 1px solid var(--uui-color-border); padding-top: 10px; }
    `];
}
export default DiscussionMessageHeaderElement;
export { DiscussionMessageHeaderElement as element };
