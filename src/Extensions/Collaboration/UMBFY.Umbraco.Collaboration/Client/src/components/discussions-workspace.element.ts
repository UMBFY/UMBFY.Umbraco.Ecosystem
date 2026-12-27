
import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import {
  requestDiscussion, resourcePath, DiscussionApiError,
  type DiscussionPage, type DiscussionReply, type DiscussionThread, type ResourceKind,
} from "../services/discussions-api.js";
import { CollaborationResourceContextService } from "../services/collaboration-resource-context.service.js";

import { actionLabel, discussionScopeLabel, fieldLink, requestTypeLabel, statusLabel } from "../services/property-discussion.model.js";

import "./discussion-mention-picker.element.js";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { EDITORIAL_TASK_MODAL } from "../services/editorial-task-modal.token.js";
import { isResourceCultureReady, languageOptionLabel, resourceCultureQuery, selectResourceCulture, workspaceCulture, type ResourceLanguages } from "../services/resource-language.model.js";
import { taskStatus, taskPriority, taskDeadline } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";
import type { DiscussionMention } from "./discussion-mention-picker.element.js";

const PAGE_SIZE = 25;

@customElement("umbfy-collaboration-discussions")
export class CollaborationDiscussionsElement extends UmbLitElement {
  @state() private _resource?: { kind: ResourceKind; key: string };
  @state() private _threads?: DiscussionPage<DiscussionThread>;
  @state() private _languages?: ResourceLanguages;
  @state() private _culture?: string | null;
  @state() private _languageLoading = false;
  #languageRequest?: AbortController;
  @state() private _replies?: DiscussionPage<DiscussionReply>;
  @state() private _selected?: string;
  @state() private _filter = "open";
  @state() private _skip = 0;
  @state() private _replySkip = 0;
  @state() private _loading = false;
  @state() private _replyLoading = false;
  @state() private _busy = false;
  @state() private _error = "";
  @state() private _newBody = "";
  @state() private _replyBody = "";
  @state() private _newMentions: DiscussionMention[] = [];
  @state() private _replyMentions: DiscussionMention[] = [];
  @state() private _edit?: { path: string; version: number; body: string };
  @state() private _remove?: { path: string; version: number };

  #generation = 0;
  #listRequest?: AbortController;
  #replyRequest?: AbortController;
  #deadlineClock = new TaskDeadlineClock(this);

  constructor() {
    super();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (entity) => {
      if (!entity) {
        this.#setResource(undefined);
        return;
      }
      this.observe(entity.unique, (unique) => {
        const claim = CollaborationResourceContextService.toClaim(entity.getEntityType(), unique);
        this.#setResource(claim ? { kind: claim.resourceType, key: claim.resourceId } : undefined);
      });
    });
  }

  override disconnectedCallback(): void {
    ++this.#generation;
    this.#listRequest?.abort();
    this.#replyRequest?.abort();
    this.#languageRequest?.abort();
    super.disconnectedCallback();
  }

  #setResource(resource: { kind: ResourceKind; key: string } | undefined): void {
    if (resource?.kind === this._resource?.kind && resource?.key === this._resource?.key) return;
    ++this.#generation;
    this.#listRequest?.abort();
    this.#replyRequest?.abort();
    this.#languageRequest?.abort();
    this._resource = resource;
    this._languages = undefined;
    this._culture = undefined;
    this._languageLoading = false;
    this._threads = undefined;
    this._replies = undefined;
    this._selected = undefined;
    this._skip = 0;
    this._replySkip = 0;
    this._newBody = "";
    this._replyBody = "";
    this._newMentions = [];
    this._replyMentions = [];
    this._edit = undefined;
    this._remove = undefined;
    this._error = "";
    this._busy = false;
    this._loading = false;
    this._replyLoading = false;
    if (resource) void this.#loadLanguages(true);
  }

  get #scopeReady(): boolean { return isResourceCultureReady(this._languages, this._culture); }

  async #loadLanguages(initial = false): Promise<void> {
    const resource = this._resource;
    if (!resource) return;
    const generation = this.#generation;
    const previous = initial ? workspaceCulture(location.pathname, resource.kind, resource.key) : this._culture;
    this.#languageRequest?.abort();
    const request = new AbortController();
    this.#languageRequest = request;
    this.#listRequest?.abort();
    this.#replyRequest?.abort();
    this._languages = undefined;
    this._threads = undefined;
    this._replies = undefined;
    this._loading = false;
    this._replyLoading = false;
    this._newMentions = [];
    this._languageLoading = true;
    this._error = "";
    try {
      const languages = await this.#request<ResourceLanguages>(
        resourcePath(resource.kind, resource.key) + "/languages", "GET", undefined, request.signal);
      if (generation !== this.#generation || request.signal.aborted) return;
      this._languages = languages;
      this._culture = selectResourceCulture(languages, previous);
      this._skip = 0;
      if (initial) await this.#openInitialDiscussion();
      else {
        await this.#loadThreads();
        if (generation === this.#generation && !request.signal.aborted && this._selected) await this.#loadReplies();
      }
    } catch {
      if (generation === this.#generation && !request.signal.aborted) {
        this._culture = undefined;
        this._selected = undefined;
        this._error = "Could not load saved languages. Refresh to try again.";
      }
    } finally { if (generation === this.#generation && !request.signal.aborted) this._languageLoading = false; }
  }

  #changeLanguage(value: string): void {
    this._culture = this._languages?.cultures.includes(value) ? value : undefined;
    this._newMentions = [];
    this._threads = undefined;
    this.#setFilter(this._filter);
  }

  async #openInitialDiscussion(): Promise<void> {
    const resource = this._resource;
    const generation = this.#generation;
    const key = new URLSearchParams(location.hash.slice(1)).get("discussion");
    if (resource && key && /^[0-9a-f-]{36}$/i.test(key)) {
      this._filter = "all";
      await this.#loadThreads();
      if (generation !== this.#generation || !this._threads) return;
      try {
        const thread = await this.#request<DiscussionThread>(resourcePath(resource.kind, resource.key) + "/" + key);
        if (generation !== this.#generation || !this._threads) return;
        const culture = thread.property ? thread.property.target.culture : thread.resourceCulture;
        if (culture && culture !== this._culture && this._languages?.cultures.includes(culture)) {
          this._culture = culture;
          await this.#loadThreads();
          if (generation !== this.#generation || !this._threads) return;
        }
        if (!this._threads.items.some(item => item.threadKey === key))
          this._threads = { ...this._threads, items: [thread, ...this._threads.items] };
        this.#selectThread(thread);
      } catch {
        if (generation === this.#generation) this._error = "The linked discussion is no longer available.";
      }
    } else { await this.#loadThreads(); }
  }

  async #request<T>(path: string, method: "GET" | "POST" | "PUT" | "DELETE" = "GET",
    body?: unknown, signal?: AbortSignal): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new DiscussionApiError(401);
    return requestDiscussion<T>(await auth.getOpenApiConfiguration(), path, method, body, signal);
  }

  #errorMessage(error: unknown): string {
    if (error instanceof DiscussionApiError && error.status === 404)
      return "Discussions are unavailable for this item. Save it first or check your access.";
    if (error instanceof DiscussionApiError && error.status === 400)
      return "The comment is too long or a selected editor is no longer available.";
    if (error instanceof DiscussionApiError && error.status === 409)
      return "This discussion changed or the action is not allowed. Refresh before trying again.";
    if (error instanceof DiscussionApiError && (error.status === 401 || error.status === 403))
      return "You do not have access to these discussions.";
    return "Could not load or save the discussion. Please try again.";
  }

  async #loadThreads(): Promise<void> {
    const resource = this._resource;
    if (!resource || !this._languages) return;
    const generation = this.#generation;
    this.#listRequest?.abort();
    const request = new AbortController();
    this.#listRequest = request;
    this._loading = true;
    this._error = "";
    const query = new URLSearchParams({ skip: String(this._skip), take: String(PAGE_SIZE) });
    if (this._filter !== "all") query.set("resolved", String(this._filter === "resolved"));
    if (this._culture) query.set("resourceCulture", this._culture);
    try {
      const data = await this.#request<DiscussionPage<DiscussionThread>>(
        resourcePath(resource.kind, resource.key) + "?" + query.toString(), "GET", undefined, request.signal);
      if (generation !== this.#generation || request.signal.aborted) return;
      this._threads = data;
      if (this._selected && !data.items.some((thread) => thread.threadKey === this._selected)) {
        this._selected = undefined;
        this._replies = undefined;
        this.#replyRequest?.abort();
        this._replyLoading = false;
      }
    } catch (error) {
      if (generation === this.#generation && !request.signal.aborted) {
        this._threads = undefined;
        this._replies = undefined;
        this._selected = undefined;
        this._error = this.#errorMessage(error);
      }
    } finally {
      if (generation === this.#generation && !request.signal.aborted) this._loading = false;
    }
  }

  async #loadReplies(): Promise<void> {
    const resource = this._resource;
    const selected = this._selected;
    if (!resource || !selected) return;
    const generation = this.#generation;
    this.#replyRequest?.abort();
    const request = new AbortController();
    this.#replyRequest = request;
    this._replyLoading = true;
    const query = new URLSearchParams({ skip: String(this._replySkip), take: String(PAGE_SIZE) });
    try {
      const data = await this.#request<DiscussionPage<DiscussionReply>>(
        resourcePath(resource.kind, resource.key) + "/" + selected + "/replies?" + query.toString(),
        "GET", undefined, request.signal);
      if (generation === this.#generation && selected === this._selected && !request.signal.aborted)
        this._replies = data;
    } catch (error) {
      if (generation === this.#generation && selected === this._selected && !request.signal.aborted) {
        this._replies = undefined;
        this._error = this.#errorMessage(error);
      }
    } finally {
      if (generation === this.#generation && selected === this._selected && !request.signal.aborted)
        this._replyLoading = false;
    }
  }

  #setFilter(value: string): void {
    this._filter = value;
    this._skip = 0;
    this._selected = undefined;
    this._replies = undefined;
    this._replyBody = "";
    this._replyMentions = [];
    this._edit = undefined;
    this._remove = undefined;
    this.#replyRequest?.abort();
    this._replyLoading = false;
    void this.#loadThreads();
  }

  #selectThread(thread: DiscussionThread): void {
    if (this._busy) return;
    this._selected = thread.threadKey;
    this._replySkip = 0;
    this._replyBody = "";
    this._replyMentions = [];
    this._replies = undefined;
    this._edit = undefined;
    this._remove = undefined;
    void this.#loadReplies();
  }

  async #mutate(path: string, method: "POST" | "PUT" | "DELETE", body?: unknown,
    onSuccess?: () => void): Promise<void> {
    const resource = this._resource;
    if (!resource || this._busy) return;
    const generation = this.#generation;
    this._busy = true;
    this._error = "";
    try {
      await this.#request<unknown>(resourcePath(resource.kind, resource.key) + path, method, body);
      if (generation !== this.#generation) return;
      onSuccess?.();
      await this.#loadThreads();
      if (generation === this.#generation && this._selected) await this.#loadReplies();
    } catch (error) {
      if (generation === this.#generation) this._error = this.#errorMessage(error);
    } finally {
      if (generation === this.#generation) this._busy = false;
    }
  }

  #mentionsChanged(event: CustomEvent<DiscussionMention[]>, reply: boolean): void {
    if (reply) this._replyMentions = event.detail;
    else this._newMentions = event.detail;
  }

  #postBody(body: string, mentions: DiscussionMention[]) {
    return { body: body + mentions.map(item => " @" + item.displayName).join(""),
      mentionedUserKeys: mentions.map(item => item.key) };
  }

  #bodyInput(event: Event): string {
    return (event.target as EventTarget & { value: string }).value;
  }

  #editor(path: string) {
    if (this._edit?.path !== path) return nothing;
    return html`
      <uui-textarea label="Edit comment" .value=${this._edit.body} maxlength="4000"
        @input=${(event: Event) => { if (this._edit) this._edit = { ...this._edit, body: this.#bodyInput(event) }; }}></uui-textarea>
      <div class="actions">
        <uui-button look="primary" label="Save comment" ?disabled=${this._busy || !this._edit.body.trim()}
          @click=${() => void this.#mutate(path, "PUT", { body: this._edit?.body, version: this._edit?.version },
            () => { this._edit = undefined; })}>Save</uui-button>
        <uui-button label="Cancel edit" ?disabled=${this._busy} @click=${() => { this._edit = undefined; }}>Cancel</uui-button>
      </div>`;
  }

  #authorActions(path: string, body: string, version: number, editable: boolean) {
    return html`
      <div class="actions">
        ${editable ? html`<uui-button label="Edit comment" ?disabled=${this._busy}
          @click=${() => { this._edit = { path, body, version }; this._remove = undefined; }}>Edit</uui-button>` : nothing}
        <uui-button label="Remove comment" ?disabled=${this._busy}
          @click=${() => { this._remove = { path, version }; this._edit = undefined; }}>Remove</uui-button>
      </div>
      ${this.#editor(path)}
      ${this._remove?.path === path ? html`<div class="confirm" role="group" aria-label="Confirm removal">
        <p>Remove this comment? Replies and the discussion history are retained.</p>
        <uui-button color="danger" look="primary" label="Confirm removal" ?disabled=${this._busy}
          @click=${() => void this.#mutate(path + "?version=" + this._remove?.version, "DELETE", undefined,
            () => { this._remove = undefined; })}>Remove</uui-button>
        <uui-button label="Cancel removal" ?disabled=${this._busy} @click=${() => { this._remove = undefined; }}>Cancel</uui-button>
      </div>` : nothing}`;
  }

  #pager(total: number, skip: number, callback: (skip: number) => void) {
    return html`<nav aria-label="Discussion pagination" class="actions">
      <uui-button label="Previous page" ?disabled=${skip === 0 || this._busy}
        @click=${() => callback(Math.max(0, skip - PAGE_SIZE))}>Previous</uui-button>
      <span>${total === 0 ? "0" : (skip + 1) + "–" + Math.min(skip + PAGE_SIZE, total)} of ${total}</span>
      <uui-button label="Next page" ?disabled=${skip + PAGE_SIZE >= total || this._busy}
        @click=${() => callback(skip + PAGE_SIZE)}>Next</uui-button>
    </nav>`;
  }

  async #openTask(thread?: DiscussionThread): Promise<void> {
    if (!this._resource || this._busy || (!thread && !this.#scopeReady)) return;
    const generation = this.#generation;
    try {
      const result = await umbOpenModal(this, EDITORIAL_TASK_MODAL, { data: {
        resource: { ...this._resource }, initialCulture: this._culture,
        ...(thread?.task ? { task: thread.task, threadKey: thread.threadKey, version: thread.version,
          existingScope: discussionScopeLabel(thread.property?.target, thread.resourceCulture) } : {}),
      } });
      if (generation !== this.#generation) return;
      if (!thread && result?.resourceCulture && this._languages?.cultures.includes(result.resourceCulture)) {
        this._culture = result.resourceCulture;
        this._newMentions = [];
        this._selected = undefined;
      }
      this._filter = thread ? this._filter : "open";
      this._skip = 0;
      await this.#loadThreads();
      if (generation === this.#generation && this._selected) await this.#loadReplies();
    } catch { /* Dismissing the form leaves tasks unchanged. */ }
  }

  #renderThread(thread: DiscussionThread) {
    const path = "/" + thread.threadKey;
    const field = thread.property?.target;
    const fieldHref = field && this._resource ? fieldLink(this._resource.kind, this._resource.key, field) : undefined;
    return html`
      <uui-box headline=${thread.property ? requestTypeLabel(thread.property.requestType) + " · " + statusLabel(thread.property.status) : thread.deleted ? "Removed discussion" : thread.resolved ? "Resolved discussion" : "Open discussion"}>
        ${field ? html`<p><strong>${field.propertyName}</strong> · ${discussionScopeLabel(field)}${thread.property?.assigneeName ? " · Assigned to " + thread.property.assigneeName : ""}</p>
          ${field.orphaned ? html`<uui-tag color="warning">Original field unavailable</uui-tag>` : nothing}
          ${fieldHref ? html`<uui-button label="Open property" href=${fieldHref}>Open property</uui-button>` : nothing}` : html`<p class="caption">${discussionScopeLabel(undefined, thread.resourceCulture)}</p>`}
        ${(thread.task?.availableActions ?? thread.property?.availableActions)?.map(action => html`<uui-button label=${actionLabel(action)} ?disabled=${this._busy} @click=${() => void this.#mutate(path + "/request-status", "PUT", { version: thread.version, status: action })}>${actionLabel(action)}</uui-button>`)}
        ${thread.task ? html`<p>${thread.task.title !== thread.body ? html`<strong>${thread.task.title}</strong> · ` : nothing}${taskStatus(thread.task.status)} · ${taskPriority(thread.task.priority)} priority</p>
          <p class="caption">Assigned to ${thread.task.assigneeName}</p>
          ${thread.task.dueDate ? html`<p class="task-due-detail caption" data-task-deadline=${taskDeadline(thread.task, this.#deadlineClock.today)?.kind ?? nothing}>Due ${renderTaskDeadline(thread.task, this.#deadlineClock.today)}</p>` : nothing}
          ${thread.task.canEdit ? html`<uui-button label="Edit task details" ?disabled=${this._busy}
            @click=${() => void this.#openTask(thread)}>Edit task details</uui-button>` : nothing}` : nothing}
        <p class="caption">${thread.authorName} · ${new Date(thread.createdUtc).toLocaleString()}</p>
        <p class="comment">${thread.deleted ? "This comment was removed." : thread.body}</p>
        ${thread.isAuthor && !thread.deleted ? html`
          ${!thread.task && thread.property?.requestType !== "change-request" ? html`<uui-button label=${thread.resolved ? "Reopen discussion" : "Resolve discussion"} ?disabled=${this._busy}
            @click=${() => void this.#mutate(path + "/resolution", "PUT", {
              version: thread.version, resolved: !thread.resolved,
            })}>${thread.resolved ? "Reopen" : "Resolve"}</uui-button>` : nothing}
          ${this.#authorActions(path, thread.body, thread.version, !thread.resolved)}
        ` : nothing}
        <h3>Replies</h3>
        ${this._replyLoading ? html`<uui-loader></uui-loader>` : nothing}
        ${this._replies?.items.map((reply) => html`
          <div class="reply">
            <p class="caption">${reply.authorName}${reply.activityType === "request-status" ? " · Status change" : reply.activityType === "task-update" ? " · Task update" : ""} · ${new Date(reply.createdUtc).toLocaleString()}</p>
            <p class="comment">${reply.deleted ? "This reply was removed." : reply.body}</p>
            ${reply.isAuthor && !reply.deleted
              ? this.#authorActions(path + "/replies/" + reply.replyKey, reply.body, reply.version, !thread.resolved && !thread.deleted) : nothing}
          </div>`) ?? nothing}
        ${this._replies?.total === 0 ? html`<p>No replies yet.</p>` : nothing}
        ${this._replies && this._replies.total > PAGE_SIZE
          ? this.#pager(this._replies.total, this._replySkip, (skip) => {
            this._replySkip = skip; void this.#loadReplies();
          }) : nothing}
        ${!thread.resolved && !thread.deleted ? html`
          <uui-textarea label="Write a reply" .value=${this._replyBody} maxlength="4000"
            @input=${(event: Event) => { this._replyBody = this.#bodyInput(event); }}></uui-textarea>
          <umbfy-discussion-mention-picker .path=${resourcePath(this._resource!.kind, this._resource!.key)}
            .selected=${this._replyMentions} .query=${"threadKey=" + encodeURIComponent(thread.threadKey)} ?disabled=${this._busy}
            @mentions-change=${(event: CustomEvent<DiscussionMention[]>) => this.#mentionsChanged(event, true)}></umbfy-discussion-mention-picker>
          <uui-button look="primary" label="Post reply" ?disabled=${this._busy || !this._replyBody.trim() || this.#postBody(this._replyBody, this._replyMentions).body.length > 4000}
            @click=${() => void this.#mutate(path + "/replies", "POST", this.#postBody(this._replyBody, this._replyMentions),
              () => { this._replyBody = ""; this._replyMentions = []; })}>Reply</uui-button>
        ` : nothing}
      </uui-box>`;
  }

  override render() {
    const selected = this._threads?.items.find((thread) => thread.threadKey === this._selected);
    if (!this._resource) return html`<uui-box headline="Collaboration">Save this item before starting a discussion or assigning a task.</uui-box>`;
    return html`
      <div class="layout">
        <uui-box headline="Collaboration">
          <uui-button slot="header-actions" look="primary" label="New editorial task" ?disabled=${this._busy || !this._threads || !this.#scopeReady || this._languageLoading}
            @click=${() => void this.#openTask()}><uui-icon name="icon-add"></uui-icon> New task</uui-button>
          ${this._languages?.isVariant ? html`<label class="discussion-language">Language
            <select aria-label="Discussion language" .value=${this._culture ?? ""} ?disabled=${this._busy || this._languageLoading || !this._languages.cultures.length}
              @change=${(e: Event) => this.#changeLanguage((e.target as HTMLSelectElement).value)}>
              <option value="">Choose language</option>
              ${this._languages.cultures.map(culture => html`<option value=${culture} ?selected=${culture === this._culture}>${languageOptionLabel(culture)}</option>`)}
            </select></label>
            <p class="caption">${this._languages.cultures.length ? "New items apply to the selected language. Shared field and existing item-wide discussions remain visible." : "No saved language is available to you."}</p>` :
            html`<p>Discuss this item or assign changes to editors with access.</p>`}
          <div class="actions">
            <div class="filters" role="group" aria-label="Discussion status">
              ${["open", "resolved", "all"].map(value => html`
                <uui-button compact look=${this._filter === value ? "primary" : "secondary"}
                  aria-pressed=${this._filter === value} label=${"Show " + value + " discussions"} ?disabled=${this._busy}
                  @click=${() => this.#setFilter(value)}>${value === "open" ? "Open" : value === "resolved" ? "Resolved" : "All"}</uui-button>`)}
            </div>
            <uui-button label="Refresh discussions" ?disabled=${this._busy || this._loading || this._languageLoading}
              @click=${() => { void this.#loadLanguages(); }}>Refresh</uui-button>
          </div>
          <div role="status" aria-live="polite">${this._error}</div>
          ${this._loading || this._languageLoading ? html`<uui-loader></uui-loader>` : nothing}
          ${this._threads?.items.map((thread) => html`
            <button type="button" class="thread" data-task-deadline=${taskDeadline(thread.task, this.#deadlineClock.today)?.kind ?? nothing} aria-pressed=${this._selected === thread.threadKey}
              ?disabled=${this._busy} @click=${() => this.#selectThread(thread)}>
              <strong>${thread.authorName}</strong>
              ${thread.property ? html`<small>${thread.property.target.propertyName} · ${requestTypeLabel(thread.property.requestType)}</small>` : nothing}
              <small data-discussion-scope>${discussionScopeLabel(thread.property?.target, thread.resourceCulture)}</small>
              <span>${thread.deleted ? "Removed comment" : thread.task?.title ?? thread.body}</span>
              ${thread.task?.dueDate ? renderTaskDeadline(thread.task, this.#deadlineClock.today) : nothing}
              <small>${statusLabel(thread.deleted ? "removed" : thread.task?.status ?? (thread.resolved ? "resolved" : thread.property?.status ?? "open"))} · ${new Date(thread.updatedUtc).toLocaleString()}</small>
            </button>`) ?? nothing}
          ${this._threads?.total === 0 ? html`<p>No discussions match this filter.</p>` : nothing}
          ${this._threads && this._threads.total > PAGE_SIZE ? this.#pager(this._threads.total, this._skip, (skip) => {
            this._skip = skip; this._selected = undefined; this._replies = undefined; this.#replyRequest?.abort();
            this._replyLoading = false; void this.#loadThreads();
          }) : nothing}
          <h3>New discussion</h3>
          <uui-textarea label="Start a discussion" .value=${this._newBody} maxlength="4000" ?disabled=${!this.#scopeReady || this._languageLoading}
            @input=${(event: Event) => { this._newBody = this.#bodyInput(event); }}></uui-textarea>
          <umbfy-discussion-mention-picker .path=${resourcePath(this._resource.kind, this._resource.key)}
            .selected=${this._newMentions} .query=${resourceCultureQuery(this._culture)} ?disabled=${this._busy || !this.#scopeReady || this._languageLoading}
            @mentions-change=${(event: CustomEvent<DiscussionMention[]>) => this.#mentionsChanged(event, false)}></umbfy-discussion-mention-picker>
          <uui-button look="primary" label="Post discussion" ?disabled=${this._busy || !this.#scopeReady || this._languageLoading || !this._newBody.trim() || !this._threads || this.#postBody(this._newBody, this._newMentions).body.length > 4000}
            @click=${() => void this.#mutate("", "POST", { ...this.#postBody(this._newBody, this._newMentions), resourceCulture: this._culture ?? null },
              () => { this._newBody = ""; this._newMentions = []; this._filter = "open"; this._skip = 0; })}>Start discussion</uui-button>
        </uui-box>
        ${selected ? this.#renderThread(selected) : html`<uui-box headline="Activity">Select a discussion or task to view its activity.</uui-box>`}
      </div>`;
  }

  static override styles = [taskDeadlineStyles, css`
    :host { display: block; padding: var(--uui-size-layout-1); }
    .layout { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1.25fr); gap: var(--uui-size-space-4); }
    .discussion-language { display: grid; gap: 4px; font-weight: 600; }
    .discussion-language select { padding: 8px; font: inherit; background: var(--uui-color-surface); color: var(--uui-color-text); border: 1px solid var(--uui-color-border); border-radius: 4px; }
    .filters { display: flex; gap: 5px; flex-wrap: wrap; }
    .actions { display: flex; flex-wrap: wrap; align-items: center; gap: var(--uui-size-space-2); margin: var(--uui-size-space-3) 0; }
    .thread { display: grid; width: 100%; gap: 4px; text-align: left; padding: 12px; color: inherit; font: inherit;
      background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 4px; margin: 6px 0; cursor: pointer; }
    .thread[aria-pressed="true"] { border-color: var(--uui-color-focus); background: var(--uui-color-surface-alt); }
    .thread[data-task-deadline] { background:var(--deadline-tint); border-inline-start:3px solid var(--deadline-accent); }
    .thread[aria-pressed="true"][data-task-deadline] { outline:1px solid var(--uui-color-focus); }
    .task-due-detail[data-task-deadline] { background:var(--deadline-tint); border-inline-start:3px solid var(--deadline-accent); padding:8px; border-radius:4px; }
    .thread > span:not(.task-deadline) { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .caption, small { color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
    .comment { white-space: pre-wrap; overflow-wrap: anywhere; }
    .reply, .confirm { padding: 12px 0; border-top: 1px solid var(--uui-color-border); }
    uui-textarea { display: block; width: 100%; margin: 8px 0; }
    @media (max-width: 800px) { .layout { grid-template-columns: minmax(0, 1fr); } }
  `];
}

export default CollaborationDiscussionsElement;
export { CollaborationDiscussionsElement as element };
