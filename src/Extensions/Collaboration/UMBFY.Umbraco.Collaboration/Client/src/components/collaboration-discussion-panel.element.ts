import { dashboardLink } from "../services/collaboration-dashboard.model.js";
import { css, html, nothing, customElement, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { requestDiscussion } from "../services/discussions-api.js";
import { INBOX_PATH, groupConversations, newUnreadEvents, inboxEventLabel, type InboxItem, type InboxPage, type InboxConversation, type DiscussionTarget } from "../services/discussion-inbox.model.js";
import { collaborationRealtimeClient } from "../services/collaboration-realtime.client.js";
import { taskDeadline } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";
import { discussionScopeLabel, statusLabel } from "../services/property-discussion.model.js";
import "./discussion-conversation.element.js";
import type { DiscussionConversationElement } from "./discussion-conversation.element.js";

import type { CollaborationHeaderTab } from "../services/collaboration-header.model.js";

@customElement("umbfy-collaboration-discussion-panel")
export class CollaborationDiscussionPanelElement extends UmbLitElement {
  @property({ attribute: false }) tab: CollaborationHeaderTab = "messages";
  @state() private _items: InboxItem[] = [];
  @state() private _count?: number;
  @state() private _selected?: DiscussionTarget;
  @state() private _requests: DiscussionTarget[] = [];
  @state() private _requestMore = false;
  @state() private _unreadOnly = false;
  @state() private _loading = false;
  @state() private _error = "";
  @state() private _requestError = "";
  #previous?: InboxItem[];
  #deadlineClock = new TaskDeadlineClock(this);
  #request?: AbortController;
  #unsubs: Array<() => void> = [];
  #timer?: number;
  #peek?: (incoming: InboxItem[]) => void;
  #refreshAgain = false;

  constructor() {
    super();
    this.consumeContext(UMB_NOTIFICATION_CONTEXT, notifications => {
      this.#peek = notifications ? incoming => {
        const reminders = incoming.filter(item => item.eventType === "task-due" || item.eventType === "task-overdue");
        notifications.peek("default", {
          data: reminders.length
            ? { headline: reminders.length === 1 ? inboxEventLabel(reminders[0].eventType) : "Task deadline reminders",
                message: "Open Collaboration in the header to review your assigned tasks." }
            : { headline: "New collaboration message", message: "Open Collaboration in the header to read and reply." },
        });
      } : undefined;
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
    this.#refreshAgain = false;
    this._loading = false;
    this._count = undefined;
    this._items = [];
    this._requests = [];
    this._selected = undefined;
    super.disconnectedCallback();
  }
  protected override willUpdate(changed: PropertyValues): void {
    if (changed.has("tab")) {
      this.showList();
      if (this.tab === "changes") {
        this._requests = [];
        this._requestMore = false;
        this._requestError = "";
      }
      if (this.tab !== "team" && changed.get("tab") !== undefined) void this.refresh();
    }
  }

  protected override updated(changed: PropertyValues): void {
    if (changed.has("_count")) {
      this.dispatchEvent(new CustomEvent("collaboration-unread-count", {
        detail: this._count, bubbles: true, composed: true,
      }));
    }
  }

  showList(): void { this._selected = undefined; }

  refresh(): Promise<void> { return this.#load(false); }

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
      // An unavailable request catalog must not hide working messages, and vice versa.
      try {
        const page = await this.#api<InboxPage>(INBOX_PATH + "?take=50", "GET", undefined, request.signal);
        const count = await this.#api<{ count: number }>(INBOX_PATH + "/unread-count", "GET", undefined, request.signal);
        if (request.signal.aborted) return;
        const incoming = newUnreadEvents(this.#previous, page.items);
        this.#previous = page.items;
        this._items = page.items;
        this._count = count.count;
        this._error = "";
        if (notify && incoming.length && !document.hidden) this.#peek?.(incoming);
      } catch {
        if (request.signal.aborted) return;
        this._items = [];
        this._count = undefined;
        if (this.tab === "messages") this._selected = undefined;
        this._error = "Messages unavailable. Try refreshing.";
      }
      if (this.tab === "changes") {
        try {
          const requests = await this.#api<{ items: DiscussionTarget[]; hasMore: boolean }>(
            "umbfy/collaboration/discussion-catalog?mine=true&status=open&take=25", "GET", undefined, request.signal);
          if (request.signal.aborted) return;
          this._requests = requests.items;
          this._requestMore = requests.hasMore;
          this._requestError = "";
        } catch {
          if (request.signal.aborted) return;
          this._requests = [];
          this._requestMore = false;
          if (this.tab === "changes") this._selected = undefined;
          this._requestError = "Change requests unavailable. Try refreshing.";
        }
      }
      // Invalidation rechecks an open discussion instead of leaving old text visible.
      if (this._selected && !request.signal.aborted) {
        await this.shadowRoot?.querySelector<DiscussionConversationElement>("umbfy-discussion-conversation")?.refresh();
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

  override render() {
    const requestsOnly = this.tab === "changes";
    const error = requestsOnly ? this._requestError : this._error;
    const groups = groupConversations(this._items).filter(group => !this._unreadOnly || group.unread > 0);
    const section = location.pathname.includes("/section/media") ? "media" : "content";
    return html`
      <section class="panel">
        ${this._selected ? html`
          <div class="conversation-header">
            <uui-button compact label=${requestsOnly ? "Back to changes" : "Back to messages"} @click=${() => { this._selected = undefined; }}>
              <uui-icon name="icon-arrow-left"></uui-icon></uui-button>
            <strong>Discussion</strong>
          </div>
          <umbfy-discussion-conversation .target=${this._selected}
            @discussion-updated=${() => void this.refresh()}></umbfy-discussion-conversation>
        ` : html`
              <div class="action-bar">
                ${requestsOnly ? html`<strong>Pending tasks and changes</strong>` : html`
                  <uui-button compact look=${this._unreadOnly ? "secondary" : "primary"} label="All messages" @click=${() => { this._unreadOnly = false; }}>All</uui-button>
                  <uui-button compact look=${this._unreadOnly ? "primary" : "secondary"} label="Unread messages" @click=${() => { this._unreadOnly = true; }}>Unread${this._count ? " (" + this._count + ")" : ""}</uui-button>
                `}
                <uui-button class="refresh" compact label=${requestsOnly ? "Refresh changes" : "Refresh messages"} ?disabled=${this._loading} @click=${() => void this.refresh()}><uui-icon name="icon-refresh"></uui-icon></uui-button>
              </div>
              ${error ? html`<div role="status">${error}</div>` : nothing}
              ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
              <div class="rows">
                ${requestsOnly ? html`
                  ${this._requests.map(item => html`<button type="button" class="message-row" data-task-deadline=${taskDeadline(item.task, this.#deadlineClock.today)?.kind ?? nothing} @click=${() => { this._selected = item; }}>
                    <span class="avatar"><uui-icon name="icon-chat"></uui-icon></span>
                    <span class="row-copy"><strong>${item.resourceName}</strong><span>${item.property?.target.propertyName ?? item.task?.title}</span>
                     <small data-discussion-scope>${discussionScopeLabel(item.property?.target, item.resourceCulture)}</small>
                    ${item.task?.dueDate ? renderTaskDeadline(item.task, this.#deadlineClock.today) : nothing}
                    <small>${(item.task?.isAssignee ?? item.property?.isAssignee) ? "Assigned to you" : "Requested by you"}</small></span>
                    <uui-tag color="warning">${statusLabel(item.task?.status ?? item.property?.status ?? "open")}</uui-tag>
                  </button>`)}
                  ${!this._requests.length && !this._loading && !error ? html`<div class="empty"><strong>No pending tasks and changes</strong></div>` : nothing}
                  ${this._requestMore ? html`<small>More requests are available in Collaboration.</small>` : nothing}
                ` : html`
                ${groups.map(group => html`<button type="button" class="message-row" data-task-deadline=${taskDeadline(group.latest.task, this.#deadlineClock.today)?.kind ?? nothing} @click=${() => void this.#openConversation(group)}>
                  <span class="avatar"><uui-icon name=${group.latest.resourceKind === "media" ? "icon-picture" : "icon-document"}></uui-icon></span>
                  <span class="row-copy"><strong>${group.latest.resourceName}</strong>
                    <span>${inboxEventLabel(group.latest.eventType)}${group.latest.property ? " · " + group.latest.property.target.propertyName : group.latest.task ? " · " + group.latest.task.title : ""}</span>
                     <small data-discussion-scope>${discussionScopeLabel(group.latest.property?.target, group.latest.resourceCulture)}</small>
                    ${group.latest.task?.dueDate ? renderTaskDeadline(group.latest.task, this.#deadlineClock.today) : nothing}
                    <small>${new Date(group.latest.createdUtc).toLocaleString()}${group.latest.property ? " · " + statusLabel(group.latest.property.status) : ""}</small></span>
                  ${group.unread ? html`<span class="row-unread" aria-label=${group.unread + " unread messages"}>${group.unread}</span>` : nothing}
                </button>`)}
                ${!groups.length && !this._loading && !error ? html`<div class="empty"><uui-icon name="icon-chat"></uui-icon><strong>You're all caught up.</strong><span>Discussion mentions and replies appear here.</span></div>` : nothing}
                `}
              </div>
              <div class="footer"><uui-button look="secondary" label=${requestsOnly ? "Open collaboration dashboard" : "Open full collaboration inbox"}
                href=${dashboardLink(section, requestsOnly ? "discussions" : "inbox")}>${requestsOnly ? "Collaboration" : "Open full inbox"}</uui-button>
                ${requestsOnly ? html`<uui-button label="Open task dashboard" href=${dashboardLink(section, "tasks")}>Tasks</uui-button>` : ""}</div>
            `}
      </section>`;
  }

  static override styles = [
    UmbTextStyles,
    taskDeadlineStyles,
    css`
      :host { display: block; min-width: 0; }
      :host([hidden]) { display: none; }
      .panel { display: grid; gap: 12px; padding: 12px; box-sizing: border-box; color: var(--uui-color-text); }
      .conversation-header, .action-bar { display: flex; align-items: center; gap: 6px; }
      .conversation-header { padding-bottom: 6px; }
      .action-bar .refresh { margin-inline-start: auto; }
      .action-bar strong { font-size: var(--uui-type-small-size); }
      .rows { display: grid; gap: 3px; max-height: 48vh; overflow: auto; }
      .message-row { border: 0; border-inline-start:3px solid transparent; background: var(--uui-color-surface); color: var(--uui-color-text); border-radius: 8px; font: inherit;
        padding: 10px; display: flex; align-items: center; gap: 10px; text-align: left; cursor: pointer; }
      .message-row[data-task-deadline] { background: var(--deadline-tint); border-inline-start-color:var(--deadline-accent); }
      .message-row:hover, .message-row:focus-visible { background: var(--uui-color-surface-alt); }
      .avatar { background: var(--uui-color-surface-alt); border-radius: 50%; width: 38px; height: 38px; display: grid; place-items: center; flex: 0 0 auto; }
      .row-unread { flex: 0 0 auto; min-width: 20px; height: 20px; border-radius: 10px; padding: 0 5px; display: grid; place-items: center; box-sizing: border-box; color: var(--uui-color-danger-contrast); background: var(--uui-color-danger); font-size: .75rem; font-weight: 600; }
      .row-copy { display: grid; flex: 1; min-width: 0; gap: 3px; }
      .row-copy strong { text-overflow: ellipsis; white-space: nowrap; overflow: hidden; }
      small, .row-copy span, .empty span { color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
      .empty { display: grid; justify-items: center; text-align: center; gap: 6px; padding: 30px 6px; }
      .empty uui-icon { font-size: 32px; margin-bottom: 4px; }
      .footer { display: flex; justify-content: center; border-top: 1px solid var(--uui-color-border); padding-top: 10px; }
    `];
}
declare global {
  interface HTMLElementTagNameMap {
    "umbfy-collaboration-discussion-panel": CollaborationDiscussionPanelElement;
  }
}
