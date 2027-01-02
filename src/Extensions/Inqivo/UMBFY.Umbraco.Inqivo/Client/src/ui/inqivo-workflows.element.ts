import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, property, nothing, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoWorkflowsApi, workflowError, type WorkflowAction, type WorkflowDesigner } from "../api/inqivo-workflows.js";
import { shiftWorkflowAction, validWorkflow, workflowActionName, workflowDirty, WORKFLOW_ACTION_LIMIT } from "../builder/workflow-builder.model.js";
import { INQIVO_WORKFLOW_ACTION_MODAL } from "./inqivo-workflow-action.modal.token.js";
import "./inqivo-workflow-history.element.js";

export const WORKFLOW_OUTSTANDING_CHANGED = "umbfy-inqivo-workflow-outstanding-changed";

@customElement("umbfy-inqivo-workflows")
export class InqivoWorkflowsElement extends UmbLitElement {
  @property({ attribute: false }) root = "";
  @property({ attribute: false }) formId = "";
  @state() private _snapshot?: WorkflowDesigner;
  @state() private _actions: WorkflowAction[] = [];
  @state() private _busy: "" | "loading" | "publishing" = "loading";
  @state() private _modalOpen = false;
  @state() private _blocked = false;
  @state() private _notice = "";
  @state() private _error = "";
  @state() private _historyOpen = false;
  #scope = "";
  #owner?: AbortController;
  #request?: AbortController;
  #lastOutstanding = false;

  get #dirty() { return !!this._snapshot && workflowDirty(this._actions, this._snapshot.actions); }
  get #ready() {
    return !!this._snapshot?.canManage && !this._snapshot.configurationLocked && !!this._snapshot.formVersionId && !this._snapshot.archived
      && !this._blocked && !this._busy && !this._modalOpen;
  }
  override willUpdate(): void {
    const scope = `${this.root}/${this.formId}`;
    if (scope === this.#scope) return;
    this.#scope = scope;
    this._historyOpen = false;
    void this.#load();
  }
  override updated(): void {
    const outstanding = this.#dirty || this._busy === "publishing" || this._modalOpen;
    if (outstanding !== this.#lastOutstanding) {
      this.#lastOutstanding = outstanding;
      this.dispatchEvent(new CustomEvent(WORKFLOW_OUTSTANDING_CHANGED, { detail: { outstanding }, bubbles: true, composed: true }));
    }
  }
  override disconnectedCallback(): void {
    this.#scope = "";
    this.#owner?.abort();
    this.#request?.abort();
    this._snapshot = undefined;
    this._actions = [];
    this.#lastOutstanding = false;
    super.disconnectedCallback();
  }

  #current(request: AbortController): boolean {
    return this.isConnected && this.#request === request && !request.signal.aborted && !this.#owner?.signal.aborted
      && this.#scope === `${this.root}/${this.formId}`;
  }
  async #api(request: AbortController) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    request.signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoWorkflowsApi(auth.getOpenApiConfiguration());
  }
  async #load(notice = "") {
    this.#request?.abort(); this.#owner?.abort();
    const request = new AbortController();
    this.#owner = new AbortController();
    this.#request = request;
    this._snapshot = undefined;
    this._actions = [];
    this._modalOpen = false;
    this._blocked = false;
    this._error = "";
    this._notice = "";
    this._busy = "loading";
    if (!this.root || !this.formId) { this._busy = ""; this._error = "Form not found."; return; }
    try {
      const api = await this.#api(request);
      const snapshot = await api.get(this.root, this.formId, request.signal);
      if (!this.#current(request)) return;
      if (snapshot.formId.toLowerCase() !== this.formId.toLowerCase() || snapshot.siteRootKey.toLowerCase() !== this.root.toLowerCase()
        || typeof snapshot.configurationLocked !== "boolean" || typeof snapshot.paidActionsRestricted !== "boolean" || typeof snapshot.deliveryEnabled !== "boolean" || typeof snapshot.leadAutomationEnabled !== "boolean" || typeof snapshot.webhookDeliveryEnabled !== "boolean" || !Array.isArray(snapshot.actions) || !Array.isArray(snapshot.fields) || !Array.isArray(snapshot.providers)) throw new FormsError("failed");
      this._snapshot = snapshot;
      this._actions = structuredClone(snapshot.actions);
      this._notice = notice;
    } catch (error) {
      if (this.#current(request)) this._error = workflowError(error);
    } finally {
      if (this.#current(request)) this._busy = "";
    }
  }
  async #reload() {
    if (this._busy || this._modalOpen) return;
    const owner = this.#owner;
    if (this.#dirty) {
      this._modalOpen = true;
      try {
        await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
          headline: "Discard workflow changes?", content: "Reload the saved workflow and discard your unpublished action changes?",
          confirmLabel: "Discard changes", cancelLabel: "Cancel", color: "warning",
        } });
      } catch { return; }
      finally { if (this.#owner === owner) this._modalOpen = false; }
    }
    if (this.isConnected && this.#owner === owner && !owner?.signal.aborted) await this.#load();
  }
  #setActions(actions: WorkflowAction[]) {
    this._actions = actions;
    this._notice = "";
    this._error = "";
  }
  async #edit(action?: WorkflowAction) {
    const snapshot = this._snapshot, owner = this.#owner;
    if (!snapshot || !owner || !this.#ready || (!action && this._actions.length >= WORKFLOW_ACTION_LIMIT)) return;
    this._modalOpen = true;
    try {
      const result = await umbOpenModal(this, INQIVO_WORKFLOW_ACTION_MODAL, { data: {
        action: action ? structuredClone(action) : undefined, fields: structuredClone(snapshot.fields),
        providers: structuredClone(snapshot.providers), ownerSignal: owner.signal,
      } });
      if (!this.isConnected || owner.signal.aborted || owner !== this.#owner || this._snapshot !== snapshot || !result?.action) return;
      if (!validWorkflow([result.action], snapshot.providers, snapshot.fields)) return;
      if (action && result.action.id === action.id) this.#setActions(this._actions.map(item => item.id === action.id ? result.action : item));
      else if (!action && this._actions.length < WORKFLOW_ACTION_LIMIT && !this._actions.some(item => item.id === result.action.id))
        this.#setActions([...this._actions, result.action]);
    } catch { /* Cancel leaves the local workflow unchanged. */ }
    finally { if (this.#owner === owner) this._modalOpen = false; }
  }
  async #remove(action: WorkflowAction) {
    const owner = this.#owner, snapshot = this._snapshot;
    if (!this.#ready || !owner || !snapshot) return;
    this._modalOpen = true;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
        headline: "Remove workflow action?", content: html`Remove “${workflowActionName(action.providerAlias)}” from this draft? Previously published configurations and queued records remain unchanged.`,
        confirmLabel: "Remove action", cancelLabel: "Cancel", color: "danger",
      } });
      if (this.isConnected && this.#owner === owner && !owner.signal.aborted && this._snapshot === snapshot)
        this.#setActions(this._actions.filter(item => item.id !== action.id));
    } catch { /* Cancel leaves configuration unchanged. */ }
    finally { if (this.#owner === owner) this._modalOpen = false; }
  }
  #move(action: WorkflowAction, direction: -1 | 1) {
    if (this.#ready) this.#setActions(shiftWorkflowAction(this._actions, action.id, direction));
  }
  async #publish(disable = false) {
    const snapshot = this._snapshot, owner = this.#owner;
    if (!snapshot?.formVersionId || !owner || !this.#ready || (!disable && !this.#dirty)) return;
    const actions = disable ? [] : structuredClone(this._actions);
    if (!validWorkflow(actions, snapshot.providers, snapshot.fields)) {
      this._error = "Check the action field mappings before publishing."; return;
    }
    this._modalOpen = true;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
        headline: actions.length ? "Publish workflow?" : "Disable workflow?",
        content: actions.length
          ? html`<p>Publish an immutable workflow version for form version ${snapshot.formVersionNumber}?</p><p>New submissions will create pending execution records. Email and lead automation require explicit host configuration. Unavailable actions remain queued. Existing execution records are unchanged.</p>`
          : html`<p>Publish an empty workflow version? Future submissions will no longer enqueue workflow actions.</p><p>Previously queued records and historical configurations remain unchanged.</p>`,
        confirmLabel: actions.length ? "Publish workflow" : "Disable workflow", cancelLabel: "Cancel", color: "warning",
      } });
    } catch { return; }
    finally { if (this.#owner === owner) this._modalOpen = false; }
    if (!this.isConnected || this.#owner !== owner || owner.signal.aborted || this._snapshot !== snapshot) return;
    const request = new AbortController();
    this.#request?.abort(); this.#request = request;
    this._busy = "publishing";
    this._error = "";
    this._notice = "";
    try {
      const api = await this.#api(request);
      const version = await api.publish(this.root, this.formId, snapshot.formVersionId, snapshot.latestWorkflowVersion, actions, request.signal);
      if (!this.#current(request)) return;
      if (version.formVersionId !== snapshot.formVersionId || version.versionNumber !== snapshot.latestWorkflowVersion + 1) throw new FormsError("failed");
      await this.#load(actions.length ? `Workflow v${version.versionNumber} published.`
        : `Workflow v${version.versionNumber} disabled for future submissions.`);
    } catch (error) {
      if (!this.#current(request)) return;
      this._error = workflowError(error);
      const kind = error instanceof FormsError ? error.kind : "failed";
      if (kind === "unauthorized" || kind === "forbidden") {
        this._snapshot = undefined;
        this._actions = [];
      }
      this._blocked = kind !== "invalid";
    } finally { if (this.#current(request)) this._busy = ""; }
  }

  #status(snapshot: WorkflowDesigner): string {
    if (snapshot.configurationLocked) return "Pro licence required";
    if (!snapshot.formVersionId) return "Form not published";
    if (!snapshot.hasCurrentConfiguration) return snapshot.latestWorkflowVersion ? "New form version — configure again" : "Not configured";
    return snapshot.actions.length ? `Configured v${snapshot.latestWorkflowVersion}` : `Disabled v${snapshot.latestWorkflowVersion}`;
  }

  override render() {
    const snapshot = this._snapshot;
    const canEdit = this.#ready;
    const valid = snapshot && validWorkflow(this._actions, snapshot.providers, snapshot.fields);
    return html`<section data-testid="inqivo-workflow-designer" aria-label="Workflow workspace">
      <nav class="views" aria-label="Workflow views">
        <button type="button" aria-pressed=${!this._historyOpen ? "true" : "false"} ?disabled=${!!this._busy || this._modalOpen} @click=${() => { this._historyOpen = false; }}>Designer</button>
        <button type="button" aria-pressed=${this._historyOpen ? "true" : "false"} ?disabled=${!!this._busy || this._modalOpen} @click=${() => { this._historyOpen = true; }}>Execution history</button>
      </nav>
      <div class="designer" ?hidden=${this._historyOpen}>
      <header>
        <div><h2>Workflow</h2>
          ${snapshot ? html`<div class="metadata"><span class="status">${this.#status(snapshot)}</span>
            ${snapshot.formVersionNumber ? html`<span>Form publication v${snapshot.formVersionNumber}</span>` : nothing}
            ${this.#dirty ? html`<strong class="dirty">Unpublished workflow changes</strong>` : nothing}</div>` : nothing}
        </div>
        <div class="actions">
          <uui-button label="Refresh workflow" look="secondary" ?disabled=${!!this._busy || this._modalOpen} @click=${() => void this.#reload()}>Refresh</uui-button>
          ${snapshot?.canManage && snapshot.formVersionId && !snapshot.archived ? html`
            ${snapshot.hasCurrentConfiguration && snapshot.actions.length ? html`<uui-button label="Disable workflow" look="secondary" color="danger"
              ?disabled=${!canEdit} @click=${() => void this.#publish(true)}>Disable</uui-button>` : nothing}
            <uui-button label="Publish workflow" look="primary" color="positive" ?disabled=${!canEdit || !this.#dirty || !valid} @click=${() => void this.#publish()}>
              ${this._busy === "publishing" ? "Publishing…" : "Publish workflow"}</uui-button>` : nothing}
        </div>
      </header>
      ${this._error ? html`<p role="alert" class="alert">${this._error}</p>` : nothing}
      ${this._notice ? html`<p role="status" class="notice">${this._notice}</p>` : nothing}
      ${this._busy === "loading" ? html`<p role="status"><uui-loader></uui-loader> Loading workflow…</p>` : nothing}
      ${snapshot ? html`
        ${snapshot.paidActionsRestricted ? html`<p class="notice">Standard email workflows are available without Pro. Advanced workflow actions require their applicable paid licence. Unavailable actions remain queued.</p>` : nothing}
        <p class="notice">${snapshot.deliveryEnabled ? "Email delivery enabled." : "Delivery disabled."} ${!snapshot.paidActionsRestricted ? html`${snapshot.leadAutomationEnabled ? "Lead automation enabled." : "Lead automation disabled."} ${snapshot.webhookDeliveryEnabled ? "Webhook delivery enabled." : "Webhook delivery disabled."}` : nothing} Unavailable actions remain queued.</p>
        ${!snapshot.canManage && !snapshot.configurationLocked ? html`<p class="muted">You have view-only workflow access.</p>` : nothing}
        ${snapshot.archived ? html`<p class="muted">Archived forms are read-only.</p>` : nothing}
        ${snapshot.configurationLocked ? html`<uui-box><p role="status">This workflow contains unavailable or restricted configuration. Existing actions and history are retained. Restore the applicable licence and refresh to view or edit the configuration.</p></uui-box>`
          : !snapshot.formVersionId ? html`<uui-box><p>Publish the form fields before configuring its workflow.</p></uui-box>` : html`
          ${snapshot.latestWorkflowVersion && !snapshot.hasCurrentConfiguration ? html`<p class="muted">The previous workflow belongs to an earlier form publication. It is not inherited; configure a new version using the current published fields.</p>` : nothing}
          <div class="flow">
            <uui-box class="trigger"><div class="action-row"><uui-icon name="icon-document"></uui-icon><div><strong>On form submission</strong><p class="muted">Trigger</p></div></div></uui-box>
            ${repeat(this._actions, action => action.id, (action, index) => html`
              <div class="connector" aria-hidden="true"></div>
              <uui-box data-testid="inqivo-workflow-action">
                <div class="action-row">
                  <div class="action-name"><strong>${workflowActionName(action.providerAlias)}</strong>
                    <p class="muted">${action.bindings.length ? action.bindings.map(binding => `${binding.name}: ${snapshot.fields.find(field => field.id === binding.fieldId)?.label ?? "Unavailable field"}`).join(" · ") : "No field mappings"}</p>
                  </div>
                  ${snapshot.canManage && !snapshot.archived ? html`<div class="actions">
                    <uui-button label="Move action up" look="secondary" ?disabled=${!canEdit || index === 0} @click=${() => this.#move(action, -1)}><uui-icon name="icon-arrow-up"></uui-icon></uui-button>
                    <uui-button label="Move action down" look="secondary" ?disabled=${!canEdit || index === this._actions.length - 1} @click=${() => this.#move(action, 1)}><uui-icon name="icon-arrow-down"></uui-icon></uui-button>
                    <uui-button label="Edit action" look="secondary" ?disabled=${!canEdit} @click=${() => void this.#edit(action)}>Edit</uui-button>
                    <uui-button label="Remove action" look="secondary" color="danger" ?disabled=${!canEdit} @click=${() => void this.#remove(action)}>Remove</uui-button>
                  </div>` : nothing}
                </div>
              </uui-box>`)}
            ${snapshot.canManage && !snapshot.archived ? html`<div class="connector" aria-hidden="true"></div>
              <uui-button label="Add workflow action" look="secondary" ?disabled=${!canEdit || this._actions.length >= WORKFLOW_ACTION_LIMIT || !snapshot.providers.length}
                @click=${() => void this.#edit()}>Add action</uui-button>` : nothing}
            ${!this._actions.length ? html`<p class="muted">No actions configured.</p>` : nothing}
          </div>`}
      ` : nothing}
      </div>
      ${this._historyOpen ? html`<umbfy-inqivo-workflow-history .root=${this.root} .formId=${this.formId}></umbfy-inqivo-workflow-history>` : nothing}
    </section>`;
  }

  static override styles = [UmbTextStyles, css`
    :host { display: block; min-width: 0; }
    section, .designer { display: grid; gap: var(--uui-size-space-4); }
    .designer[hidden] { display: none; }
    .views { display: flex; gap: var(--uui-size-space-2); border-bottom: 1px solid var(--uui-color-divider); }
    .views button { font: inherit; font-weight: 600; cursor: pointer; padding: var(--uui-size-space-3); color: var(--uui-color-text); border: 0; border-bottom: 2px solid transparent; background: transparent; }
    .views button[aria-pressed="true"] { border-color: var(--uui-color-current-contrast, var(--uui-color-interactive)); }
    .views button:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    header, .metadata, .actions, .action-row { display: flex; flex-wrap: wrap; gap: var(--uui-size-space-3); align-items: center; }
    header { justify-content: space-between; }
    h2, p { margin: 0; }
    .metadata { margin-top: var(--uui-size-space-2); font-size: var(--uui-type-small-size); }
    .status { font-weight: 600; background: var(--uui-color-surface-alt); border-radius: 4px; padding: 4px 8px; }
    .notice, .alert { padding: var(--uui-size-space-3); border: 1px solid var(--uui-color-divider); border-left: 4px solid var(--uui-color-warning); background: var(--uui-color-surface); }
    .alert { border-left-color: var(--uui-color-danger); }
    .muted { color: var(--uui-color-text-alt); overflow-wrap: anywhere; }
    .dirty { color: var(--uui-color-warning-emphasis); }
    .flow { width: 100%; max-width: 840px; display: grid; grid-template-columns: minmax(0, 1fr); }
    .connector { height: 18px; width: 2px; background: var(--uui-color-divider); margin: auto; }
    .action-row { justify-content: space-between; min-width: 0; }
    .action-name { flex: 1 1 240px; min-width: 0; overflow-wrap: anywhere; }
    .trigger .action-row { justify-content: flex-start; }
    uui-box { min-width: 0; }
  `];
}
declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-workflows": InqivoWorkflowsElement } }
export default InqivoWorkflowsElement;
