import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_BLOCK_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/block";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UMB_PARENT_ENTITY_CONTEXT } from "@umbraco-cms/backoffice/entity";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { css, html, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoFormPickerApi, canonicalFormKey, pickerContext, pickerError, type FormPickerItem } from "../api/inqivo-form-picker.js";
import { INQIVO_FORM_PICKER_MODAL } from "./inqivo-form-picker.modal.token.js";

/** One GUID on the native plain-string schema; no draft, fields or submission data in content properties. */
@customElement("umbfy-inqivo-form-picker")
export class InqivoFormPickerElement extends UmbLitElement {
  @property({ attribute: false }) value?: string;
  @property({ type: Boolean, reflect: true }) readonly = false;
  @state() private _unique?: string;
  @state() private _isNew?: boolean;
  @state() private _parent?: string;
  @state() private _selected?: FormPickerItem;
  @state() private _busy = false;
  @state() private _error = "";
  #signature?: string;
  #request?: AbortController;
  #modal?: AbortController;

  #directDocument?: typeof UMB_DOCUMENT_WORKSPACE_CONTEXT.TYPE;
  #directParent?: typeof UMB_PARENT_ENTITY_CONTEXT.TYPE;
  #blockManager?: typeof UMB_BLOCK_MANAGER_CONTEXT.TYPE;
  #ownerDocument?: typeof UMB_DOCUMENT_WORKSPACE_CONTEXT.TYPE;
  #ownerParent?: typeof UMB_PARENT_ENTITY_CONTEXT.TYPE;
  #contextGeneration = 0;

  constructor() {
    super();
    this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, context => {
      this.#directDocument = context;
      this.#bindDocument();
    });
    this.consumeContext(UMB_PARENT_ENTITY_CONTEXT, context => {
      this.#directParent = context;
      this.#bindParent();
    });
    // A routed native block sidebar has its own workspace. Its block manager is
    // owned by the original property editor, where the document context lives.
    // Never infer a page key from the URL or the block's element key.
    this.consumeContext(UMB_BLOCK_MANAGER_CONTEXT, manager => {
      this.#blockManager = manager;
      const generation = ++this.#contextGeneration;
      this.#ownerDocument = undefined;
      this.#ownerParent = undefined;
      this.#bindDocument();
      this.#bindParent();
      if (!manager) return;
      const current = () => this.isConnected && this.#blockManager === manager && this.#contextGeneration === generation;
      void manager.getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT).then(context => {
        if (!current() || !context) return;
        this.#ownerDocument = context;
        this.#bindDocument();
        this.#bindParent();
      }).catch(() => { /* No authorized owning document: leave selection disabled. */ });
      void manager.getContext(UMB_PARENT_ENTITY_CONTEXT).then(context => {
        if (!current() || !context) return;
        this.#ownerParent = context;
        this.#bindParent();
      }).catch(() => { /* New root pages still require an existing parent document. */ });
    });
  }
  #bindDocument() {
    const context = this.#ownerDocument ?? this.#directDocument;
    this._unique = context?.getUnique() ?? undefined;
    this._isNew = context?.getIsNew();
    this.removeUmbControllerByAlias("inqivoDocumentKey");
    this.removeUmbControllerByAlias("inqivoDocumentNew");
    this.observe(context?.unique, unique => this._unique = unique ?? undefined, "inqivoDocumentKey");
    this.observe(context?.isNew, isNew => this._isNew = isNew, "inqivoDocumentNew");
  }
  #bindParent() {
    const context = this.#ownerDocument ? this.#ownerParent : this.#directParent;
    this._parent = undefined;
    this.removeUmbControllerByAlias("inqivoDocumentParent");
    this.observe(context?.parent, parent => this._parent = parent?.entityType === "document" ? parent.unique ?? undefined : undefined,
      "inqivoDocumentParent");
  }
  get #context() { return pickerContext(this._unique, this._isNew, this._parent); }
  get #identity() { return JSON.stringify([this.#context, this.value, this.readonly]); }
  override updated(changed: Map<PropertyKey, unknown>) {
    super.updated(changed as never);
    const signature = this.#identity;
    if (signature === this.#signature) return;
    this.#signature = signature;
    this.#request?.abort(); this.#request = undefined; this.#modal?.abort(); this.#modal = undefined;
    this._selected = undefined; this._error = ""; this._busy = false;
    void this.#refresh();
  }
  override disconnectedCallback() {
    this.#request?.abort(); this.#request = undefined; this.#modal?.abort(); this.#modal = undefined;
    ++this.#contextGeneration;
    this.#signature = undefined; this._selected = undefined; this._error = ""; super.disconnectedCallback();
  }
  async #api(signal: AbortSignal) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT); signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoFormPickerApi(auth.getOpenApiConfiguration());
  }
  #current(request: AbortController, signature: string) {
    return this.isConnected && this.#request === request && !request.signal.aborted && this.#identity === signature;
  }
  async #refresh() {
    const context = this.#context, signature = this.#identity, id = canonicalFormKey(this.value);
    if (!this.value || !context) return;
    if (!id) { this._error = "The saved form selection is invalid. Choose another form or remove it."; return; }
    this.#request?.abort();
    const request = new AbortController(); this.#request = request; this._busy = true; this._error = "";
    this._selected = undefined;
    try {
      const item = await (await this.#api(request.signal)).resolve(context, id, request.signal);
      if (this.#current(request, signature)) this._selected = item;
    } catch (error) { if (this.#current(request, signature)) this._error = pickerError(error); }
    finally { if (this.#current(request, signature)) { this.#request = undefined; this._busy = false; } }
  }
  async #open() {
    const context = this.#context, signature = this.#identity;
    if (this.readonly || this._busy || this.#modal || !context) return;
    const owner = new AbortController(); this.#modal = owner;
    try {
      const result = await umbOpenModal(this, INQIVO_FORM_PICKER_MODAL, {
        data: { context, ownerSignal: owner.signal, selectedId: canonicalFormKey(this.value) },
      });
      const id = canonicalFormKey(result?.id);
      if (!id || owner.signal.aborted || !this.isConnected || this.readonly || this.#identity !== signature) return;
      // Revalidate after the sidebar returns, before changing the persisted property value.
      const request = new AbortController(); this.#request = request; this._busy = true; this._error = "";
      try {
        const item = await (await this.#api(request.signal)).resolve(context, id, request.signal);
        if (!this.#current(request, signature) || owner.signal.aborted || this.readonly) return;
        this._selected = item;
        this.value = id;
        this.dispatchEvent(new UmbChangeEvent());
        this.#request = undefined; this._busy = false;
      } catch (error) {
        if (this.#current(request, signature)) { this._selected = undefined; this._error = pickerError(error); }
      } finally {
        if (this.#current(request, signature)) { this.#request = undefined; this._busy = false; }
      }
    } catch { /* Native sidebar cancelled. Keep original value. */ }
    finally { if (this.#modal === owner) this.#modal = undefined; owner.abort(); }
  }
  async #remove() {
    const signature = this.#identity;
    if (this.readonly || this._busy || !this.value) return;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: { headline: "Remove selected form?", content: html`<p>This removes the placement from this property. The original form and submissions are not deleted.</p>`,
          confirmLabel: "Remove selection", cancelLabel: "Cancel", color: "warning" },
      });
      if (!this.isConnected || this.readonly || this.#identity !== signature) return;
      this.value = undefined; this._selected = undefined; this._error = "";
      this.dispatchEvent(new UmbChangeEvent());
    } catch { /* Cancelled. */ }
  }
  override render() {
    const context = this.#context;
    return html`<div class="picker" data-testid="inqivo-form-picker" aria-busy=${this._busy}>
      <div class="selection">
        <uui-icon name="icon-document" aria-hidden="true"></uui-icon>
        <span class="name">${this._selected?.displayName ?? (this.value ? (this._busy ? "Checking selection…" : "Unavailable form") : "No form selected")}</span>
      </div>
      ${this._error ? html`<p role="alert" class="muted">${this._error}</p>` : nothing}
      ${!context ? html`<p class="muted">Open an authorized content page to select a form. A new top-level website must be saved first.</p>` : nothing}
      ${this._busy ? html`<uui-loader-bar></uui-loader-bar>` : nothing}
      <div class="actions">
        ${!this.readonly ? html`<uui-button label=${this.value ? "Change form" : "Select form"} look="secondary"
          ?disabled=${!context || this._busy} @click=${() => void this.#open()}>${this.value ? "Change form" : "Select form"}</uui-button>
          ${this.value ? html`<uui-button label="Remove form" look="secondary" ?disabled=${this._busy} @click=${() => void this.#remove()}>Remove</uui-button>` : nothing}` : nothing}
        ${context && this.value && this._error ? html`<uui-button label="Refresh selection" ?disabled=${this._busy}
          @click=${() => void this.#refresh()}>Refresh</uui-button>` : nothing}
      </div>
    </div>`;
  }
  static override styles = [UmbTextStyles, css`
    .picker { display:grid; gap:var(--uui-size-space-2); max-width:40rem; }
    .selection,.actions { display:flex; align-items:center; gap:var(--uui-size-space-2); flex-wrap:wrap; }
    .selection { padding:12px; border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); }
    .name { font-weight:600; overflow-wrap:anywhere; min-width:0; }
    .muted { margin:0; color:var(--uui-color-text-alt); }
  `];
}
export { InqivoFormPickerElement as element };
