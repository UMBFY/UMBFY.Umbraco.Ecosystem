import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { InqivoLeadsApi, leadError, type LeadAssignee } from "../api/inqivo-leads.js";
import { FormsError } from "../api/inqivo-forms.js";
import type { LeadAssigneeModalData, LeadAssigneeModalValue } from "./inqivo-lead-assignee.modal.token.js";

@customElement("umbfy-inqivo-lead-assignee-modal")
export class InqivoLeadAssigneeModalElement extends UmbModalBaseElement<LeadAssigneeModalData, LeadAssigneeModalValue> {
  @state() private _search = "";
  @state() private _items: LeadAssignee[] = [];
  @state() private _selected?: LeadAssignee;
  @state() private _busy = false;
  @state() private _truncated = false;
  @state() private _error = "";
  #request?: AbortController;
  #owner?: AbortSignal;
  #abort = () => { this.#request?.abort(); this._items = []; this._selected = undefined; this._rejectModal(); };

  override connectedCallback() {
    super.connectedCallback();
    this.#owner = this.data?.ownerSignal;
    if (this.#owner?.aborted) { this.#abort(); return; }
    this.#owner?.addEventListener("abort", this.#abort, { once: true });
    void this.#load();
  }
  override disconnectedCallback() {
    this.#owner?.removeEventListener("abort", this.#abort); this.#request?.abort();
    this._items = []; this._selected = undefined; this._search = "";
    super.disconnectedCallback();
  }
  async #load() {
    const data = this.data;
    if (!data || this.#owner?.aborted) return;
    this.#request?.abort();
    const request = new AbortController(); this.#request = request;
    this._busy = true; this._error = ""; this._items = []; this._selected = undefined; this._truncated = false;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new FormsError("unauthorized");
      const result = await new InqivoLeadsApi(auth.getOpenApiConfiguration()).assignees(data.root, this._search.trim(), request.signal);
      if (!request.signal.aborted && this.isConnected) { this._items = result.items; this._truncated = result.truncated; }
    } catch (error) {
      if (!request.signal.aborted && this.isConnected) this._error = leadError(error);
    } finally { if (!request.signal.aborted && this.isConnected) this._busy = false; }
  }
  #choose() {
    if (this._busy || !this._selected || this.#owner?.aborted) return;
    this.value = { assignee: this._selected }; this._submitModal();
  }
  override render() {
    return html`<umb-body-layout headline="Select assignee"><div class="body" data-testid="inqivo-lead-assignee-picker">
      <form @submit=${(e: SubmitEvent) => { e.preventDefault(); void this.#load(); }}>
        <input aria-label="Search eligible users" type="search" maxlength="80" placeholder="Search by name" .value=${this._search}
          @input=${(e: Event) => { this._search = (e.target as HTMLInputElement).value; this.#request?.abort(); this._items = []; this._selected = undefined; this._busy = false; this._error = ""; this._truncated = false; }}>
        <button type="submit" ?disabled=${this._busy}>Search</button>
      </form>
      <uui-box>
        ${this._busy ? html`<uui-loader-bar></uui-loader-bar><p role="status">Loading eligible users…</p>` : nothing}
        ${this._error ? html`<p role="alert">${this._error}</p>` : nothing}
        <uui-ref-list>${this._items.map(item => html`<uui-ref-node-user name=${item.displayName} selectable select-only
          ?selected=${item.key === this._selected?.key} @selected=${() => this._selected = item}
          @deselected=${() => { if (this._selected?.key === item.key) this._selected = undefined; }}></uui-ref-node-user>`)}</uui-ref-list>
        ${this._truncated ? html`<p role="status">Search by name to find more eligible users.</p>` : !this._busy && !this._error && !this._items.length ? html`<p>No eligible users found. Search by name.</p>` : nothing}
      </uui-box>
      </div><uui-button slot="actions" label="Cancel user selection" @click=${() => this._rejectModal()}>Cancel</uui-button>
      <uui-button slot="actions" label="Choose assignee" look="primary" color="positive" ?disabled=${this._busy || !this._selected} @click=${() => this.#choose()}>Choose</uui-button>
    </umb-body-layout>`;
  }
  static override styles = css`
    .body { display:grid; gap:16px; } form { display:flex; gap:8px; } input { min-width:0; flex:1; padding:8px; font:inherit; }
    button { font:inherit; cursor:pointer; } p { margin:8px 0; }
  `;
}
export { InqivoLeadAssigneeModalElement as element };
