import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { INQIVO_SUBMISSION_DETAILS_MODAL } from "./inqivo-submission-details.modal.token.js";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError, InqivoFormsApi, type FormSummary, type SiteRoot } from "../api/inqivo-forms.js";
import { InqivoSubmissionsApi, inboxError, type InboxFilters, type SubmissionSummary } from "../api/inqivo-submissions.js";

const PAGE_SIZE = 20;
const PICKER_SIZE = 100;
const dates = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short", timeZone: "UTC" });
const emptyFilters = (): InboxFilters => ({ formId: "", from: "", before: "" });

@customElement("umbfy-inqivo-submissions")
export class InqivoSubmissionsElement extends UmbLitElement {
  @state() private _sites: SiteRoot[] = [];
  @state() private _sitePage = 1;
  @state() private _siteTotal = 0;
  @state() private _root = "";
  @state() private _forms: FormSummary[] = [];
  @state() private _formPage = 1;
  @state() private _formTotal = 0;
  @state() private _filters = emptyFilters();
  @state() private _applied = emptyFilters();
  @state() private _items: SubmissionSummary[] = [];
  @state() private _page = 1;
  @state() private _total = 0;
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _selected = "";
  #request?: AbortController;
  #detailRequest?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#loadSites();
  }
  override disconnectedCallback(): void {
    this.#request?.abort();
    this.#request = undefined;
    this.#closeDetail();
    this.#clearList();
    this._sites = []; this._forms = []; this._root = ""; this._filters = emptyFilters(); this._applied = emptyFilters();
    super.disconnectedCallback();
  }
  #clearList() { this._items = []; this._total = 0; }
  #closeDetail() {
    this.#detailRequest?.abort();
    this.#detailRequest = undefined;
    this._selected = "";
  }
  #begin() {
    this.#request?.abort();
    this.#closeDetail();
    const request = new AbortController();
    this.#request = request; this._loading = true; this._error = ""; this.#clearList();
    return request;
  }
  #current(request: AbortController) { return this.#request === request && !request.signal.aborted; }
  async #clients(request: AbortController) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    request.signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    const config = auth.getOpenApiConfiguration();
    return { inbox: new InqivoSubmissionsApi(config), forms: new InqivoFormsApi(config) };
  }
  #clearScope() {
    this.#closeDetail(); this.#clearList();
    this._sites = []; this._siteTotal = 0; this._root = ""; this._forms = []; this._formTotal = 0;
    this._filters = emptyFilters(); this._applied = emptyFilters();
  }
  #fail(error: unknown) {
    if (error instanceof FormsError && (error.kind === "unauthorized" || error.kind === "forbidden")) this.#clearScope();
    this._error = inboxError(error);
  }
  async #readList(inbox: InqivoSubmissionsApi, request: AbortController) {
    const result = await inbox.list(this._root, this._page, PAGE_SIZE, this._applied, request.signal);
    if (this.#current(request)) { this._items = result.items; this._total = result.total; }
  }
  async #readForms(forms: InqivoFormsApi, request: AbortController) {
    const result = await forms.list(this._root, this._formPage, PICKER_SIZE, request.signal);
    if (this.#current(request)) { this._forms = result.items; this._formTotal = result.total; }
  }
  async #loadSites(page = 1) {
    const request = this.#begin();
    this._sites = []; this._forms = []; this._siteTotal = 0; this._formTotal = 0;
    this._filters = emptyFilters(); this._applied = emptyFilters(); this._formPage = 1; this._page = 1;
    try {
      const { inbox, forms } = await this.#clients(request);
      const sites = await inbox.sites(page, PICKER_SIZE, request.signal);
      if (!this.#current(request)) return;
      this._sites = sites.items; this._siteTotal = sites.total; this._sitePage = page;
      this._root = sites.items.some(site => site.key === this._root) ? this._root : sites.items[0]?.key ?? "";
      if (this._root) {
        await this.#readForms(forms, request);
        if (this.#current(request)) await this.#readList(inbox, request);
      }
    } catch (error) {
      if (this.#current(request)) { this.#clearScope(); this.#fail(error); }
    } finally { if (this.#current(request)) this._loading = false; }
  }
  async #changeRoot(root: string, formPage = 1) {
    const request = this.#begin();
    this._root = root; this._formPage = formPage; this._forms = []; this._formTotal = 0;
    this._filters = emptyFilters(); this._applied = emptyFilters(); this._page = 1;
    try {
      const { inbox, forms } = await this.#clients(request);
      await this.#readForms(forms, request);
      if (this.#current(request)) await this.#readList(inbox, request);
    } catch (error) { if (this.#current(request)) this.#fail(error); }
    finally { if (this.#current(request)) this._loading = false; }
  }
  async #loadPage(page: number, apply = false) {
    if (!this._root) return;
    const request = this.#begin();
    this._page = page;
    if (apply) this._applied = { ...this._filters };
    try {
      if (this._applied.from && this._applied.before && this._applied.from >= this._applied.before) throw new FormsError("invalid");
      const { inbox } = await this.#clients(request);
      if (this.#current(request)) await this.#readList(inbox, request);
    } catch (error) { if (this.#current(request)) this.#fail(error); }
    finally { if (this.#current(request)) this._loading = false; }
  }
  async #openDetail(item: SubmissionSummary, event: Event) {
    if (this._loading || this.#detailRequest || !this._root) return;
    const request = new AbortController();
    this.#detailRequest = request;
    const opener = event.currentTarget as HTMLButtonElement;
    // Native sidebar dialogs remember the focused element when they open. Keep it focusable
    // until the closing transition has actually ended so the browser can restore focus.
    opener.focus({ preventScroll: true });
    this._selected = item.id;
    try {
      const result = await umbOpenModal(this, INQIVO_SUBMISSION_DETAILS_MODAL, {
        data: { root: this._root, submissionId: item.id, ownerSignal: request.signal },
      });
      if (this.isConnected && this.#detailRequest === request && !request.signal.aborted && result?.denied)
        this.#fail(new FormsError(result.denied));
    } catch { /* Native sidebar cancellation (including Escape/backdrop) is not an error. */ }
    finally {
      // The promise settles before the native sidebar finishes closing; focusing here
      // would target the inert background. Let the native dialog restore its opener.
      if (this.#detailRequest === request) this.#closeDetail();
    }
  }
  #setFilter(key: keyof InboxFilters, event: Event) {
    this._filters = { ...this._filters, [key]: (event.target as HTMLInputElement | HTMLSelectElement).value };
  }
  #renderFilters() {
    if (!this._root) return nothing;
    return html`<form class="filters" @submit=${(event: SubmitEvent) => { event.preventDefault(); void this.#loadPage(1, true); }}>
      <div class="form-picker"><label for="inbox-form">Form</label>
        <select id="inbox-form" ?disabled=${this._loading} @change=${(event: Event) => this.#setFilter("formId", event)}>
          <option value="" ?selected=${!this._filters.formId}>All forms</option>
          ${this._forms.map(form => html`<option value=${form.id} ?selected=${this._filters.formId === form.id}>${form.displayName}${form.archivedUtc ? " (archived)" : ""}</option>`)}
        </select>
        ${this._formTotal > PICKER_SIZE ? html`<div class="actions">
          <uui-button label="Previous forms" ?disabled=${this._loading || this._formPage === 1} @click=${() => void this.#changeRoot(this._root, this._formPage - 1)}>Previous forms</uui-button>
          <uui-button label="Next forms" ?disabled=${this._loading || this._formPage * PICKER_SIZE >= this._formTotal} @click=${() => void this.#changeRoot(this._root, this._formPage + 1)}>Next forms</uui-button>
        </div>` : nothing}
      </div>
      <div><label for="inbox-from">From (UTC)</label><input id="inbox-from" type="date" min="1753-01-01" .value=${this._filters.from} ?disabled=${this._loading} @input=${(event: Event) => this.#setFilter("from", event)}></div>
      <div><label for="inbox-before">Before (UTC)</label><input id="inbox-before" type="date" min="1753-01-01" .value=${this._filters.before} ?disabled=${this._loading} @input=${(event: Event) => this.#setFilter("before", event)}></div>
      <div class="actions"><button type="submit" class="primary" ?disabled=${this._loading}>Apply filters</button>
        <uui-button label="Clear filters" look="secondary" ?disabled=${this._loading} @click=${() => { this._filters = emptyFilters(); void this.#loadPage(1, true); }}>Clear</uui-button></div>
    </form>`;
  }
  #renderList() {
    if (this._loading) return html`<p role="status"><uui-loader></uui-loader> Loading submissions…</p>`;
    if (!this._root || this._error) return nothing;
    if (!this._items.length) return html`<div class="empty" data-testid="inqivo-inbox-empty">
      <uui-icon name="icon-inbox"></uui-icon><h2>No submissions found</h2><p>Accepted submissions matching these filters will appear here.</p>
      ${this._page > 1 ? html`<uui-button label="First page" @click=${() => void this.#loadPage(1)}>First page</uui-button>` : nothing}
    </div>`;
    return html`<div class="table-scroll" tabindex="0" aria-label="Submissions list"><table data-testid="inqivo-inbox-table">
      <thead><tr><th scope="col">Form</th><th scope="col">Version</th><th scope="col">Received (UTC)</th><th scope="col">Reference</th><th scope="col" class="action-cell">Action</th></tr></thead>
      <tbody>${this._items.map(item => html`<tr class=${this._selected === item.id ? "selected" : ""}>
        <th scope="row">${item.formName}</th><td>v${item.versionNumber}</td>
        <td><time datetime=${item.acceptedUtc}>${dates.format(new Date(item.acceptedUtc))}</time></td>
        <td><span class="reference">${item.id.slice(0, 8)}</span></td>
        <td class="action-cell"><button type="button" class="link" aria-label=${"View submission " + item.id} aria-haspopup="dialog"
          aria-disabled=${!!this._selected} @click=${(event: Event) => void this.#openDetail(item, event)}>View details <uui-icon name="icon-arrow-right"></uui-icon></button></td>
      </tr>`)}</tbody></table></div>
      <footer><span>${(this._page - 1) * PAGE_SIZE + 1}–${Math.min(this._page * PAGE_SIZE, this._total)} of ${this._total} submissions</span>
        <div class="actions"><uui-button label="Previous page" look="secondary" ?disabled=${this._page === 1} @click=${() => void this.#loadPage(this._page - 1)}>Previous</uui-button>
        <uui-button label="Next page" look="secondary" ?disabled=${this._page * PAGE_SIZE >= this._total} @click=${() => void this.#loadPage(this._page + 1)}>Next</uui-button></div></footer>`;
  }
  override render() {
    return html`<main aria-label="Inqivo submissions" data-testid="inqivo-submissions">
      <header><div><h1>Submissions</h1><p>Review accepted enquiries for your authorized sites.</p></div>
        <uui-button label="Refresh submissions" look="secondary" ?disabled=${this._loading} @click=${() => void this.#loadSites(this._sitePage)}>Refresh</uui-button></header>
      ${this._error ? html`<p role="alert" class="error">${this._error}</p>` : nothing}
      ${this._sites.length || this._loading ? html`<uui-box><div class="site"><div class="site-picker"><label for="inbox-site">Site</label>
        <select id="inbox-site" ?disabled=${this._loading} @change=${(event: Event) => void this.#changeRoot((event.target as HTMLSelectElement).value)}>
          ${this._sites.map(site => html`<option value=${site.key} ?selected=${this._root === site.key}>${site.name}</option>`)}
        </select></div>
        ${this._siteTotal > PICKER_SIZE ? html`<div class="actions">
          <uui-button label="Previous sites" ?disabled=${this._loading || this._sitePage === 1} @click=${() => void this.#loadSites(this._sitePage - 1)}>Previous sites</uui-button>
          <uui-button label="Next sites" ?disabled=${this._loading || this._sitePage * PICKER_SIZE >= this._siteTotal} @click=${() => void this.#loadSites(this._sitePage + 1)}>Next sites</uui-button>
        </div>` : nothing}</div>${this.#renderFilters()}</uui-box>` : nothing}
      ${!this._loading && !this._error && !this._root ? html`<p role="status">No authorized site roots are available.</p>` : nothing}
      ${this._root || this._loading ? html`<uui-box headline="Accepted submissions" aria-busy=${this._loading}>${this.#renderList()}</uui-box>` : nothing}
    </main>`;
  }

  static override styles = [UmbTextStyles, css`
    :host { display: block; width: 100%; min-width: 0; flex: 1 1 auto; color: var(--uui-color-text); }
    main { width: 100%; box-sizing: border-box; padding: var(--uui-size-layout-1); display: grid; grid-template-columns: minmax(0,1fr); gap: var(--uui-size-space-5); }
    header, footer, .site { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:var(--uui-size-space-4); }
    h1, h2, header p { margin:0; } header p, .muted, footer { color:var(--uui-color-text-alt); }
    header p { margin-top:var(--uui-size-space-2); } .actions { display:flex; flex-wrap:wrap; align-items:center; gap:var(--uui-size-space-3); }
    label { display:block; font-weight:600; margin-bottom:var(--uui-size-space-2); }
    input, select { font:inherit; color:var(--uui-color-text); background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); padding:9px 12px; width:100%; box-sizing:border-box; min-height:36px; }
    button:focus-visible, input:focus-visible, select:focus-visible, h2:focus-visible { outline:2px solid var(--uui-color-focus); outline-offset:2px; }
    .site-picker { width:min(100%,360px); } .filters { margin-top:var(--uui-size-space-4); display:flex; align-items:end; flex-wrap:wrap; gap:var(--uui-size-space-4); }
    .form-picker { flex:1 1 220px; max-width:400px; } .filters > div { min-width:0; }
    .primary { font:inherit; font-weight:600; border:0; border-radius:var(--uui-border-radius); cursor:pointer; color:var(--uui-color-positive-contrast); background:var(--uui-color-positive); padding:10px 16px; }
    .primary:disabled { opacity:.55; cursor:not-allowed; }
    uui-box { min-width:0; } .table-scroll { max-width:100%; overflow-x:auto; }
    table { width:100%; border-collapse:collapse; text-align:left; min-width:540px; } th, td { padding:14px 10px; border-bottom:1px solid var(--uui-color-border); overflow-wrap:anywhere; }
    thead th { color:var(--uui-color-text-alt); font-weight:600; } tbody th { font-weight:600; } .selected { background:var(--uui-color-surface-alt); }
    .link { font:inherit; color:var(--uui-color-interactive); text-decoration:underline; background:transparent; border:0; cursor:pointer; padding:0; }
    .reference { font-size:.85em; color:var(--uui-color-text-alt); font-family:monospace; } .action-cell { text-align:right; } .link[aria-disabled="true"] { opacity:.55; cursor:not-allowed; } .link uui-icon { vertical-align:middle; } footer { padding-top:var(--uui-size-space-5); }
    .empty { text-align:center; padding:var(--uui-size-layout-2); } .empty uui-icon { font-size:36px; color:var(--uui-color-text-alt); }
    .error { background:var(--uui-color-surface); border-left:4px solid var(--uui-color-danger); margin:0; padding:var(--uui-size-space-4); }
  `];
}

declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-submissions": InqivoSubmissionsElement; } }
export default InqivoSubmissionsElement;
export { InqivoSubmissionsElement as element };
