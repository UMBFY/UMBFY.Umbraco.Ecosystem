import { css, html, nothing, customElement, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion, resourcePath, type DiscussionThread, type DiscussionReply, type DiscussionPage } from "../services/discussions-api.js";
import { discussionTargetLabel, actionLabel, discussionScopeLabel, fieldLink, requestTypeLabel, statusLabel } from "../services/property-discussion.model.js";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { EDITORIAL_TASK_MODAL } from "../services/editorial-task-modal.token.js";
import { collaborationRealtimeClient } from "../services/collaboration-realtime.client.js";
import { taskStatus, taskPriority, taskDeadline } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";
import { discussionLink, type DiscussionTarget } from "../services/discussion-inbox.model.js";
import "./discussion-mention-picker.element.js";
import type { DiscussionMention } from "./discussion-mention-picker.element.js";

@customElement("umbfy-discussion-conversation")
export class DiscussionConversationElement extends UmbLitElement {
  @property({ attribute: false }) target?: DiscussionTarget;
  @state() private _thread?: DiscussionThread;
  @state() private _replies: DiscussionReply[] = [];
  @state() private _skip = 0;
  @state() private _body = "";
  @state() private _mentions: DiscussionMention[] = [];
  @state() private _busy = false;
  @state() private _loading = false;
  @state() private _error = "";
  @state() private _edit?: { path: string; version: number; body: string };
  @state() private _remove?: { path: string; version: number };
  #request?: AbortController;
  #deadlineClock = new TaskDeadlineClock(this);
  #generation = 0;
  #unsubs: Array<() => void> = [];
  #timer?: number;

  override connectedCallback(): void {
    super.connectedCallback();
    this.#unsubs.push(collaborationRealtimeClient.onDiscussionInboxChanged(this.#refreshVisible));
    this.#unsubs.push(collaborationRealtimeClient.onStateChange(state => { if (state === "Connected") this.#refreshVisible(); }));
    document.addEventListener("visibilitychange", this.#refreshVisible);
    this.#timer = window.setInterval(this.#refreshVisible, 30_000);
  }

  // The sidebar can stay open while access, assignment or conversation changes elsewhere.
  #refreshVisible = (): void => {
    if (this.isConnected && !document.hidden && !this._busy && !this._loading) void this.refresh();
  };

  protected override willUpdate(changed: PropertyValues): void {
    if (changed.has("target")) {
      ++this.#generation;
      this.#request?.abort();
      this._thread = undefined;
      this._replies = [];
      this._body = "";
      this._mentions = [];
      this._busy = false;
      this._edit = undefined;
      this._remove = undefined;
      void this.refresh();
    }
  }

  override disconnectedCallback(): void {
    ++this.#generation;
    this.#request?.abort();
    this.#unsubs.forEach(unsubscribe => unsubscribe());
    this.#unsubs = [];
    window.clearInterval(this.#timer);
    document.removeEventListener("visibilitychange", this.#refreshVisible);
    this._loading = false;
    super.disconnectedCallback();
  }

  get #path(): string | undefined {
    return this.target ? resourcePath(this.target.resourceKind, this.target.resourceKey) + "/" + this.target.threadKey : undefined;
  }

  async #api<T>(path: string, method: "GET" | "POST" | "PUT" | "DELETE" = "GET", body?: unknown, signal?: AbortSignal): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Not authenticated");
    return requestDiscussion<T>(await auth.getOpenApiConfiguration(), path, method, body, signal);
  }

  async refresh(earlier = false): Promise<void> {
    const path = this.#path;
    if (!path) return;
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._loading = true;
    this._error = "";
    try {
      const thread = await this.#api<DiscussionThread>(path, "GET", undefined, request.signal);
      let skip = earlier ? Math.max(0, this._skip - 25) : 0;
      let page = await this.#api<DiscussionPage<DiscussionReply>>(
        path + "/replies?skip=" + skip + "&take=" + (earlier ? this._skip - skip : 25), "GET", undefined, request.signal);
      if (!earlier && page.total > 25) {
        skip = page.total - 25;
        page = await this.#api<DiscussionPage<DiscussionReply>>(path + "/replies?skip=" + skip + "&take=25", "GET", undefined, request.signal);
      }
      if (request.signal.aborted) return;
      this._thread = thread;
      this._skip = skip;
      this._replies = earlier ? [...page.items, ...this._replies] : page.items;
    } catch {
      if (!request.signal.aborted) {
        // Fail closed after permission loss; do not leave stale body text on screen.
        this._thread = undefined;
        this._replies = [];
        this._error = "This discussion is unavailable or could not be loaded.";
      }
    } finally {
      if (!request.signal.aborted) this._loading = false;
    }
  }

  get #postedBody(): string {
    return this._body + this._mentions.map(item => " @" + item.displayName).join("");
  }

  async #send(): Promise<void> {
    const path = this.#path;
    if (!path || this._busy || !this._body.trim() || this.#postedBody.length > 4000) return;
    const generation = this.#generation;
    this._busy = true;
    this._error = "";
    try {
      await this.#api(path + "/replies", "POST", { body: this.#postedBody,
        mentionedUserKeys: this._mentions.map(item => item.key) });
      if (generation !== this.#generation) return;
      this._body = "";
      this._mentions = [];
      await this.refresh();
      this.dispatchEvent(new CustomEvent("discussion-updated", { bubbles: true, composed: true }));
    } catch {
      if (generation === this.#generation) {
        await this.refresh();
        this._error = "Could not send the reply. The discussion or editor access may have changed.";
      }
    } finally {
      if (generation === this.#generation) this._busy = false;
    }
  }

  async #resolve(): Promise<void> {
    const path = this.#path;
    const thread = this._thread;
    if (!path || !thread || this._busy || !thread.isAuthor || thread.deleted) return;
    const generation = this.#generation;
    this._busy = true;
    try {
      await this.#api(path + "/resolution", "PUT", { version: thread.version, resolved: !thread.resolved });
      if (generation !== this.#generation) return;
      await this.refresh();
      this.dispatchEvent(new CustomEvent("discussion-updated", { bubbles: true, composed: true }));
    } catch {
      if (generation === this.#generation) {
        await this.refresh();
        this._error = "Could not change the discussion status. Refresh and try again.";
      }
    } finally {
      if (generation === this.#generation) this._busy = false;
    }
  }

  async #transition(status: string): Promise<void> {
    const path = this.#path;
    const thread = this._thread;
    if (!path || !thread || this._busy || !(thread.task?.availableActions ?? thread.property?.availableActions)?.includes(status)) return;
    const generation = this.#generation;
    this._busy = true;
    try {
      await this.#api(path + "/request-status", "PUT", { version: thread.version, status });
      if (generation !== this.#generation) return;
      await this.refresh();
      this.dispatchEvent(new CustomEvent("discussion-updated", { bubbles: true, composed: true }));
    } catch {
      if (generation === this.#generation) { await this.refresh(); this._error = "The request changed or this action is not allowed."; }
    } finally { if (generation === this.#generation) this._busy = false; }
  }

  async #editTask(): Promise<void> {
    const thread = this._thread, target = this.target;
    if (!thread?.task?.canEdit || !target || this._busy) return;
    const generation = this.#generation;
    try {
      await umbOpenModal(this, EDITORIAL_TASK_MODAL, { data: {
        resource: { kind: target.resourceKind, key: target.resourceKey, name: target.resourceName || undefined },
        task: thread.task, version: thread.version, threadKey: thread.threadKey,
        existingScope: discussionScopeLabel(thread.property?.target, thread.resourceCulture),
      } });
      if (generation !== this.#generation) return;
      await this.refresh();
      this.dispatchEvent(new CustomEvent("discussion-updated", { bubbles: true, composed: true }));
    } catch { /* Closing the native task editor is normal. */ }
  }

  #navigate = (): void => {
    this.dispatchEvent(new CustomEvent("discussion-navigate", { bubbles: true, composed: true }));
  };

  async #changeComment(path: string, version: number, body?: string): Promise<void> {
    if (this._busy || (body !== undefined && (!body.trim() || body.length > 4000))) return;
    const generation = this.#generation;
    this._busy = true;
    this._error = "";
    try {
      if (body === undefined) await this.#api(path + "?version=" + version, "DELETE");
      else await this.#api(path, "PUT", { version, body });
      if (generation !== this.#generation) return;
      this._edit = undefined;
      this._remove = undefined;
      await this.refresh();
      this.dispatchEvent(new CustomEvent("discussion-updated", { bubbles: true, composed: true }));
    } catch {
      if (generation === this.#generation) {
        await this.refresh();
        this._error = "The comment changed or the action is no longer allowed. Refresh and try again.";
        this._edit = undefined;
        this._remove = undefined;
      }
    } finally { if (generation === this.#generation) this._busy = false; }
  }

  #authorActions(item: DiscussionThread | DiscussionReply) {
    const root = this.#path;
    if (!root || !item.isAuthor || item.deleted || !this._thread || ("replyKey" in item && item.activityType && item.activityType !== "reply")) return nothing;
    const path = "replyKey" in item ? root + "/replies/" + item.replyKey : root;
    return html`<div class="actions">
      ${!this._thread.resolved && !this._thread.deleted ? html`<uui-button label="Edit comment" ?disabled=${this._busy}
        @click=${() => { this._edit = { path, version: item.version, body: item.body }; this._remove = undefined; }}>Edit</uui-button>` : nothing}
      <uui-button label="Remove comment" ?disabled=${this._busy}
        @click=${() => { this._remove = { path, version: item.version }; this._edit = undefined; }}>Remove</uui-button>
    </div>
    ${this._edit?.path === path ? html`<uui-textarea label="Edit comment" maxlength="4000" .value=${this._edit.body}
      @input=${(event: Event) => { if (this._edit) this._edit = { ...this._edit, body: (event.target as HTMLInputElement).value }; }}></uui-textarea>
      <div class="actions"><uui-button look="primary" label="Save comment" ?disabled=${this._busy || !this._edit.body.trim() || this._edit.body.length > 4000}
        @click=${() => { const edit = this._edit; if (edit) void this.#changeComment(edit.path, edit.version, edit.body); }}>Save</uui-button>
        <uui-button label="Cancel edit" ?disabled=${this._busy} @click=${() => { this._edit = undefined; }}>Cancel</uui-button></div>` : nothing}
    ${this._remove?.path === path ? html`<div role="group" aria-label="Confirm removal"><p>Remove this comment? Replies and the discussion history are retained.</p>
      <uui-button look="primary" color="danger" label="Confirm removal" ?disabled=${this._busy}
        @click=${() => { const remove = this._remove; if (remove) void this.#changeComment(remove.path, remove.version); }}>Remove</uui-button>
      <uui-button label="Cancel removal" ?disabled=${this._busy} @click=${() => { this._remove = undefined; }}>Cancel</uui-button></div>` : nothing}`;
  }

  #message(item: DiscussionThread | DiscussionReply, type: string) {
    return html`<article class="entry ${item.isAuthor ? "own" : ""}">
      <div class="meta"><strong>${item.authorName}</strong><span>${type}</span></div>
      <p class="bubble">${item.deleted ? "This message was removed." : item.body}</p>
      <div class="meta"><time datetime=${item.createdUtc}>${new Date(item.createdUtc).toLocaleString()}</time>
        ${item.deleted ? html`<uui-tag>Removed</uui-tag>` : item.updatedUtc !== item.createdUtc && "replyKey" in item ? html`<span>Edited</span>` : nothing}</div>
      ${this.#authorActions(item)}
    </article>`;
  }

  override render() {
    const thread = this._thread;
    if (!this.target) return nothing;
    const property = thread?.property;
    const task = thread?.task;
    const field = property?.target;
    const fieldHref = field ? fieldLink(this.target.resourceKind, this.target.resourceKey, field) : undefined;
    return html`
      <section class="conversation" aria-label="Discussion activity">
        <div class="top">
          <div><strong>${thread && this.target.resourceName ? this.target.resourceName : "Discussion activity"}</strong>
            <p class="caption">${field ? discussionTargetLabel(field) + " · " + requestTypeLabel(property!.requestType) : (this.target.resourceKind === "content" ? "Content" : "Media") + (task ? " task" : " discussion")}</p>
            ${thread ? html`<p class="caption" data-discussion-scope>${discussionScopeLabel(field, thread?.resourceCulture)}${property?.assigneeName ? " · Assigned to " + property.assigneeName : ""}</p>
              ${field?.orphaned ? html`<uui-tag color="warning">${field.blockKey ? "Original block unavailable" : "Original field unavailable"}</uui-tag>` : nothing}` : nothing}</div>
          <div class="actions">
            ${thread ? html`<uui-tag color=${thread.deleted ? "default" : thread.resolved ? "positive" : "warning"}>
              ${statusLabel(thread.deleted ? "removed" : task?.status ?? (thread.resolved ? "resolved" : property?.status ?? "open"))}</uui-tag>` : nothing}
            <uui-button compact label="Refresh conversation" @click=${() => void this.refresh()}><uui-icon name="icon-refresh"></uui-icon></uui-button>
          </div>
        </div>
        <div role="status" aria-live="polite">${this._error}</div>
        ${this._loading ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
        ${thread ? html`
          ${task ? html`<div>${task.title !== thread.body ? html`<strong>${task.title}</strong>` : nothing}<p class="caption">${taskStatus(task.status)} · ${taskPriority(task.priority)} priority · Assigned to ${task.assigneeName}</p>
          ${task.dueDate ? html`<p class="task-due-detail caption" data-task-deadline=${taskDeadline(task, this.#deadlineClock.today)?.kind ?? nothing}>Due ${renderTaskDeadline(task, this.#deadlineClock.today)}</p>` : nothing}
          ${task.canEdit ? html`<uui-button label="Edit task details" ?disabled=${this._busy}
            @click=${() => void this.#editTask()}>Edit task details</uui-button>` : nothing}</div>` : nothing}
          <div class="timeline">
            ${this.#message(thread, property ? requestTypeLabel(property.requestType) : "Discussion started")}
            ${this._skip > 0 ? html`<uui-button label="Earlier replies" ?disabled=${this._loading} @click=${() => void this.refresh(true)}>Earlier replies</uui-button>` : nothing}
            ${!this._replies.length && !this._loading ? html`<p class="caption">No replies yet.</p>` : nothing}
            ${this._replies.map(reply => this.#message(reply, reply.activityType === "request-status" ? "Status change" : reply.activityType === "task-update" ? "Task update" : "Reply"))}
          </div>
          <div class="actions footer">
            ${fieldHref ? html`<uui-button look="secondary" label=${field?.blockKey ? "Open block field" : "Open property"} href=${fieldHref} @click=${this.#navigate}><uui-icon name="icon-edit"></uui-icon> ${field?.blockKey ? "Open block field" : "Open property"}</uui-button>` : nothing}
            ${!this.target.workspace && discussionLink({ ...this.target, property, resourceCulture: thread.resourceCulture }) ? html`<uui-button label="Open full discussion" href=${discussionLink({ ...this.target, property, resourceCulture: thread.resourceCulture })!} @click=${this.#navigate}>Open workspace</uui-button>` : nothing}
            ${(task?.availableActions ?? property?.availableActions)?.map(action => html`<uui-button look="secondary" label=${actionLabel(action)} ?disabled=${this._busy}
              @click=${() => void this.#transition(action)}>${action === "in-progress" && (task?.status ?? property?.status) === "awaiting-review" ? "Request further changes" : actionLabel(action)}</uui-button>`)}
            ${thread.isAuthor && !thread.deleted && !task && property?.requestType !== "change-request" ? html`<uui-button label=${thread.resolved ? "Reopen discussion" : "Resolve discussion"}
              ?disabled=${this._busy} @click=${() => void this.#resolve()}>${thread.resolved ? "Reopen" : "Resolve"}</uui-button>` : nothing}
          </div>
          ${!thread.resolved && !thread.deleted ? html`
            <uui-textarea label="Message reply" placeholder="Write a reply…" maxlength="4000" .value=${this._body}
              @input=${(event: Event) => { this._body = (event.target as HTMLInputElement).value; }}></uui-textarea>
            <umbfy-discussion-mention-picker .path=${resourcePath(this.target.resourceKind, this.target.resourceKey)}
              .selected=${this._mentions} .query=${"threadKey=" + encodeURIComponent(this.target.threadKey)} ?disabled=${this._busy}
              @mentions-change=${(event: CustomEvent<DiscussionMention[]>) => { this._mentions = event.detail; }}></umbfy-discussion-mention-picker>
            <uui-button look="primary" label="Send message" ?disabled=${this._busy || !this._body.trim() || this.#postedBody.length > 4000}
              @click=${() => void this.#send()}><uui-icon name="icon-send"></uui-icon> Send</uui-button>
          ` : html`<p class="caption">This discussion is closed for replies.</p>`}
        ` : nothing}
      </section>`;
  }

  static override styles = [taskDeadlineStyles, css`
    :host { display: block; color: var(--uui-color-text); min-width: 0; }
    .conversation { display: grid; gap: 10px; }
    .top { display: flex; justify-content: space-between; gap: 8px; align-items: center; padding-bottom: 8px; border-bottom: 1px solid var(--uui-color-border); }
    .top strong { font-size: var(--uui-type-default-size); }
    .actions { display: flex; align-items: center; gap: 4px; flex-wrap: wrap; }
    .timeline { display: grid; gap: 16px; max-height: 45vh; min-height: 60px; overflow: auto; padding: 4px; }
    .entry { max-width: 90%; justify-self: start; min-width: 0; }
    .entry.own { justify-self: end; }
    .meta { display: flex; gap: 6px; flex-wrap: wrap; align-items: center; color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
    .bubble { margin: 4px 0; padding: 10px 14px; background: var(--uui-color-surface-alt); color: var(--uui-color-text);
      border-radius: 4px 12px 12px 12px; white-space: pre-wrap; overflow-wrap: anywhere; }
    .own .bubble { background: var(--uui-color-selected, var(--uui-color-surface-alt)); color: var(--uui-color-selected-contrast, var(--uui-color-text)); border-radius: 12px 4px 12px 12px; }
    .task-due-detail[data-task-deadline] { background:var(--deadline-tint); border-inline-start:3px solid var(--deadline-accent); padding:8px; border-radius:4px; }
    .caption { color: var(--uui-color-text-alt); margin: 3px 0; font-size: var(--uui-type-small-size); }
    .footer { border-top: 1px solid var(--uui-color-border); padding-top: 6px; }
    uui-textarea { display: block; width: 100%; }
  `];
}
