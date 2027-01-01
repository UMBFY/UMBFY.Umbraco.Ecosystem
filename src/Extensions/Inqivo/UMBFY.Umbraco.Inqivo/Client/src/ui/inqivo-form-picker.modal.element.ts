import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError } from "../api/inqivo-forms.js";
import { InqivoFormPickerApi, canonicalFormKey, pickerError, type FormPickerItem } from "../api/inqivo-form-picker.js";
import type { FormPickerModalData, FormPickerModalValue } from "./inqivo-form-picker.modal.token.js";

const SIZE = 20;

@customElement("umbfy-inqivo-form-picker-modal")
export class InqivoFormPickerModalElement extends UmbModalBaseElement<FormPickerModalData, FormPickerModalValue> {
  @state() private _query = "";
  @state() private _items: FormPickerItem[] = [];
  @state() private _selected?: string;
  @state() private _page = 1;
  @state() private _hasMore = false;
  @state() private _searched = false;
  @state() private _busy = true;
  @state() private _error = "";
  #request?: AbortController;
  #owner?: AbortSignal;
  #abort = () => { this.#clear(); if (this.isConnected) this._rejectModal(); };

  override connectedCallback() {
    super.connectedCallback();
    this.#owner = this.data?.ownerSignal;
    if (this.#owner?.aborted) { this.#abort(); return; }
    this.#owner?.addEventListener("abort", this.#abort, { once: true });
    void this.#load(1, this.data?.selectedId);
  }
  override disconnectedCallback() {
    this.#owner?.removeEventListener("abort", this.#abort);
    this.#clear(); this._query = ""; super.disconnectedCallback();
  }
  #clear() {
    this.#request?.abort(); this.#request = undefined; this._items = []; this._searched = false;
    this._selected = undefined; this._hasMore = false; this._error = ""; this._busy = false;
  }
  #current(request: AbortController) {
    return this.isConnected && !this.#owner?.aborted && this.#request === request && !request.signal.aborted;
  }
  async #api(signal: AbortSignal) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT); signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoFormPickerApi(auth.getOpenApiConfiguration());
  }
  async #load(page: number, select?: string) {
    const data = this.data;
    if (!data || this.#owner?.aborted) return;
    this.#clear();
    const request = new AbortController(); this.#request = request; this._busy = true;
    try {
      const result = await (await this.#api(request.signal)).search(data.context, this._query.trim(), page, SIZE, request.signal);
      if (!this.#current(request)) return;
      this._searched = true; this._items = result.items; this._page = page; this._hasMore = result.hasMore;
      this._selected = this._items.find(item => canonicalFormKey(item.id) === select)?.id;
    } catch (error) { if (this.#current(request)) this._error = pickerError(error); }
    finally { if (this.#current(request)) { this.#request = undefined; this._busy = false; } }
  }
  async #choose() {
    const data = this.data, id = canonicalFormKey(this._selected);
    if (!data || !id || this._busy || this.#owner?.aborted || !this._items.some(item => canonicalFormKey(item.id) === id)) return;
    const request = new AbortController(); this.#request = request; this._busy = true; this._error = "";
    try {
      const item = await (await this.#api(request.signal)).resolve(data.context, id, request.signal);
      if (!this.#current(request)) return;
      this.value = { id: canonicalFormKey(item.id)! };
      this._submitModal();
    } catch (error) {
      if (this.#current(request)) {
        this._items = []; this._selected = undefined; this._hasMore = false;
        this._error = pickerError(error);
      }
    } finally { if (this.#current(request)) { this.#request = undefined; this._busy = false; } }
  }
  override render() {
    return html`<umb-body-layout headline="Select a published form">
      <div class="body" data-testid="inqivo-form-picker-sidebar">
        <p class="muted">Choose a published form from this website.</p>
        <form class="search" @submit=${(event: SubmitEvent) => { event.preventDefault(); void this.#load(1); }}>
          <input aria-label="Search published forms" placeholder="Search by form name" type="search" maxlength="200"
            .value=${this._query} @input=${(event: Event) => { this._query = (event.target as HTMLInputElement).value; this.#clear(); this._page = 1; }}>
          <button type="submit">Search</button>
        </form>
        <uui-box>
          ${this._busy ? html`<uui-loader-bar></uui-loader-bar><p role="status">Loading published forms…</p>` : nothing}
          ${this._error ? html`<p role="alert">${this._error}</p><uui-button label="Retry search" look="secondary" @click=${() => void this.#load(1)}>Retry</uui-button>` : nothing}
          ${this._searched && !this._busy && !this._error && !this._items.length ? html`<p>No available published forms on this page of results.</p>` : nothing}
          <div class="choices" role="group" aria-label="Published forms">
            ${this._items.map(item => html`<button type="button" class="choice" aria-pressed=${item.id === this._selected}
              ?disabled=${this._busy} @click=${() => this._selected = item.id}>
              <uui-icon name="icon-document" aria-hidden="true"></uui-icon><span>${item.displayName}</span>
              ${item.id === this._selected ? html`<uui-icon name="icon-check" aria-hidden="true"></uui-icon>` : nothing}
            </button>`)}
          </div>
          ${this._page > 1 || this._hasMore ? html`<div class="pager">
            <uui-button label="Previous forms" ?disabled=${this._busy || this._page <= 1} @click=${() => void this.#load(this._page - 1)}>Previous</uui-button>
            <span>Page ${this._page}</span>
            <uui-button label="Next forms" ?disabled=${this._busy || !this._hasMore} @click=${() => void this.#load(this._page + 1)}>Next</uui-button>
          </div>` : nothing}
        </uui-box>
      </div>
      <uui-button slot="actions" label="Cancel form selection" @click=${() => this._rejectModal()}>Cancel</uui-button>
      <uui-button slot="actions" label="Choose form" look="primary" color="positive"
        ?disabled=${this._busy || !this._selected} @click=${() => void this.#choose()}>Choose form</uui-button>
    </umb-body-layout>`;
  }
  static override styles = [UmbTextStyles, css`
    .body,.choices { display:grid; gap:var(--uui-size-space-3); }
    p { margin:0; } .muted { color:var(--uui-color-text-alt); }
    .search,.pager { display:flex; align-items:center; gap:8px; flex-wrap:wrap; }
    .search input { flex:1; min-width:120px; }
    input,button { font:inherit; color:inherit; padding:8px; border:1px solid var(--uui-color-border); background:var(--uui-color-surface); border-radius:var(--uui-border-radius); }
    button { cursor:pointer; } button:disabled { opacity:.55; cursor:default; }
    .choice { display:flex; gap:10px; align-items:center; text-align:left; width:100%; overflow-wrap:anywhere; }
    .choice span { flex:1; min-width:0; } .choice[aria-pressed=true] { border-color:var(--uui-color-selected); outline:2px solid var(--uui-color-selected); }
    .choice:focus-visible,input:focus-visible,button:focus-visible { outline:2px solid var(--uui-color-focus); }
    .pager { margin-top:12px; justify-content:flex-end; } [role=alert] { overflow-wrap:anywhere; }
  `];
}
export { InqivoFormPickerModalElement as element };
