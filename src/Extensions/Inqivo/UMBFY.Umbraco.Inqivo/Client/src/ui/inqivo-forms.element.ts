import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError, InqivoFormsApi, formsErrorMessage, type FormSummary, type SiteRoot, type TemplateKey } from "../api/inqivo-forms.js";

import { formHref, formsBasePath, notifyFormsChanged } from "./inqivo-form-route.js";

const PAGE_SIZE = 20;
const SITE_PAGE_SIZE = 100;
const dateFormatter = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });
type StatusFilter = "all" | "draft" | "published" | "archived";
const SEARCH_DEBOUNCE = 250;

@customElement("umbfy-inqivo-forms")
export class InqivoFormsElement extends UmbLitElement {
  @state() private _sites: SiteRoot[] = [];
  @state() private _siteTotal = 0;
  @state() private _sitePage = 1;
  @state() private _root = "";
  @state() private _forms: FormSummary[] = [];
  @state() private _total = 0;
  @state() private _page = 1;
  @state() private _loading = true;
  @state() private _creating = false;
  @state() private _createOpen = false;
  @state() private _name = "";
  @state() private _template: TemplateKey = "blank";
  @state() private _search = "";
  @state() private _statusFilter: StatusFilter = "all";
  @state() private _duplicating = "";
  @state() private _error = "";
  @state() private _notice = "";
  #request?: AbortController;
  #searchTimer?: ReturnType<typeof setTimeout>;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#loadSites();
  }
  override disconnectedCallback(): void {
    this.#request?.abort();
    this.#request = undefined;
    clearTimeout(this.#searchTimer);
    super.disconnectedCallback();
  }
  #begin(): AbortController {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request;
    this._error = "";
    return request;
  }
  #current(request: AbortController): boolean {
    return this.#request === request && !request.signal.aborted;
  }
  async #api(request: AbortController): Promise<InqivoFormsApi> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    request.signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoFormsApi(auth.getOpenApiConfiguration());
  }
  #resetList() { this._forms = []; this._total = 0; }
  #resetCreate() { this._createOpen = false; this._name = ""; this._template = "blank"; }
  async #readList(api: InqivoFormsApi, request: AbortController) {
    const result = await api.list(this._root, this._page, PAGE_SIZE, request.signal);
    if (this.#current(request)) { this._forms = result.items; this._total = result.total; notifyFormsChanged(this._root); }
  }
  get #filteredForms(): FormSummary[] {
    let forms = this._forms;
    if (this._statusFilter !== "all") {
      forms = forms.filter(form => {
        if (this._statusFilter === "archived") return !!form.archivedUtc;
        if (this._statusFilter === "published") return !form.archivedUtc && form.publishedVersionNumber != null;
        return !form.archivedUtc && form.publishedVersionNumber == null;
      });
    }
    const query = this._search.trim().toLowerCase();
    if (query) forms = forms.filter(form => form.displayName.toLowerCase().includes(query));
    return forms;
  }
  #onSearch(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    clearTimeout(this.#searchTimer);
    this.#searchTimer = setTimeout(() => { this._search = value; }, SEARCH_DEBOUNCE);
  }
  async #duplicate(form: FormSummary): Promise<void> {
    if (this._creating || this._loading || this._duplicating || !this._root) return;
    const request = this.#begin();
    this._duplicating = form.id;
    this._notice = "";
    try {
      const api = await this.#api(request);
      const source = await api.get(this._root, form.id, request.signal);
      if (!this.#current(request)) return;
      const created = await api.create(this._root, `${source.summary.displayName} (copy)`, "blank", request.signal);
      if (!this.#current(request)) return;
      await api.save(this._root, created.summary.id, created.summary.revision, `${source.summary.displayName} (copy)`, source.definition, request.signal);
      if (!this.#current(request)) return;
      this._notice = `Draft "${source.summary.displayName} (copy)" created.`;
      this._page = 1;
      this.#resetList();
      await this.#readList(api, request);
    } catch (error) {
      if (this.#current(request)) this._error = formsErrorMessage(error);
    } finally {
      if (this.#current(request)) this._duplicating = "";
    }
  }
  async #loadSites(page = 1): Promise<void> {
    const request = this.#begin();
    this._loading = true;
    this._creating = false;
    this._notice = "";
    this.#resetList();
    this.#resetCreate();
    try {
      const api = await this.#api(request);
      const sites = await api.sites(page, SITE_PAGE_SIZE, request.signal);
      if (!this.#current(request)) return;
      this._sitePage = page;
      this._sites = sites.items;
      this._siteTotal = sites.total;
      this._root = sites.items.some(site => site.key === this._root) ? this._root : sites.items[0]?.key ?? "";
      this._page = 1;
      if (this._root) await this.#readList(api, request);
    } catch (error) {
      if (this.#current(request)) {
        this._sites = []; this._root = ""; this._siteTotal = 0;
        this._error = formsErrorMessage(error);
      }
    } finally {
      if (this.#current(request)) this._loading = false;
    }
  }
  async #loadForms(root: string, page: number): Promise<void> {
    const request = this.#begin();
    this._root = root;
    this._page = page;
    this._loading = true;
    this._notice = "";
    this.#resetList();
    this.#resetCreate();
    try {
      await this.#readList(await this.#api(request), request);
    } catch (error) {
      if (this.#current(request)) this._error = formsErrorMessage(error);
    } finally {
      if (this.#current(request)) this._loading = false;
    }
  }
  async #create(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    const name = this._name.trim();
    if (this._creating || this._loading || !this._root || !name || name.length > 200) return;
    const request = this.#begin();
    this._creating = true;
    this._notice = "";
    try {
      const api = await this.#api(request);
      const created = await api.create(this._root, name, this._template, request.signal);
      if (!this.#current(request)) return;
      this._notice = `Draft “${created.summary.displayName}” created.`;
      this.#resetCreate();
      this._page = 1;
      this.#resetList();
      await this.#readList(api, request);
    } catch (error) {
      if (this.#current(request)) this._error = formsErrorMessage(error);
    } finally {
      if (this.#current(request)) this._creating = false;
    }
  }
  #renderCreate() {
    if (!this._createOpen) return nothing;
    return html`<uui-box headline="Create form">
      <form @submit=${(event: SubmitEvent) => void this.#create(event)}>
        <label for="inqivo-name">Form name</label>
        <input id="inqivo-name" required maxlength="200" .value=${this._name} ?disabled=${this._creating}
          @input=${(e: Event) => this._name = (e.target as HTMLInputElement).value} placeholder="e.g. Contact us">
        <label for="inqivo-template">Start with</label>
        <select id="inqivo-template" .value=${this._template} ?disabled=${this._creating}
          @change=${(e: Event) => this._template = (e.target as HTMLSelectElement).value as TemplateKey}>
          <option value="blank">Blank form</option>
          <option value="contact">Contact form</option>
          <option value="lead-inquiry">Lead enquiry</option>
        </select>
        <p class="muted">Creates a draft only. Publishing is a separate action.</p>
        <div class="actions">
          <button class="primary" type="submit" ?disabled=${this._creating || !this._name.trim()}>${this._creating ? "Creating…" : "Create draft"}</button>
          <uui-button label="Cancel" look="secondary" ?disabled=${this._creating} @click=${() => this.#resetCreate()}>Cancel</uui-button>
        </div>
      </form>
    </uui-box>`;
  }
  #renderList() {
    if (this._loading) return html`<p role="status"><uui-loader></uui-loader> Loading forms…</p>`;
    if (!this._root || this._error && !this._forms.length) return nothing;
    if (!this._forms.length) return html`<div class="empty" data-testid="inqivo-empty">
      <uui-icon name="icon-document-dashed-line"></uui-icon>
      <h2>No forms yet</h2><p>Create a blank form or start from a template to begin collecting submissions.</p>
      ${!this._createOpen ? html`<uui-button label="Create first form" look="primary" color="positive" ?disabled=${this._creating}
        @click=${() => this._createOpen = true}>Create first form</uui-button>` : nothing}
    </div>`;
    const busy = this._loading || this._creating || !!this._duplicating;
    const filtered = this.#filteredForms;
    return html`
      <div class="filter-bar">
        <div class="search-wrap"><umb-icon name="icon-search"></umb-icon>
          <input type="search" placeholder="Filter by name…" aria-label="Filter forms by name" data-testid="inqivo-search"
            @input=${(e: Event) => this.#onSearch(e)} ?disabled=${busy}></div>
        <select class="status-select" aria-label="Filter by status" data-testid="inqivo-status-filter"
          .value=${this._statusFilter} @change=${(e: Event) => this._statusFilter = (e.target as HTMLSelectElement).value as StatusFilter} ?disabled=${busy}>
          <option value="all">All statuses</option><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option>
        </select>
      </div>
      ${filtered.length ? html`
        <div class="table-scroll" tabindex="0" aria-label="Forms list">
          <table data-testid="inqivo-forms-table">
            <thead><tr><th scope="col">Form name</th><th scope="col">Status</th><th scope="col">Published version</th><th scope="col">Modified</th><th scope="col"><span class="sr-only">Actions</span></th></tr></thead>
            <tbody>${filtered.map(form => html`<tr>
              <th scope="row"><a class="form-link" aria-label=${(form.archivedUtc ? "View form " : "Edit form ") + form.displayName}
                href=${formHref(formsBasePath(), form.siteRootKey, form.id)} @click=${(event: MouseEvent) => { if (busy) event.preventDefault(); }}>${form.displayName}</a></th>
              <td><span class="status ${form.archivedUtc ? "archived" : form.publishedVersionNumber ? "published" : "draft"}">${form.archivedUtc ? "Archived" : form.publishedVersionNumber ? "Published" : "Draft"}</span></td>
              <td>${form.publishedVersionNumber == null ? "—" : "v" + form.publishedVersionNumber}</td>
              <td><time datetime=${form.updatedUtc}>${dateFormatter.format(new Date(form.updatedUtc))}</time></td>
              <td><button type="button" class="row-action" title="Duplicate form" aria-label=${"Duplicate " + form.displayName}
                ?disabled=${busy} @click=${() => void this.#duplicate(form)}>${this._duplicating === form.id ? "…" : "⧉"}</button></td>
            </tr>`)}</tbody>
          </table>
        </div>`
      : html`<div class="empty-filter"><umb-icon name="icon-search"></umb-icon><p>No forms match the current filter.</p></div>`}
      <footer>
        <span>${(this._page - 1) * PAGE_SIZE + 1}–${Math.min(this._page * PAGE_SIZE, this._total)} of ${this._total} forms</span>
        <div class="actions">
          <uui-button label="Previous page" look="secondary" ?disabled=${this._page === 1 || busy}
            @click=${() => void this.#loadForms(this._root, this._page - 1)}>Previous</uui-button>
          <uui-button label="Next page" look="secondary" ?disabled=${this._page * PAGE_SIZE >= this._total || busy}
            @click=${() => void this.#loadForms(this._root, this._page + 1)}>Next</uui-button>
        </div>
      </footer>`;
  }
  override render() {
    const busy = this._loading || this._creating;
    return html`<main aria-label="Inqivo forms" data-testid="inqivo-forms">
      <header>
        <div><h1>Forms</h1><p>Manage forms for your sites.</p></div>
        <div class="actions">
          <uui-button label="Refresh forms" look="secondary" ?disabled=${busy} @click=${() => void this.#loadSites(this._sitePage)}>Refresh</uui-button>
          <uui-button label="Create form" look="primary" color="positive" ?disabled=${busy || !this._root || this._createOpen}
            @click=${() => this._createOpen = true}>Create form</uui-button>
        </div>
      </header>
      <uui-box>
        <div class="scope">
          <div class="site-select"><label for="inqivo-site">Site</label>
            <select id="inqivo-site" data-testid="inqivo-site" .value=${this._root} ?disabled=${busy || !this._sites.length}
              @change=${(e: Event) => void this.#loadForms((e.target as HTMLSelectElement).value, 1)}>
              ${this._sites.length ? this._sites.map(site => html`<option value=${site.key} ?selected=${site.key === this._root}>${site.name}</option>`) : html`<option value="">No sites available</option>`}
            </select>
          </div>
          ${this._siteTotal > SITE_PAGE_SIZE ? html`<div class="actions">
            <uui-button label="Previous sites" look="secondary" ?disabled=${busy || this._sitePage === 1} @click=${() => void this.#loadSites(this._sitePage - 1)}>Previous sites</uui-button>
            <uui-button label="Next sites" look="secondary" ?disabled=${busy || this._sitePage * SITE_PAGE_SIZE >= this._siteTotal} @click=${() => void this.#loadSites(this._sitePage + 1)}>Next sites</uui-button>
          </div>` : nothing}
        </div>
        ${!busy && !this._error && !this._sites.length ? html`<p role="status">You do not have access to a site root. Ask your administrator to check your content start nodes.</p>` : nothing}
      </uui-box>
      ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
      ${this._notice ? html`<p class="notice" role="status">${this._notice}</p>` : nothing}
      ${this.#renderCreate()}
      <uui-box headline="All forms" aria-busy=${busy}>${this.#renderList()}</uui-box>
    </main>`;
  }
  static override styles = [UmbTextStyles, css`
    :host { display: block; width: 100%; min-width: 0; flex: 1 1 auto; color: var(--uui-color-text); }
    main { width: 100%; box-sizing: border-box; padding: var(--uui-size-layout-1); display: grid; grid-template-columns: minmax(0, 1fr); gap: var(--uui-size-space-5); }
    header, footer, .scope { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: var(--uui-size-space-4); }
    h1, h2, header p { margin: 0; }
    header p, .muted, footer { color: var(--uui-color-text-alt); }
    header p { margin-top: var(--uui-size-space-2); }
    .actions { display: flex; flex-wrap: wrap; align-items: center; gap: var(--uui-size-space-3); }
    label { display: block; font-weight: 600; margin-bottom: var(--uui-size-space-2); }
    input, select { font: inherit; color: var(--uui-color-text); background: var(--uui-color-surface);
      border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); padding: 9px 12px; width: 100%; box-sizing: border-box; min-height: 36px; }
    input:focus-visible, select:focus-visible, button:focus-visible, a:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
    .site-select { width: min(100%, 360px); }
    form { max-width: 520px; }
    form label:not(:first-child) { margin-top: var(--uui-size-space-4); }
    .primary { font: inherit; font-weight: 600; border: 0; border-radius: var(--uui-border-radius); cursor: pointer;
      padding: 10px 16px; background: var(--uui-color-positive); color: var(--uui-color-positive-contrast); }
    .primary:disabled { opacity: .55; cursor: not-allowed; }
    .empty { padding: var(--uui-size-layout-2) var(--uui-size-space-4); text-align: center; }
    .empty uui-icon, .empty umb-icon { font-size: 36px; color: var(--uui-color-text-alt); margin-bottom: var(--uui-size-space-3); }
    .empty p { color: var(--uui-color-text-alt); }
    .empty-filter { text-align: center; padding: var(--uui-size-layout-1) var(--uui-size-space-4); color: var(--uui-color-text-alt); }
    .empty-filter umb-icon { font-size: 24px; display: block; margin-bottom: var(--uui-size-space-2); }
    .filter-bar { display: flex; gap: var(--uui-size-space-3); flex-wrap: wrap; align-items: center; margin-bottom: var(--uui-size-space-3); }
    .search-wrap { position: relative; flex: 1; min-width: 180px; max-width: 320px; }
    .search-wrap umb-icon { position: absolute; left: 10px; top: 50%; transform: translateY(-50%); font-size: 14px; color: var(--uui-color-text-alt); pointer-events: none; }
    .search-wrap input { padding-left: 32px; width: 100%; }
    .status-select { width: auto; min-width: 140px; flex: none; }
    .sr-only { position: absolute; width: 1px; height: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0,0,0,0); white-space: nowrap; border: 0; }
    uui-box { min-width: 0; }
    .table-scroll { max-width: 100%; overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; text-align: left; min-width: 620px; }
    th, td { padding: 14px 10px; border-bottom: 1px solid var(--uui-color-border); overflow-wrap: anywhere; }
    thead th { color: var(--uui-color-text-alt); font-weight: 600; }
    tbody th { font-weight: 600; max-width: 350px; }
    .form-link { font: inherit; font-weight: 600; text-align: left; color: var(--uui-color-interactive); background: transparent; border: 0; text-decoration: underline; cursor: pointer; padding: 0; overflow-wrap: anywhere; }
    .form-link:disabled { opacity: .55; cursor: not-allowed; }
    .status { display: inline-block; padding: 4px 9px; border-radius: 16px; background: var(--uui-color-surface-alt); white-space: nowrap; font-size: var(--uui-type-small-size); }
    .draft { border: 1px solid var(--uui-color-border-emphasis); }
    .published { border: 1px solid var(--uui-color-positive); }
    .archived { color: var(--uui-color-text-alt); }
    .row-action { background: transparent; border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); padding: 4px 8px; font-size: 16px; cursor: pointer; color: var(--uui-color-text-alt); }
    .row-action:hover:not(:disabled) { border-color: var(--uui-color-interactive); color: var(--uui-color-interactive); }
    .row-action:disabled { opacity: .4; cursor: not-allowed; }
    footer { padding-top: var(--uui-size-space-5); }
    .error, .notice { margin: 0; padding: var(--uui-size-space-4); background: var(--uui-color-surface); border-left: 4px solid var(--uui-color-danger); }
    .notice { border-color: var(--uui-color-positive); }
  `];
}
declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-forms": InqivoFormsElement; } }
export default InqivoFormsElement;
export { InqivoFormsElement as element };
