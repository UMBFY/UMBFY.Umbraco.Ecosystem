
import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import {
  requestDiscussion, resourcePath, DiscussionApiError,
  type DiscussionPage, type DiscussionThread, type ResourceKind,
} from "../services/discussions-api.js";
import { CollaborationResourceContextService } from "../services/collaboration-resource-context.service.js";

import { discussionTargetLabel, discussionScopeLabel, requestTypeLabel, statusLabel } from "../services/property-discussion.model.js";

import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { DISCUSSION_CATALOG_MODAL } from "../services/discussion-catalog-modal.token.js";
import { DISCUSSION_CREATE_MODAL } from "../services/discussion-create-modal.token.js";
import { collaborationRealtimeClient } from "../services/collaboration-realtime.client.js";
import { EDITORIAL_TASK_MODAL } from "../services/editorial-task-modal.token.js";
import { isResourceCultureReady, languageOptionLabel, selectResourceCulture, workspaceCulture, type ResourceLanguages } from "../services/resource-language.model.js";
import { taskDeadline } from "../services/editorial-task.model.js";
import { renderTaskDeadline, TaskDeadlineClock, taskDeadlineStyles } from "../services/task-deadline.presentation.js";

const PAGE_SIZE = 25;

@customElement("umbfy-collaboration-discussions")
export class CollaborationDiscussionsElement extends UmbLitElement {
  @state() private _resource?: { kind: ResourceKind; key: string };
  @state() private _threads?: DiscussionPage<DiscussionThread>;
  @state() private _languages?: ResourceLanguages;
  @state() private _culture?: string | null;
  @state() private _languageLoading = false;
  #languageRequest?: AbortController;
  @state() private _filter = "open";
  @state() private _skip = 0;
  @state() private _loading = false;
  @state() private _busy = false;
  @state() private _error = "";

  #generation = 0;
  #listRequest?: AbortController;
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
    this.#languageRequest?.abort();
    super.disconnectedCallback();
  }

  #setResource(resource: { kind: ResourceKind; key: string } | undefined): void {
    if (resource?.kind === this._resource?.kind && resource?.key === this._resource?.key) return;
    ++this.#generation;
    this.#listRequest?.abort();
    this.#languageRequest?.abort();
    this._resource = resource;
    this._languages = undefined;
    this._culture = undefined;
    this._languageLoading = false;
    this._threads = undefined;

    this._skip = 0;

    this._error = "";
    this._busy = false;
    this._loading = false;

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
    this._languages = undefined;
    this._threads = undefined;

    this._loading = false;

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
      }
    } catch {
      if (generation === this.#generation && !request.signal.aborted) {
        this._culture = undefined;

        this._error = "Could not load saved languages. Refresh to try again.";
      }
    } finally { if (generation === this.#generation && !request.signal.aborted) this._languageLoading = false; }
  }

  #changeLanguage(value: string): void {
    this._culture = this._languages?.cultures.includes(value) ? value : undefined;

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
        void this.#openThread(thread);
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
    } catch (error) {
      if (generation === this.#generation && !request.signal.aborted) {
        this._threads = undefined;

        this._error = this.#errorMessage(error);
      }
    } finally {
      if (generation === this.#generation && !request.signal.aborted) this._loading = false;
    }
  }

  #setFilter(value: string): void {
    this._filter = value;
    this._skip = 0;
    void this.#loadThreads();
  }

  async #openThread(thread: DiscussionThread): Promise<void> {
    const resource = this._resource;
    if (!resource || this._busy) return;
    const generation = this.#generation;
    this._busy = true;
    try {
      const resourceName = collaborationRealtimeClient.currentResourceKey === resource.kind + ":" + resource.key
        ? collaborationRealtimeClient.currentResourceLabel ?? "" : "";
      await umbOpenModal(this, DISCUSSION_CATALOG_MODAL, { data: {
        resourceKind: resource.kind, resourceKey: resource.key, resourceName, threadKey: thread.threadKey,
        resourceCulture: thread.resourceCulture, property: thread.property, task: thread.task,
        workspace: true,
      } });
    } catch { /* Closing the native sidebar is normal. */ }
    finally {
      if (generation === this.#generation) {
        this._busy = false;
        await this.#loadThreads();
      }
    }
  }

  async #createDiscussion(): Promise<void> {
    const resource = this._resource;
    if (!resource || this._busy || !this.#scopeReady) return;
    const generation = this.#generation;
    this._busy = true;
    try {
      const result = await umbOpenModal(this, DISCUSSION_CREATE_MODAL, { data: {
        resource, initialCulture: this._culture,
      } });
      if (generation !== this.#generation || !result) return;
      if (result.resourceCulture && this._languages?.cultures.includes(result.resourceCulture))
        this._culture = result.resourceCulture;
      this._filter = "open";
      this._skip = 0;
      await this.#loadThreads();
    } catch { /* Cancellation leaves the list unchanged. */ }
    finally { if (generation === this.#generation) this._busy = false; }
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

  async #openTask(): Promise<void> {
    if (!this._resource || this._busy || !this.#scopeReady) return;
    const generation = this.#generation;
    this._busy = true;
    try {
      const result = await umbOpenModal(this, EDITORIAL_TASK_MODAL, { data: {
        resource: { ...this._resource }, initialCulture: this._culture,
      } });
      if (generation !== this.#generation || !result) return;
      if (result.resourceCulture && this._languages?.cultures.includes(result.resourceCulture))
        this._culture = result.resourceCulture;
      this._filter = "open";
      this._skip = 0;
      await this.#loadThreads();
    } catch { /* Dismissing the form leaves tasks unchanged. */ }
    finally { if (generation === this.#generation) this._busy = false; }
  }

  override render() {
    if (!this._resource) return html`<uui-box headline="Collaboration">Save this item before starting a discussion or assigning a task.</uui-box>`;
    return html`
        <uui-box headline="Collaboration">
          <uui-button slot="header-actions" look="secondary" label="New discussion" ?disabled=${this._busy || !this._threads || !this.#scopeReady || this._languageLoading}
            @click=${() => void this.#createDiscussion()}><uui-icon name="icon-add"></uui-icon> New discussion</uui-button>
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
            <button type="button" class="thread" data-task-deadline=${taskDeadline(thread.task, this.#deadlineClock.today)?.kind ?? nothing} aria-haspopup="dialog"
              ?disabled=${this._busy} @click=${() => void this.#openThread(thread)}>
              <strong>${thread.authorName}</strong>
              ${thread.property ? html`<small>${discussionTargetLabel(thread.property.target)} · ${requestTypeLabel(thread.property.requestType)}</small>` : nothing}
              <small data-discussion-scope>${discussionScopeLabel(thread.property?.target, thread.resourceCulture)}</small>
              <span>${thread.deleted ? "Removed comment" : thread.task?.title ?? thread.body}</span>
              ${thread.task?.dueDate ? renderTaskDeadline(thread.task, this.#deadlineClock.today) : nothing}
              <small>${statusLabel(thread.deleted ? "removed" : thread.task?.status ?? (thread.resolved ? "resolved" : thread.property?.status ?? "open"))} · ${new Date(thread.updatedUtc).toLocaleString()}</small>
            </button>`) ?? nothing}
          ${this._threads?.total === 0 ? html`<p>No discussions match this filter.</p>` : nothing}
          ${this._threads && this._threads.total > PAGE_SIZE ? this.#pager(this._threads.total, this._skip, (skip) => {
            this._skip = skip; void this.#loadThreads();
          }) : nothing}
        </uui-box>`;
  }

  static override styles = [taskDeadlineStyles, css`
    :host { display: block; padding: var(--uui-size-layout-1); }
    .discussion-language { display: grid; gap: 4px; font-weight: 600; }
    .discussion-language select { padding: 8px; font: inherit; background: var(--uui-color-surface); color: var(--uui-color-text); border: 1px solid var(--uui-color-border); border-radius: 4px; }
    .filters { display: flex; gap: 5px; flex-wrap: wrap; }
    .actions { display: flex; flex-wrap: wrap; align-items: center; gap: var(--uui-size-space-2); margin: var(--uui-size-space-3) 0; }
    .thread { display: grid; width: 100%; gap: 4px; text-align: left; padding: 12px; color: inherit; font: inherit;
      background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 4px; margin: 6px 0; cursor: pointer; }
    .thread[data-task-deadline] { background:var(--deadline-tint); border-inline-start:3px solid var(--deadline-accent); }
    .thread > span:not(.task-deadline) { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .caption, small { color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
  `];
}

export default CollaborationDiscussionsElement;
export { CollaborationDiscussionsElement as element };
