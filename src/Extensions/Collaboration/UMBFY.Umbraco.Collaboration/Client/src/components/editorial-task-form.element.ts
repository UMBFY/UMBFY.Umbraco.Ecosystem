import { css, html, nothing, customElement, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { requestDiscussion, resourcePath, DiscussionApiError, type DiscussionThread, type ResourceKind } from "../services/discussions-api.js";
import type { EditorialTaskModalData, EditorialTaskModalValue, TaskResource } from "../services/editorial-task-modal.token.js";
import { isResourceCultureReady, languageOptionLabel, resourceCultureQuery, selectResourceCulture, type ResourceLanguages } from "../services/resource-language.model.js";
import "./discussion-mention-picker.element.js";
import type { DiscussionMention } from "./discussion-mention-picker.element.js";

@customElement("umbfy-editorial-task-form")
export class EditorialTaskFormElement extends UmbModalBaseElement<EditorialTaskModalData, EditorialTaskModalValue> {
  @state() private _resource?: TaskResource;
  @state() private _title = "";
  @state() private _body = "";
  @state() private _priority = "normal";
  @state() private _due = "";
  @state() private _selected: DiscussionMention[] = [];
  @state() private _saving = false;
  @state() private _picking = false;
  @state() private _error = "";
  @state() private _languages?: ResourceLanguages;
  @state() private _culture?: string | null;
  @state() private _languageLoading = false;
  @state() private _languageError = "";
  #languageRequest?: AbortController;
  #generation = 0;

  protected override willUpdate(changed: PropertyValues): void {
    if (changed.has("data") && this.data) {
      ++this.#generation;
      this._resource = this.data.resource;
      this._title = this.data.task?.title ?? "";
      this._body = "";
      this._priority = this.data.task?.priority ?? "normal";
      this._due = this.data.task?.dueDate ?? "";
      this._selected = [];
      this._error = "";
      this._saving = false;
      this.#languageRequest?.abort();
      this._languages = undefined;
      this._culture = undefined;
      this._languageLoading = false;
      this._languageError = "";
      if (this._resource && !this._resource.name) void this.#describeResource(this._resource);
      if (this._resource && !this.data.task) void this.#loadLanguages(this._resource, this.data.initialCulture);
    }
  }
  override disconnectedCallback(): void { ++this.#generation; this.#languageRequest?.abort(); super.disconnectedCallback(); }

  async #loadLanguages(resource: TaskResource, preferred?: string | null): Promise<void> {
    this.#languageRequest?.abort();
    const request = new AbortController();
    this.#languageRequest = request;
    this._languages = undefined;
    this._culture = undefined;
    this._selected = [];
    this._languageLoading = true;
    this._languageError = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Not authenticated");
      const languages = await requestDiscussion<ResourceLanguages>(await auth.getOpenApiConfiguration(),
        resourcePath(resource.kind, resource.key) + "/languages", "GET", undefined, request.signal);
      if (!request.signal.aborted) {
        this._languages = languages;
        this._culture = selectResourceCulture(languages, preferred);
      }
    } catch {
      if (!request.signal.aborted) this._languageError = "Could not load available languages. Try again.";
    } finally { if (!request.signal.aborted) this._languageLoading = false; }
  }

  #changeLanguage(value: string): void {
    this._culture = this._languages?.cultures.includes(value) ? value : undefined;
    this._selected = [];
    this._error = "";
  }

  get #scopeReady(): boolean {
    return !!this.data?.task || isResourceCultureReady(this._languages, this._culture);
  }

  async #describeResource(resource: TaskResource): Promise<void> {
    const generation = this.#generation;
    try {
      if (resource.kind === "content") {
        const { UmbDocumentItemRepository } = await import("@umbraco-cms/backoffice/document");
        const repository = new UmbDocumentItemRepository(this);
        try {
          const { data } = await repository.requestItems([resource.key]);
          const name = data?.[0]?.variants[0]?.name;
          if (generation === this.#generation && this._resource?.key === resource.key && name)
            this._resource = { ...resource, name };
        } finally { repository.destroy(); }
      } else {
        const { UmbMediaItemRepository } = await import("@umbraco-cms/backoffice/media");
        const repository = new UmbMediaItemRepository(this);
        try {
          const { data } = await repository.requestItems([resource.key]);
          const name = data?.[0]?.name;
          if (generation === this.#generation && this._resource?.key === resource.key && name)
            this._resource = { ...resource, name };
        } finally { repository.destroy(); }
      }
    } catch { /* The server still validates access to the selected resource on creation. */ }
  }

  async #pickResource(kind: ResourceKind): Promise<void> {
    if (this._picking || this._saving || this.data?.resource) return;
    this._picking = true;
    const generation = this.#generation;
    try {
      const value = kind === "content"
        ? await umbOpenModal(this, (await import("@umbraco-cms/backoffice/document")).UMB_DOCUMENT_PICKER_MODAL,
          { data: { multiple: false, headline: "Select content", confirmLabel: "Select" } })
        : await umbOpenModal(this, (await import("@umbraco-cms/backoffice/media")).UMB_MEDIA_PICKER_MODAL,
          { data: { multiple: false, headline: "Select media", confirmLabel: "Select" } });
      const key = value?.selection?.[0];
      if (generation !== this.#generation || !key) return;
      // Assignees are scoped to the target resource; don't carry a selection to a new resource.
      this._resource = { kind, key };
      this._selected = [];
      this._error = "";
      void this.#describeResource(this._resource);
      void this.#loadLanguages(this._resource);
    } catch { /* Closing the native picker is not an error. */ }
    finally { if (generation === this.#generation) this._picking = false; }
  }

  get #valid(): boolean {
    return !!this._resource && this.#scopeReady && !!this._title.trim() &&
      (!!this.data?.task || (!!this._body.trim() && this._selected.length === 1));
  }

  async #save(): Promise<void> {
    const resource = this._resource;
    if (!resource || !this.#valid || this._saving || this._picking) return;
    this._saving = true;
    this._error = "";
    const generation = this.#generation;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth || generation !== this.#generation) return;
      const task = this.data?.task;
      const result = await requestDiscussion<DiscussionThread | undefined>(await auth.getOpenApiConfiguration(),
        resourcePath(resource.kind, resource.key) + (task ? "/" + this.data?.threadKey + "/task" : "/tasks"),
        task ? "PUT" : "POST", {
          title: this._title.trim(), priority: this._priority, dueDate: this._due || null,
          assigneeKey: this._selected[0]?.key ?? null,
          ...(task ? { version: this.data?.version } : { body: this._body.trim(), resourceCulture: this._culture ?? null }),
        });
      if (generation === this.#generation) {
        this.value = { threadKey: result?.threadKey ?? this.data?.threadKey, resourceCulture: result?.resourceCulture };
        this._submitModal();
      }
    } catch (error) {
      if (generation !== this.#generation) return;
      this._error = error instanceof DiscussionApiError && error.status === 409
        ? "This task has changed. Close and reopen it before editing."
        : error instanceof DiscussionApiError && error.status === 404
          ? "This item is no longer available. Save it or check your access."
          : "Could not save the task. Check the details and the assignee’s access.";
    } finally { if (generation === this.#generation) this._saving = false; }
  }

  override render() {
    const task = this.data?.task;
    const resource = this._resource;
    const disabled = this._saving || this._picking;
    return html`<umb-body-layout headline=${task ? "Edit task" : "New task"}>
      <div class="body">
        <section class="form-section">
          <h3>Resource <span class="required">*</span></h3>
          ${resource ? html`<div class="resource">
            <uui-icon name=${resource.kind === "media" ? "icon-picture" : "icon-document"}></uui-icon>
            <div><strong>${resource.name ?? (resource.kind === "content" ? "Selected content item" : "Selected media item")}</strong>
              <small>${resource.kind === "content" ? "Content" : "Media"}</small></div>
          </div>` : nothing}
          ${task && this.data?.existingScope ? html`<small data-discussion-scope>${this.data.existingScope}</small>` : nothing}
          ${!task && resource && this._languageLoading ? html`<uui-loader></uui-loader>` : nothing}
          ${!task && resource && this._languageError ? html`<p role="alert" class="error">${this._languageError}</p>
            <uui-button label="Retry languages" ?disabled=${disabled} @click=${() => void this.#loadLanguages(resource, this.data?.initialCulture)}>Retry</uui-button>` : nothing}
          ${!task && this._languages?.isVariant ? html`<label>Language <span class="required">*</span>
            <select aria-label="Task language" .value=${this._culture ?? ""} ?disabled=${disabled || !this._languages.cultures.length}
              @change=${(e: Event) => this.#changeLanguage((e.target as HTMLSelectElement).value)}>
              <option value="">Select language</option>
              ${this._languages.cultures.map(culture => html`<option value=${culture} ?selected=${culture === this._culture}>${languageOptionLabel(culture)}</option>`)}
            </select></label>
            ${this._languages.cultures.length ? nothing : html`<small>No saved language is available to you.</small>`}` : nothing}
          ${!this.data?.resource ? html`<div class="resource-picker">
            <uui-button look="outline" label="Select content" ?disabled=${disabled} @click=${() => void this.#pickResource("content")}> <uui-icon name="icon-document"></uui-icon> ${resource ? "Change content" : "Select content"}</uui-button>
            <uui-button look="outline" label="Select media" ?disabled=${disabled} @click=${() => void this.#pickResource("media")}> <uui-icon name="icon-picture"></uui-icon> ${resource ? "Change media" : "Select media"}</uui-button>
          </div>` : nothing}
        </section>
        <section class="form-section">
          <h3>Task details</h3>
          <label>Title <span class="required">*</span><uui-input label="Task title" placeholder="e.g. Update the homepage banner" maxlength="160" .value=${this._title} ?disabled=${disabled}
            @input=${(e: Event) => { this._title = (e.target as HTMLInputElement).value; }}></uui-input></label>
          ${task ? nothing : html`<label>Description <span class="required">*</span><uui-textarea label="Task description" placeholder="What needs to change?" maxlength="4000" .value=${this._body}
            ?disabled=${disabled} @input=${(e: Event) => { this._body = (e.target as HTMLInputElement).value; }}></uui-textarea></label>`}
        </section>
        <section class="form-section">
          <h3>Assignment</h3>
          ${task ? html`<small>Current assignee: <strong>${task.assigneeName}</strong></small>` : html`<label>Assignee <span class="required">*</span></label>`}
          ${resource && this.#scopeReady ? html`<umbfy-discussion-mention-picker .path=${resourcePath(resource.kind, resource.key)}
            .query=${this.data?.threadKey ? "threadKey=" + encodeURIComponent(this.data.threadKey) : resourceCultureQuery(this._culture)}
            .selected=${this._selected} assignment inline ?disabled=${disabled}
            @mentions-change=${(e: CustomEvent<DiscussionMention[]>) => { this._selected = e.detail; }}></umbfy-discussion-mention-picker>`
            : html`<small>${resource ? "Select an available language to find editors with access." : "Choose a resource to find editors with access."}</small>`}
          ${task && this._selected.length ? html`<small>Reassigning resets this task to To do.</small>` : nothing}
          <div class="schedule">
            <div><label>Priority</label><uui-button-group role="group" aria-label="Task priority">
              ${[["low", "Low"], ["normal", "Normal"], ["high", "High"]].map(([value, label]) => html`
                <uui-button label=${label + " priority"} look=${this._priority === value ? "primary" : "outline"}
                  aria-pressed=${String(this._priority === value)} ?disabled=${disabled} @click=${() => { this._priority = value; }}>${label}</uui-button>`)}
            </uui-button-group></div>
            <label>Due date <small>(optional)</small><input type="date" aria-label="Task due date" .value=${this._due} ?disabled=${disabled}
              @input=${(e: Event) => { this._due = (e.target as HTMLInputElement).value; }}></label>
          </div>
        </section>
        ${this._error ? html`<p role="alert" class="error">${this._error}</p>` : nothing}
      </div>
      <uui-button slot="actions" label="Cancel task form" ?disabled=${this._saving} @click=${() => this._rejectModal()}>Cancel</uui-button>
      <uui-button slot="actions" color="positive" look="primary" label=${task ? "Save task details" : "Create task"}
        ?disabled=${!this.#valid || disabled} @click=${() => void this.#save()}>${this._saving ? "Saving…" : task ? "Save changes" : "Create task"}</uui-button>
    </umb-body-layout>`;
  }
  static override styles = css`
    .body { display:grid; gap:20px; padding:var(--uui-size-layout-1); box-sizing:border-box; min-width:0; }
    .form-section { display:grid; gap:12px; min-width:0; }
    .form-section + .form-section { border-top:1px solid var(--uui-color-border); padding-top:16px; }
    h3 { margin:0; font-size:1rem; }
    label { display:block; font-weight:600; }
    label > uui-input, label > uui-textarea, label > input, label > select { display:block; margin-top:6px; width:100%; box-sizing:border-box; }
    .required,.error { color:var(--uui-color-danger); }
    .resource { display:flex; gap:12px; align-items:center; border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); padding:12px; }
    .resource uui-icon { font-size:24px; }
    .resource small { display:block; margin-top:3px; }
    .resource-picker { display:flex; flex-wrap:wrap; gap:8px; }
    .schedule { display:grid; grid-template-columns:minmax(0,1fr) minmax(0,1fr); align-items:start; gap:16px; }
    .schedule uui-button-group { margin-top:6px; width:100%; }
    .schedule uui-button { flex:1; min-width:0; }
    input[type=date], select { font:inherit; min-height:34px; padding:6px 8px; color:var(--uui-color-text); background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:4px; }
    small { color:var(--uui-color-text-alt); font-weight:400; }
    .error { margin:0; }
    @media (max-width:500px) { .schedule { grid-template-columns:1fr; } }
  `;
}
export default EditorialTaskFormElement;
export { EditorialTaskFormElement as element };
