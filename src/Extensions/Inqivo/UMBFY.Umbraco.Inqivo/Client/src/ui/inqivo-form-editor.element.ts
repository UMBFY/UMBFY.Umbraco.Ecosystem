import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, property, nothing, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import { formsBasePath, notifyFormsChanged } from "./inqivo-form-route.js";
import "./inqivo-submissions.element.js";
import "./inqivo-workflows.element.js";
import { FormsError, InqivoFormsApi, formsErrorMessage, type FormDraft, type FormDefinition, type FormField, type FormFieldKind, type FormIssue, type FormVersionSummary, type FormVersion } from "../api/inqivo-forms.js";
import { FIELD_TYPES, FIELD_LIMIT, OPTION_LIMIT, LABEL_LIMIT, HELP_LIMIT, appendOption, insertField, isChoice, isDirty, issueMessage, kindIcon, kindName, makeField, moveField, shiftField, updateField, validateForm } from "../builder/form-builder.model.js";
import { renderFormPreview } from "../builder/form-preview.js";

type DragItem = { kind: FormFieldKind } | { id: string };
type Busy = "" | "loading" | "saving" | "publishing" | "archiving";
type EditorTab = "builder" | "preview" | "versions";
type Confirmation = "publish" | "archive";
const VERSION_PAGE_SIZE = 10;
const dateFormatter = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });
type NavigationEvent = Event & { navigationType?: string; destination?: { url?: string; key?: string } };

@customElement("umbfy-inqivo-form-editor")
export class InqivoFormEditorElement extends UmbLitElement {
  @property({ attribute: false }) root = "";
  @property({ attribute: false }) formId = "";
  @property({ attribute: false }) siteName = "";

  @state() private _saved?: FormDraft;
  @state() private _definition?: FormDefinition;
  @state() private _displayName = "";
  @state() private _selected = "";
  @state() private _tab: EditorTab = "builder";
  @state() private _workspaceTab: "fields" | "records" | "workflows" = "fields";
  @state() private _workflowOutstanding = false;
  @state() private _confirming = false;
  #loadedScope = "";
  #allowLeave = false;
  @state() private _busy: Busy = "loading";
  @state() private _blocked = false;
  @state() private _confirmAction?: Confirmation;
  @state() private _versions: FormVersionSummary[] = [];
  @state() private _versionTotal = 0;
  @state() private _versionPage = 1;
  @state() private _version?: FormVersion;
  @state() private _historyBusy: "" | "list" | "snapshot" = "";
  @state() private _historyError = "";
  #historyRequest?: AbortController;
  @state() private _error = "";
  @state() private _notice = "";
  @state() private _issues: FormIssue[] = [];
  @state() private _dropTarget?: string;
  #request?: AbortController;
  #drag?: DragItem;

  get #dirty(): boolean {
    return !!this._saved && !!this._definition && isDirty(this._displayName, this._definition, this._saved.summary.displayName, this._saved.definition);
  }
  get #archived(): boolean { return !!this._saved?.summary.archivedUtc; }
  get #readOnly(): boolean { return this.#archived || this._blocked || !!this._busy || !!this._confirmAction || this._confirming || this._workspaceTab !== "fields" || this._tab === "versions"; }
  get #hasOutstanding(): boolean { return this.#dirty || this._workflowOutstanding || this._busy === "saving" || this._busy === "publishing" || this._busy === "archiving"; }

  // Scoped to this mounted editor. Guard in-app links, explicit return/reload, and browser unload.
  #beforeUnload = (event: BeforeUnloadEvent) => {
    if (!this.#allowLeave && this.#hasOutstanding) { event.preventDefault(); event.returnValue = ""; }
  };
  #onNavigationLink = (event: MouseEvent) => {
    if (this.#allowLeave || !this.#hasOutstanding || event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const anchor = event.composedPath().find(node => node instanceof HTMLAnchorElement) as HTMLAnchorElement | undefined;
    if (!anchor || anchor.target && anchor.target !== "_self" || anchor.hasAttribute("download")) return;
    const url = new URL(anchor.href, location.href);
    if (url.origin !== location.origin || url.pathname === location.pathname) return;
    event.preventDefault(); event.stopImmediatePropagation();
    void this.#confirmLeave().then(confirmed => {
      if (!confirmed || !this.isConnected || !anchor.isConnected) return;
      this.#approvedNavigation(() => anchor.click());
    });
  };
  #navigation = (window as Window & { navigation?: EventTarget & { traverseTo?: (key: string) => unknown } }).navigation;
  #onHistoryNavigate = (event: Event) => {
    const nav = event as NavigationEvent;
    if (this.#allowLeave || !nav.cancelable || nav.navigationType !== "traverse" || nav.destination?.url === location.href || !this.#hasOutstanding) return;
    const key = nav.destination?.key;
    if (!key || !this.#navigation?.traverseTo) return;
    nav.preventDefault();
    void this.#confirmLeave().then(confirmed => {
      if (confirmed && this.isConnected) this.#approvedNavigation(() => this.#navigation?.traverseTo?.(key));
    });
  };

  #onKeyDown = (event: KeyboardEvent) => {
    if (event.target instanceof HTMLInputElement || event.target instanceof HTMLTextAreaElement || event.target instanceof HTMLSelectElement) return;
    if ((event.ctrlKey || event.metaKey) && event.key === "s") {
      event.preventDefault();
      if (this.#dirty && !this.#readOnly) void this.#write("save");
    } else if ((event.key === "Delete" || event.key === "Backspace") && this._selected && !this.#readOnly) {
      event.preventDefault();
      void this.#remove(this._selected);
    } else if (event.key === "Escape" && this._selected) {
      event.preventDefault();
      this._selected = "";
    }
  };

  override connectedCallback(): void {
    super.connectedCallback();
    window.addEventListener("beforeunload", this.#beforeUnload);
    document.addEventListener("click", this.#onNavigationLink, true);
    document.addEventListener("keydown", this.#onKeyDown);
    this.#navigation?.addEventListener("navigate", this.#onHistoryNavigate);
  }
  override willUpdate(): void {
    const scope = `${this.root}/${this.formId}`;
    if (this.#loadedScope === scope) return;
    this.#loadedScope = scope;
    this.#allowLeave = false;
    if (this.root && this.formId) void this.#load();
    else {
      this.#request?.abort();
      this.#clearDraft();
      this._busy = "";
      this._error = "Form not found.";
    }
  }
  override disconnectedCallback(): void {
    this.#request?.abort();
    this.#request = undefined;
    this.#loadedScope = "";
    this.#clearDraft();
    window.removeEventListener("beforeunload", this.#beforeUnload);
    document.removeEventListener("click", this.#onNavigationLink, true);
    document.removeEventListener("keydown", this.#onKeyDown);
    this.#navigation?.removeEventListener("navigate", this.#onHistoryNavigate);
    super.disconnectedCallback();
  }

  #approvedNavigation(navigate: () => unknown) {
    this.#allowLeave = true;
    try { navigate(); }
    finally { window.setTimeout(() => { this.#allowLeave = false; }, 1000); }
  }
  async #confirmLeave(): Promise<boolean> {
    if (!this.#hasOutstanding) return true;
    if (this._confirming || this._confirmAction) return false;
    this._confirming = true;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
        headline: "Discard unsaved changes?",
        content: this._busy === "saving" || this._busy === "publishing" || this._busy === "archiving"
          ? "A request is still in progress. Leaving may not cancel the server write."
          : this._workflowOutstanding ? "Unpublished workflow or form changes will be discarded. If a workflow write is in progress, leaving may not cancel the server write." : "Your unsaved form changes will be discarded. Published versions remain unchanged.",
        confirmLabel: "Discard changes", cancelLabel: "Cancel", color: "warning",
      } });
      return this.isConnected;
    } catch { return false; }
    finally { this._confirming = false; }
  }
  async #reload(): Promise<void> {
    if (await this.#confirmLeave() && this.isConnected) await this.#load();
  }
  #begin(): AbortController {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._error = "";
    this._notice = "";
    this._issues = [];
    return request;
  }
  #current(request: AbortController): boolean { return this.#request === request && !request.signal.aborted; }
  async #api(request: AbortController): Promise<InqivoFormsApi> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    request.signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoFormsApi(auth.getOpenApiConfiguration());
  }
  #accept(draft: FormDraft): void {
    if (draft.summary.id !== this.formId || draft.summary.siteRootKey !== this.root || draft.summary.revision < 1) throw new FormsError("failed");
    this._saved = draft;
    this._displayName = draft.summary.displayName;
    this._definition = structuredClone(draft.definition);
    if (!this._definition.fields.some(field => field.id === this._selected)) this._selected = "";
    this._blocked = false;
  }
  #clearHistory(): void {
    this.#historyRequest?.abort();
    this.#historyRequest = undefined;
    this._versions = [];
    this._version = undefined;
    this._versionTotal = 0;
    this._versionPage = 1;
    this._historyBusy = "";
    this._historyError = "";
  }
  #clearDraft(): void {
    this._saved = undefined;
    this._definition = undefined;
    this._displayName = "";
    this._selected = "";
    this._confirmAction = undefined;
    this.#clearHistory();
    this._tab = "builder";
    this._workspaceTab = "fields";
    this._workflowOutstanding = false;
    this._confirming = false;
  }
  async #load(): Promise<void> {
    const request = this.#begin();
    this._busy = "loading";
    this.#clearDraft();
    this._blocked = false;
    try {
      const api = await this.#api(request);
      const draft = await api.get(this.root, this.formId, request.signal);
      if (this.#current(request)) this.#accept(draft);
    } catch (error) {
      if (this.#current(request)) this._error = formsErrorMessage(error);
    } finally {
      if (this.#current(request)) this._busy = "";
    }
  }
  #setDefinition(definition: FormDefinition): void {
    if (this.#readOnly) return;
    this._definition = definition;
    this._issues = [];
    this._notice = "";
    this._error = "";
  }
  #settings(patch: Partial<Pick<FormDefinition, "submitLabel" | "successMessage">>): void {
    if (this._definition) this.#setDefinition({ ...this._definition, ...patch });
  }
  #setName(value: string): void {
    if (this.#readOnly) return;
    this._displayName = value;
    this._issues = [];
    this._notice = "";
    this._error = "";
  }
  #setFields(fields: FormField[]): void {
    if (this._definition) this.#setDefinition({ ...this._definition, fields });
  }
  #add(kind: FormFieldKind, beforeId?: string): void {
    if (this.#readOnly || !this._definition || this._definition.fields.length >= FIELD_LIMIT) return;
    const field = makeField(kind);
    const fields = insertField(this._definition.fields, field, beforeId);
    if (fields === this._definition.fields) return;
    this.#setFields(fields);
    this._selected = field.id;
  }
  #update(id: string, patch: Partial<Pick<FormField, "label" | "required" | "helpText" | "options">>): void {
    if (this._definition) this.#setFields(updateField(this._definition.fields, id, patch));
  }
  async #remove(id: string): Promise<void> {
    if (this.#readOnly || !this._definition) return;
    const definition = this._definition;
    this._confirming = true;
    let confirmed = false;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
        headline: "Remove field?", content: "Remove this field from the draft? Published versions are unchanged.",
        confirmLabel: "Remove field", cancelLabel: "Cancel", color: "danger",
      } });
      confirmed = true;
    } catch { /* Cancel is not an error. */ }
    finally { this._confirming = false; }
    if (!confirmed || !this.isConnected || this.#readOnly || this._definition !== definition) return;
    this.#setFields(definition.fields.filter(field => field.id !== id));
    this._selected = "";
  }
  #shift(id: string, delta: -1 | 1): void {
    if (this._definition) this.#setFields(shiftField(this._definition.fields, id, delta));
  }
  #dragStart(event: DragEvent, item: DragItem): void {
    if (this.#readOnly || !event.dataTransfer) { event.preventDefault(); return; }
    this.#drag = item;
    event.dataTransfer.effectAllowed = "kind" in item ? "copy" : "move";
    event.dataTransfer.setData("text/plain", "Inqivo field");
  }
  #dragOver(event: DragEvent, target: string): void {
    if (this.#readOnly || !this.#drag) return;
    event.preventDefault();
    if (event.dataTransfer) event.dataTransfer.dropEffect = "kind" in this.#drag ? "copy" : "move";
    this._dropTarget = target;
  }
  #dragEnd(): void { this.#drag = undefined; this._dropTarget = undefined; }
  #drop(event: DragEvent, beforeId?: string): void {
    if (!this.#drag || this.#readOnly || !this._definition) return;
    event.preventDefault();
    event.stopPropagation();
    const item = this.#drag;
    this.#dragEnd();
    if ("kind" in item) this.#add(item.kind, beforeId);
    else this.#setFields(moveField(this._definition.fields, item.id, beforeId));
  }
  #validate(publishing: boolean): boolean {
    if (!this._definition) return false;
    this._issues = validateForm(this._displayName, this._definition, publishing);
    this._error = this._issues.length ? "Check the form before continuing." : "";
    return !this._issues.length;
  }
  async #confirmOperation(operation: Confirmation): Promise<void> {
    if (this.#readOnly || this.#dirty || !this._saved || (operation === "publish" && !this.#validate(true))) return;
    const saved = this._saved;
    this._confirmAction = operation;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: operation === "publish" ? {
        headline: "Publish saved draft",
        content: "Create a new immutable published version of this form? The current published version will be replaced for new public submissions.",
        confirmLabel: "Publish version", cancelLabel: "Cancel", color: "warning",
      } : {
        headline: "Archive form",
        content: html`<p>Archive “${saved.summary.displayName}”? This prevents further editing and publication. Published versions and records are retained.</p><p>Archive cannot be undone in V1.</p>`,
        confirmLabel: "Archive form", cancelLabel: "Cancel", color: "danger",
      } });
      if (this.isConnected && this._saved === saved && this._confirmAction === operation) await this.#write(operation);
    } catch { /* Cancel is not an error. */ }
    finally { if (this._confirmAction === operation) this._confirmAction = undefined; }
  }
  async #write(operation: "save" | Confirmation): Promise<void> {
    if (!this._saved || !this._definition || this._busy || this.#archived || this._blocked || this._workspaceTab !== "fields" || this._tab === "versions") return;
    if (operation === "save" && (this._confirmAction || !this.#dirty)) return;
    if (operation !== "save" && (this._confirmAction !== operation || this.#dirty)) return;
    this._confirmAction = undefined;
    // Archiving never edits or validates the draft; an empty saved draft can also be archived.
    if (operation !== "archive" && !this.#validate(operation === "publish")) return;
    const revision = this._saved.summary.revision;
    const definition = this._definition;
    const name = this._displayName;
    const request = this.#begin();
    this._busy = operation === "save" ? "saving" : operation === "publish" ? "publishing" : "archiving";
    try {
      const api = await this.#api(request);
      const updated = operation === "save"
        ? await api.save(this.root, this.formId, revision, name, definition, request.signal)
        : operation === "publish"
          ? await api.publish(this.root, this.formId, revision, request.signal)
          : await api.archive(this.root, this.formId, revision, request.signal);
      if (!this.#current(request)) return;
      if (operation === "archive" && !updated.summary.archivedUtc) throw new FormsError("failed");
      this.#accept(updated);
      notifyFormsChanged(this.root);
      this._notice = operation === "save" ? "Draft saved. Published versions are unchanged."
        : operation === "archive" ? "Form archived. Published versions and history are retained."
          : `Version ${updated.summary.publishedVersionNumber} published.`;
    } catch (error) {
      if (this.#current(request)) {
        const kind = error instanceof FormsError ? error.kind : "failed";
        if (kind === "forbidden" || kind === "unauthorized" || kind === "notFound") {
          this.#clearDraft();
        } else if (kind === "conflict" || kind === "failed") {
          // A stale revision or ambiguous write is never automatically retried or overwritten.
          this._blocked = true;
        }
        this._issues = error instanceof FormsError ? error.issues : [];
        this._error = kind === "conflict" ? operation === "archive"
          ? "This form changed on the server or is already archived. Reload the latest draft before attempting to archive again."
          : "This form changed on the server or is archived. Your local changes are not saved. Reload the latest draft before editing again."
          : kind === "failed" ? "The write could not be confirmed. Reload the latest draft to check its state before retrying."
          : formsErrorMessage(error);
      }
    } finally {
      if (this.#current(request)) this._busy = "";
    }
  }

  #selectTab(tab: EditorTab): void {
    if (this._busy || this._confirmAction || this._confirming || !this._saved || tab === this._tab) return;
    this.#clearHistory();
    this._tab = tab;
    if (tab === "versions") void this.#loadHistory(1);
  }
  async #selectWorkspace(tab: "fields" | "records" | "workflows"): Promise<void> {
    if (this._busy || this._confirmAction || this._confirming || !this._saved || this._workspaceTab === tab) return;
    const scope = this.#loadedScope;
    if (this._workspaceTab === "workflows" && this._workflowOutstanding) {
      this._confirming = true;
      try {
        await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
          headline: "Leave workflow designer?", content: "Unpublished action changes will be discarded. If a workflow write is in progress, leaving may not cancel the server write.",
          confirmLabel: "Leave designer", cancelLabel: "Cancel", color: "warning",
        } });
      } catch { return; }
      finally { this._confirming = false; }
    }
    if (!this.isConnected || scope !== this.#loadedScope) return;
    this._workflowOutstanding = false;
    this.#clearHistory();
    this._tab = "builder";
    this._workspaceTab = tab;
  }
  #workflowChanged(event: Event) {
    this._workflowOutstanding = (event as CustomEvent<{ outstanding: boolean }>).detail.outstanding === true;
  }
  #beginHistory(busy: "list" | "snapshot"): AbortController {
    this.#historyRequest?.abort();
    const request = new AbortController();
    this.#historyRequest = request;
    this._historyBusy = busy;
    this._historyError = "";
    this._version = undefined;
    return request;
  }
  #historyCurrent(request: AbortController): boolean {
    return this.#historyRequest === request && !request.signal.aborted && this._tab === "versions";
  }
  #historyFailure(error: unknown): void {
    const kind = error instanceof FormsError ? error.kind : "failed";
    if (kind === "forbidden" || kind === "unauthorized") {
      // A newly denied read must not leave an old draft or snapshot visible.
      this.#clearDraft();
      this._error = formsErrorMessage(error);
      return;
    }
    this._historyError = kind === "notFound" ? "This published version is not available."
      : kind === "conflict" ? "This stored version could not be read. Refresh history or select another version."
        : "Unable to read version history. Refresh or try again.";
  }
  async #loadHistory(page: number): Promise<void> {
    if (!this._saved || this._tab !== "versions" || this._busy || page < 1 || page > 100_000) return;
    const request = this.#beginHistory("list");
    this._versions = [];
    this._versionTotal = 0;
    this._versionPage = page;
    try {
      const api = await this.#api(request);
      const result = await api.versions(this.root, this.formId, page, VERSION_PAGE_SIZE, request.signal);
      if (this.#historyCurrent(request)) {
        this._versions = result.items;
        this._versionTotal = result.total;
      }
    } catch (error) {
      if (this.#historyCurrent(request)) this.#historyFailure(error);
    } finally {
      if (this.#historyCurrent(request)) this._historyBusy = "";
    }
  }
  async #readVersion(summary: FormVersionSummary): Promise<void> {
    if (!this._saved || this._tab !== "versions" || this._busy || this._historyBusy === "list"
      || !this._versions.some(item => item.id === summary.id && item.number === summary.number)) return;
    const request = this.#beginHistory("snapshot");
    try {
      const api = await this.#api(request);
      const version = await api.version(this.root, this.formId, summary.number, request.signal);
      if (this.#historyCurrent(request)) {
        if (version.summary.number !== summary.number || version.summary.id !== summary.id) throw new FormsError("failed");
        this._version = version;
      }
    } catch (error) {
      if (this.#historyCurrent(request)) this.#historyFailure(error);
    } finally {
      if (this.#historyCurrent(request)) this._historyBusy = "";
    }
  }
  #renderHistory() {
    const version = this._version;
    const busy = !!this._historyBusy;
    return html`<div class="history" data-testid="inqivo-version-history">
      <uui-box headline="Published versions" class="history-list">
        <div class="history-head"><p class="muted">Immutable snapshots. New draft changes do not alter them.</p>
          <uui-button label="Refresh version history" look="secondary" ?disabled=${busy} @click=${() => void this.#loadHistory(1)}>Refresh</uui-button>
        </div>
        ${this._historyError ? html`<p role="alert" class="alert">${this._historyError}</p>` : nothing}
        ${this._historyBusy === "list" ? html`<p role="status"><uui-loader></uui-loader> Loading versions…</p>`
          : this._versions.length ? html`<ul class="version-list" aria-label="Published versions">
            ${this._versions.map(item => html`<li>
              <button type="button" class="version-row" aria-label=${"View version " + item.number}
                aria-pressed=${version?.summary.id === item.id ? "true" : "false"} @click=${() => void this.#readVersion(item)}>
                <strong>Version ${item.number}</strong>
                <span>${item.displayName}</span>
                <time datetime=${item.publishedUtc}>${dateFormatter.format(new Date(item.publishedUtc))}</time>
                ${item.number === this._saved?.summary.publishedVersionNumber ? html`<span class="status">Current at draft load</span>` : nothing}
              </button></li>`)}
            </ul>
            <footer class="history-head">
              <span>${(this._versionPage - 1) * VERSION_PAGE_SIZE + 1}–${Math.min(this._versionPage * VERSION_PAGE_SIZE, this._versionTotal)} of ${this._versionTotal}</span>
              <div class="actions">
                <uui-button label="Previous versions" look="secondary" ?disabled=${busy || this._versionPage === 1} @click=${() => void this.#loadHistory(this._versionPage - 1)}>Previous</uui-button>
                <uui-button label="Next versions" look="secondary" ?disabled=${busy || this._versionPage * VERSION_PAGE_SIZE >= this._versionTotal || this._versionPage >= 100_000} @click=${() => void this.#loadHistory(this._versionPage + 1)}>Next</uui-button>
              </div>
            </footer>`
          : !this._historyError ? html`<p role="status" class="empty-history">No published versions yet.</p>` : nothing}
      </uui-box>
      <uui-box headline=${version ? "Version " + version.summary.number + " · read-only" : "Version details"} class="history-detail" data-testid="inqivo-version-detail">
        ${this._historyBusy === "snapshot" ? html`<p role="status"><uui-loader></uui-loader> Loading version…</p>`
          : version ? html`<div class="snapshot-meta"><time datetime=${version.summary.publishedUtc}>${dateFormatter.format(new Date(version.summary.publishedUtc))}</time>
              <p class="muted">Published snapshot · read-only</p></div>
              ${renderFormPreview(version.summary.displayName, version.definition)}`
            : html`<p class="muted empty-history">Select a published version to inspect its saved definition.</p>`}
      </uui-box>
    </div>`;
  }
  #renderPalette() {
    return html`<uui-box headline="Field types" class="palette" data-testid="inqivo-field-palette">
      <p class="muted">Click or drag to add a field.</p>
      ${(["Inputs", "Choices"] as const).map(group => html`<h3>${group}</h3><div class="palette-grid">
        ${FIELD_TYPES.filter(type => type.group === group).map(type => html`<button class="palette-item" type="button" aria-label=${"Add " + type.label}
          ?disabled=${this.#readOnly || (this._definition?.fields.length ?? 0) >= FIELD_LIMIT}
          draggable=${this.#readOnly ? "false" : "true"} @dragstart=${(event: DragEvent) => this.#dragStart(event, { kind: type.kind })} @dragend=${() => this.#dragEnd()}
          @click=${() => this.#add(type.kind)}>${type.kind === "radio" ? html`<span class="radio-icon" aria-hidden="true"></span>` : html`<umb-icon name=${type.icon}></umb-icon>`}<span>${type.label}</span><span class="plus" aria-hidden="true">+</span></button>`)}
      </div>`)}
    </uui-box>`;
  }
  #renderCanvas(definition: FormDefinition) {
    return html`<uui-box headline="Form fields" class="canvas" data-testid="inqivo-field-canvas">
      <p class="muted">${definition.fields.length} / ${FIELD_LIMIT} fields</p>
      ${repeat(definition.fields, field => field.id, (field, index) => html`
        <div class="field-card ${field.id === this._selected ? "selected" : ""} ${this._dropTarget === field.id ? "drop-active" : ""}" data-testid="inqivo-field-card"
          @dragover=${(event: DragEvent) => this.#dragOver(event, field.id)} @drop=${(event: DragEvent) => this.#drop(event, field.id)}>
          <button class="handle" type="button" title="Drag to reorder" aria-label=${"Drag field " + (index + 1)} draggable=${this.#readOnly ? "false" : "true"}
            ?disabled=${this.#readOnly} @dragstart=${(event: DragEvent) => this.#dragStart(event, { id: field.id })} @dragend=${() => this.#dragEnd()}>⠿</button>
          <button type="button" class="field-select" aria-pressed=${field.id === this._selected ? "true" : "false"}
            @click=${() => this._selected = field.id}>
            <span class="field-head">${field.kind === "radio" ? html`<span class="radio-icon card-icon" aria-hidden="true"></span>` : html`<umb-icon class="card-icon" name=${kindIcon(field.kind)}></umb-icon>`}<strong>${field.label || "Untitled field"}${field.required ? html` <span class="required" aria-label="required">*</span>` : nothing}</strong></span>
            <small>${kindName(field.kind)}${isChoice(field.kind) ? ` · ${field.options.length} options` : ""}</small>
          </button>
          <div class="reorder">
            <button type="button" title="Move up" aria-label=${"Move field " + (index + 1) + " up"} ?disabled=${this.#readOnly || index === 0} @click=${() => this.#shift(field.id, -1)}>↑</button>
            <button type="button" title="Move down" aria-label=${"Move field " + (index + 1) + " down"} ?disabled=${this.#readOnly || index === definition.fields.length - 1} @click=${() => this.#shift(field.id, 1)}>↓</button>
          </div>
        </div>`)}
      <div data-testid="inqivo-field-drop" class="drop-zone ${this._dropTarget === "end" ? "drop-active" : ""}"
        @dragover=${(event: DragEvent) => this.#dragOver(event, "end")} @drop=${(event: DragEvent) => this.#drop(event)}>
        ${definition.fields.length ? "Drop a field here to add it to the end" : "Choose a field type or drop it here to get started."}
      </div>
    </uui-box>`;
  }
  #renderProperties(definition: FormDefinition) {
    const field = definition.fields.find(item => item.id === this._selected);
    return html`<uui-box headline=${field ? "Field settings" : "Form settings"} class="properties" data-testid="inqivo-editor-properties">
      ${field ? html`
        <button type="button" class="text-button" @click=${() => this._selected = ""}>← Form settings</button>
        <p class="muted">${kindName(field.kind)}</p>
        <div class="control"><label for="field-label">Field label</label><input id="field-label" maxlength=${LABEL_LIMIT} .value=${field.label} ?disabled=${this.#readOnly}
          @input=${(e: Event) => this.#update(field.id, { label: (e.target as HTMLInputElement).value })}></div>
        <label class="check"><input type="checkbox" .checked=${field.required} ?disabled=${this.#readOnly}
          @change=${(e: Event) => this.#update(field.id, { required: (e.target as HTMLInputElement).checked })}> Required field</label>
        <div class="control"><label for="field-help">Help text</label><textarea id="field-help" rows="3" maxlength=${HELP_LIMIT} .value=${field.helpText} ?disabled=${this.#readOnly}
          @input=${(e: Event) => this.#update(field.id, { helpText: (e.target as HTMLTextAreaElement).value })}></textarea></div>
        ${isChoice(field.kind) ? html`<div class="control"><h3>Options</h3>
          ${repeat(field.options, option => option.id, (option, index) => html`<div class="option">
            <input aria-label=${"Option " + (index + 1)} maxlength=${LABEL_LIMIT} .value=${option.label} ?disabled=${this.#readOnly}
              @input=${(e: Event) => this.#update(field.id, { options: field.options.map(item => item.id === option.id ? { ...item, label: (e.target as HTMLInputElement).value } : item) })}>
            <button type="button" aria-label=${"Remove option " + (index + 1)} title="Remove option" ?disabled=${this.#readOnly || field.options.length <= 1}
              @click=${() => this.#update(field.id, { options: field.options.filter(item => item.id !== option.id) })}>×</button>
          </div>`)}
          <uui-button label="Add option" look="secondary" ?disabled=${this.#readOnly || field.options.length >= OPTION_LIMIT} @click=${() => this.#update(field.id, { options: appendOption(field.options) })}>Add option</uui-button>
        </div>` : nothing}
        <uui-button label="Remove field" look="secondary" color="danger" ?disabled=${this.#readOnly} @click=${() => void this.#remove(field.id)}>Remove field</uui-button>
      ` : html`
        <div class="control"><label for="display-name">Form name</label><input id="display-name" maxlength=${LABEL_LIMIT} .value=${this._displayName} ?disabled=${this.#readOnly}
          @input=${(e: Event) => this.#setName((e.target as HTMLInputElement).value)}></div>
        <div class="control"><label for="submit-label">Submit button label</label><input id="submit-label" maxlength=${LABEL_LIMIT} .value=${definition.submitLabel} ?disabled=${this.#readOnly}
          @input=${(e: Event) => this.#settings({ submitLabel: (e.target as HTMLInputElement).value })}></div>
        <div class="control"><label for="success-message">Success message</label><textarea rows="4" id="success-message" maxlength=${HELP_LIMIT} .value=${definition.successMessage} ?disabled=${this.#readOnly}
          @input=${(e: Event) => this.#settings({ successMessage: (e.target as HTMLTextAreaElement).value })}></textarea></div>
      `}
    </uui-box>`;
  }
  override render() {
    const draft = this._saved;
    const definition = this._definition;
    return html`<main data-testid="inqivo-form-editor" aria-label="Form Studio">
      <div class="breadcrumb"><a class="text-button" href=${formsBasePath()}>← Back to forms</a><span>${this.siteName}</span></div>
      <header>
        <div class="title"><h1>${this._displayName || "Form Studio"}</h1>
          ${draft ? html`<div class="metadata"><span class="status">${this.#archived ? "Archived" : draft.summary.publishedVersionNumber ? `Published v${draft.summary.publishedVersionNumber}` : "Draft"}</span>
            <span>Revision ${draft.summary.revision}</span>${this.#dirty ? html`<strong class="dirty" data-testid="inqivo-unsaved">Unsaved changes</strong>` : nothing}</div>` : nothing}</div>
        ${draft && this._workspaceTab === "fields" ? html`<div class="actions">
          <uui-button label="Reload latest draft" look="secondary" ?disabled=${!!this._busy || this._confirming || !!this._confirmAction} @click=${() => void this.#reload()}>Reload</uui-button>
          <uui-button label="Save draft" look="secondary" ?disabled=${this.#readOnly || !this.#dirty} @click=${() => void this.#write("save")}>${this._busy === "saving" ? "Saving…" : "Save draft"}</uui-button>
          <uui-button label="Publish" look="primary" color="positive" ?disabled=${this.#readOnly || this.#dirty} @click=${() => void this.#confirmOperation("publish")}>${this._busy === "publishing" ? "Publishing…" : "Publish"}</uui-button>
          ${!this.#archived ? html`<uui-button label="Archive form" look="secondary" color="danger" ?disabled=${this.#readOnly || this.#dirty} @click=${() => void this.#confirmOperation("archive")}>${this._busy === "archiving" ? "Archiving…" : "Archive"}</uui-button>` : nothing}
        </div>` : nothing}
      </header>
      ${this._busy === "loading" ? html`<p role="status"><uui-loader></uui-loader> Loading form…</p>` : nothing}
      ${this._error ? html`<div class="alert" role="alert"><strong>${this._error}</strong>
        ${this._issues.length ? html`<ul>${this._issues.slice(0, 20).map(issue => html`<li>${issueMessage(issue)}</li>`)}</ul>` : nothing}
        ${!draft && !this._busy ? html`<uui-button label="Retry loading form" look="secondary" @click=${() => void this.#load()}>Retry</uui-button>` : nothing}
      </div>` : nothing}
      ${this._notice ? html`<p class="notice" role="status">${this._notice}</p>` : nothing}
      ${this.#archived ? html`<p class="notice" role="status">This form is archived. The saved definition is read-only.</p>` : nothing}
      ${draft && definition ? html`<nav class="tabs" aria-label="Form workspace" data-testid="inqivo-form-tabs">
        <button type="button" aria-pressed=${this._workspaceTab === "fields" ? "true" : "false"} ?disabled=${!!this._busy || !!this._confirmAction || this._confirming}
          @click=${() => void this.#selectWorkspace("fields")}>Form fields</button>
        <button type="button" aria-pressed=${this._workspaceTab === "records" ? "true" : "false"} ?disabled=${!!this._busy || !!this._confirmAction || this._confirming}
          @click=${() => void this.#selectWorkspace("records")}>Records</button>
        <button type="button" aria-pressed=${this._workspaceTab === "workflows" ? "true" : "false"} ?disabled=${!!this._busy || !!this._confirmAction || this._confirming}
          @click=${() => void this.#selectWorkspace("workflows")}>Workflows</button>
      </nav>
      ${this._workspaceTab === "records" ? html`<umbfy-inqivo-submissions .root=${this.root} .formId=${this.formId} .formName=${draft.summary.displayName}></umbfy-inqivo-submissions>` : this._workspaceTab === "workflows" ? html`<umbfy-inqivo-workflows .root=${this.root} .formId=${this.formId} @umbfy-inqivo-workflow-outstanding-changed=${(event: Event) => this.#workflowChanged(event)}></umbfy-inqivo-workflows>` : html`<nav class="field-tools" aria-label="Form field tools">
        ${(["builder", "preview", "versions"] as const).map(tab => html`<button type="button"
          aria-pressed=${this._tab === tab ? "true" : "false"} ?disabled=${!!this._busy || !!this._confirmAction || this._confirming}
          @click=${() => this.#selectTab(tab)}>${tab === "builder" ? "Builder" : tab === "preview" ? "Preview" : "Versions"}</button>`)}
      </nav>
      ${this._tab === "builder" ? html`<div class="workspace">${this.#renderPalette()}${this.#renderCanvas(definition)}${this.#renderProperties(definition)}</div>`
        : this._tab === "preview" ? html`<uui-box>${renderFormPreview(this._displayName, definition)}</uui-box>` : this.#renderHistory()}
      ${this.#dirty ? html`<p class="muted">Save the draft before publishing or archiving.</p>` : nothing}`}` : nothing}
    </main>`;
  }

  static override styles = [UmbTextStyles, css`
    :host { display: block; width: 100%; min-width: 0; flex: 1 1 auto; container-type: inline-size; color: var(--uui-color-text); }
    main { width: 100%; box-sizing: border-box; padding: var(--uui-size-layout-1); display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--uui-size-space-4); }
    header, .breadcrumb, .metadata, .actions { display: flex; flex-wrap: wrap; align-items: center; gap: var(--uui-size-space-3); }
    header { justify-content: space-between; align-items: flex-start; }
    .title { min-width: 0; overflow-wrap: anywhere; }
    h1, h2, h3, p { margin: 0; }
    .metadata, .breadcrumb, .muted, small { color: var(--uui-color-text-alt); }
    .metadata { margin-top: var(--uui-size-space-2); }
    .status { background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 16px; padding: 3px 9px; }
    .dirty { color: var(--uui-color-text); border-bottom: 2px solid var(--uui-color-warning); }
    button, input, select, textarea { font: inherit; color: var(--uui-color-text); }
    button { cursor: pointer; }
    button:disabled { opacity: .5; cursor: not-allowed; }
    a:focus-visible, button:focus-visible, input:focus-visible, textarea:focus-visible, select:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .text-button { padding: 5px 0; border: 0; background: transparent; text-decoration: underline; color: var(--uui-color-interactive); font-weight: 600; }
    .tabs { display: flex; flex-wrap: wrap; gap: var(--uui-size-space-2); border-bottom: 1px solid var(--uui-color-divider); }
    .tabs button { padding: 10px 20px; border: 0; background: transparent; border-bottom: 3px solid transparent; font-weight: 600; }
    .tabs button[aria-pressed="true"] { border-bottom-color: var(--uui-color-current-contrast, var(--uui-color-interactive)); color: var(--uui-color-interactive); }
    .field-tools { display:flex; align-items:center; gap:8px; flex-wrap:wrap; }
    .field-tools button { border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); padding:6px 12px; background:var(--uui-color-surface); }
    .field-tools button[aria-pressed="true"] { color:var(--uui-color-interactive); border-color:var(--uui-color-interactive); font-weight:600; }
    .workspace { display: grid; grid-template-columns: minmax(170px, 210px) minmax(0, 1fr) minmax(230px, 290px); gap: var(--uui-size-space-4); align-items: start; }
    uui-box { min-width: 0; }
    h3 { font-size: var(--uui-type-small-size); margin: 15px 0 8px; }
    .palette-grid { display: grid; gap: 5px; }
    .palette-item { min-width: 0; display: flex; gap: 9px; align-items: center; text-align: left; background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); padding: 7px 9px; }
    .palette-item:hover:not(:disabled) { border-color: var(--uui-color-interactive); background: var(--uui-color-surface-emphasis); }
    .palette-item umb-icon { flex: none; font-size: 18px; }
    .radio-icon { display: inline-grid; place-items: center; width: 18px; height: 18px; flex: none; box-sizing: border-box; border: 1.5px solid currentColor; border-radius: 50%; }
    .radio-icon::after { content: ""; width: 8px; height: 8px; background: currentColor; border-radius: 50%; }
    .plus { margin-left: auto; font-weight: 700; }
    .canvas > .muted { margin-bottom: 12px; }
    .field-card { display: flex; gap: 6px; align-items: center; min-width: 0; margin: 10px 0; padding: 9px; border: 1px solid var(--uui-color-border); background: var(--uui-color-surface); border-radius: var(--uui-border-radius); }
    .field-card.selected { border: 2px solid var(--uui-color-focus); padding: 8px; }
    .field-card.drop-active, .drop-zone.drop-active { box-shadow: 0 -3px 0 var(--uui-color-interactive); background: var(--uui-color-surface-emphasis); }
    .handle, .reorder button, .option button { background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 4px; width: 30px; height: 32px; flex: none; font-size: 16px; }
    .handle { cursor: grab; border-color: transparent; }
    .field-select { border: 0; padding: 5px; background: transparent; text-align: left; flex: 1; min-width: 0; overflow-wrap: anywhere; }
    .field-head { display: flex; align-items: center; gap: 6px; }
    .card-icon { flex: none; font-size: 15px; color: var(--uui-color-text-alt); }
    .card-icon.radio-icon { width: 15px; height: 15px; }
    .field-select strong, .field-select small { display: block; }
    .field-select small { margin-top: 3px; padding-left: 21px; }
    .required { color: var(--uui-color-danger); }
    .reorder { display: flex; gap: 3px; }
    .drop-zone { border: 1px dashed var(--uui-color-border-emphasis); border-radius: 7px; padding: 20px 10px; text-align: center; color: var(--uui-color-text-alt); overflow-wrap: anywhere; }
    .control { display: grid; gap: 6px; margin: 12px 0; min-width: 0; }
    .control > label, .preview-field > label, .preview-field legend { font-weight: 600; }
    input:not([type="checkbox"]):not([type="radio"]), select, textarea { width: 100%; box-sizing: border-box; min-width: 0; background: var(--uui-color-surface); color: var(--uui-color-text); border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); padding: 9px; }
    textarea { resize: vertical; }
    .check { display: flex; align-items: center; gap: 7px; min-width: 0; overflow-wrap: anywhere; }
    .check input { flex: none; accent-color: var(--uui-color-interactive); }
    .option { display: flex; align-items: center; gap: 4px; min-width: 0; }
    .preview { max-width: 720px; display: grid; gap: var(--uui-size-space-4); margin: 0 auto; padding: var(--uui-size-space-4); }
    .preview-head, .preview-field { display: grid; gap: 8px; min-width: 0; overflow-wrap: anywhere; }
    fieldset.preview-field { border: 0; padding: 0; margin: 0; }
    .preview-field input:disabled, .preview-field select:disabled, .preview-field textarea:disabled { opacity: 1; background: var(--uui-color-surface); }
    .primary { padding: 10px 16px; border: 0; border-radius: var(--uui-border-radius); background: var(--uui-color-positive); color: var(--uui-color-positive-contrast); justify-self: start; }
    .success-preview { background: var(--uui-color-surface-alt); padding: 12px; border-radius: var(--uui-border-radius); overflow-wrap: anywhere; }
    .success-preview p { margin-top: 6px; }
    .alert, .notice { background: var(--uui-color-surface); border-left: 4px solid var(--uui-color-danger); padding: var(--uui-size-space-4); overflow-wrap: anywhere; }
    .alert ul { margin-bottom: 0; }
    .notice { border-color: var(--uui-color-positive); }
    .history { display: grid; grid-template-columns: minmax(240px, 340px) minmax(0, 1fr); gap: var(--uui-size-space-4); align-items: start; }
    .history-head { display: flex; gap: var(--uui-size-space-3); flex-wrap: wrap; justify-content: space-between; align-items: center; }
    .version-list { list-style: none; padding: 0; display: grid; gap: 7px; }
    .version-row { display: grid; text-align: left; width: 100%; min-width: 0; gap: 5px; padding: 11px; border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); background: var(--uui-color-surface); overflow-wrap: anywhere; }
    .version-row:hover, .version-row[aria-pressed="true"] { border-color: var(--uui-color-interactive); background: var(--uui-color-surface-emphasis); }
    .version-row[aria-pressed="true"] { outline: 1px solid var(--uui-color-interactive); }
    .version-row time, .snapshot-meta time { color: var(--uui-color-text-alt); font-size: var(--uui-type-small-size); }
    .version-row .status { justify-self: start; white-space: normal; }
    .snapshot-meta { display: grid; gap: 6px; padding-bottom: 12px; border-bottom: 1px solid var(--uui-color-border); overflow-wrap: anywhere; }
    .empty-history { padding: 24px 0; overflow-wrap: anywhere; }
    @container (max-width: 720px) { .history { grid-template-columns: minmax(0, 1fr); } }
    @container (max-width: 880px) { .workspace { grid-template-columns: minmax(160px, 205px) minmax(0, 1fr); } .properties { grid-column: 1 / -1; } }
    @container (max-width: 540px) { .workspace { grid-template-columns: minmax(0, 1fr); } .properties { grid-column: auto; } .palette-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
  `];
}

declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-form-editor": InqivoFormEditorElement; } }
export default InqivoFormEditorElement;
