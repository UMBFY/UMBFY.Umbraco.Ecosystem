import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { InqivoFormsApi, FormsError, type FormSummary, type SiteRoot } from "../api/inqivo-forms.js";
import { FORMS_CHANGED, formHref, formLocation } from "./inqivo-form-route.js";

const SIZE = 30;
const SITE_SIZE = 100;

/** Optional child navigation. The Hub knows only the registered tag and parent address.
 * Never reads submissions, and all form/site lists use the existing authorized Forms API. */
@customElement("umbfy-inqivo-form-navigation")
export class InqivoFormNavigationElement extends UmbLitElement {
  @property({ attribute: "base-path" }) basePath = "";
  @state() private _sites: SiteRoot[] = [];
  @state() private _root = "";
  @state() private _items: FormSummary[] = [];
  @state() private _sitePage = 1;
  @state() private _siteTotal = 0;
  @state() private _page = 1;
  @state() private _total = 0;
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _location = window.location.pathname;
  #request?: AbortController;

  #onNavigate = () => {
    this._location = window.location.pathname;
    const root = formLocation(this._location)?.root;
    if (root && root !== this._root && this._sites.some(site => site.key === root)) void this.#loadForms(root, 1);
  };
  #onChanged = (event: Event) => {
    const root = (event as CustomEvent<{ root?: string }>).detail?.root;
    if (root && this._sites.some(site => site.key === root)) void this.#loadForms(root, 1);
  };
  override connectedCallback(): void {
    super.connectedCallback();
    window.addEventListener("changestate", this.#onNavigate);
    window.addEventListener(FORMS_CHANGED, this.#onChanged);
    this._location = window.location.pathname;
    void this.#loadSites(1);
  }
  override disconnectedCallback(): void {
    this.#request?.abort(); this.#request = undefined;
    window.removeEventListener("changestate", this.#onNavigate);
    window.removeEventListener(FORMS_CHANGED, this.#onChanged);
    this._sites = []; this._items = []; this._root = ""; this._total = 0; this._siteTotal = 0;
    super.disconnectedCallback();
  }
  #begin() {
    this.#request?.abort();
    const request = new AbortController();
    this.#request = request; this._items = []; this._total = 0; this._loading = true; this._error = "";
    return request;
  }
  #current(request: AbortController) { return this.isConnected && this.#request === request && !request.signal.aborted; }
  async #api(request: AbortController) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    request.signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoFormsApi(auth.getOpenApiConfiguration());
  }
  async #readForms(api: InqivoFormsApi, request: AbortController, root: string, page: number) {
    const result = await api.list(root, page, SIZE, request.signal);
    if (!this.#current(request)) return;
    if (result.items.some(item => item.siteRootKey !== root)) throw new FormsError("failed");
    this._items = result.items; this._total = result.total;
  }
  #failure(error: unknown) {
    this._items = []; this._total = 0;
    if (error instanceof FormsError && (error.kind === "unauthorized" || error.kind === "forbidden")) {
      this._sites = []; this._root = ""; this._siteTotal = 0;
    }
    this._error = "Unable to load forms. Refresh to retry.";
  }
  async #loadSites(page: number) {
    const request = this.#begin();
    this._sites = []; this._sitePage = page; this._siteTotal = 0;
    try {
      const api = await this.#api(request);
      const result = await api.sites(page, SITE_SIZE, request.signal);
      if (!this.#current(request)) return;
      this._sites = result.items; this._siteTotal = result.total;
      const active = formLocation(this._location)?.root;
      const preference = active ?? this._root;
      this._root = result.items.some(item => item.key === preference) ? preference : result.items[0]?.key ?? "";
      this._page = 1;
      if (this._root) await this.#readForms(api, request, this._root, 1);
    } catch (error) { if (this.#current(request)) this.#failure(error); }
    finally { if (this.#current(request)) this._loading = false; }
  }
  async #loadForms(root: string, page: number) {
    if (!this._sites.some(site => site.key === root)) return;
    const request = this.#begin(); this._root = root; this._page = page;
    try { await this.#readForms(await this.#api(request), request, root, page); }
    catch (error) { if (this.#current(request)) this.#failure(error); }
    finally { if (this.#current(request)) this._loading = false; }
  }
  override render() {
    return html`<section aria-label="Forms navigation" data-testid="inqivo-form-navigation">
      ${this._sites.length > 1 ? html`<label for="form-nav-site">Site</label><select id="form-nav-site" .value=${this._root} ?disabled=${this._loading}
        @change=${(event: Event) => void this.#loadForms((event.target as HTMLSelectElement).value, 1)}>
        ${this._sites.map(site => html`<option value=${site.key} ?selected=${site.key === this._root}>${site.name}</option>`)}
      </select>` : nothing}
      ${this._siteTotal > SITE_SIZE ? html`<div class="pager"><button type="button" ?disabled=${this._loading || this._sitePage === 1} @click=${() => void this.#loadSites(this._sitePage - 1)}>Previous sites</button>
        <button type="button" ?disabled=${this._loading || this._sitePage * SITE_SIZE >= this._siteTotal} @click=${() => void this.#loadSites(this._sitePage + 1)}>Next sites</button></div>` : nothing}
      ${this._loading ? html`<p role="status">Loading forms…</p>` : this._error ? html`<p role="alert">${this._error}</p><button type="button" @click=${() => void this.#loadSites(this._sitePage)}>Refresh forms</button>` :
        this._items.length && this.basePath ? html`<ul>${this._items.map(form => {
          const href = formHref(this.basePath, form.siteRootKey, form.id);
          const active = this._location.replace(/\/$/, "") === href;
          return html`<li><a href=${href} aria-current=${active ? "page" : "false"} class=${active ? "active" : ""}
            aria-label=${form.displayName} aria-description=${form.archivedUtc ? "Archived" : nothing}
            title=${form.displayName}><umb-icon name="icon-document"></umb-icon><span>${form.displayName}</span>${form.archivedUtc ? html`<small aria-hidden="true">Archived</small>` : nothing}</a></li>`;
        })}</ul>` : html`<p>No forms available.</p>`}
      ${this._total > SIZE ? html`<div class="pager"><button type="button" ?disabled=${this._loading || this._page === 1} @click=${() => void this.#loadForms(this._root, this._page - 1)}>Previous forms</button>
        <button type="button" ?disabled=${this._loading || this._page * SIZE >= this._total} @click=${() => void this.#loadForms(this._root, this._page + 1)}>Next forms</button></div>` : nothing}
    </section>`;
  }
  static override styles = css`
    :host { display:block; color:var(--uui-color-text); min-width:0; }
    section { padding-inline-start:var(--uui-size-space-3); border-inline-start:1px solid var(--uui-color-divider); }
    select { max-width:100%; width:100%; padding:5px; color:var(--uui-color-text); background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); font:inherit; }
    label,p,small { font-size:var(--uui-type-small-size); color:var(--uui-color-text-alt); } p { margin:8px 0; }
    ul { list-style:none; padding:0; margin:4px 0; } a { display:flex; align-items:center; gap:6px; min-height:34px; text-decoration:none; padding:4px 6px; color:var(--uui-color-interactive); border-radius:var(--uui-border-radius); }
    a span { overflow-wrap:anywhere; flex:1; } umb-icon { flex:none; }
    a:hover { background:var(--uui-color-surface-emphasis); } a.active { background:var(--uui-color-current); color:var(--uui-color-current-contrast); font-weight:600; } a.active small { color:inherit; }
    button { font:inherit; cursor:pointer; background:var(--uui-color-surface); color:var(--uui-color-text); border:1px solid var(--uui-color-border); border-radius:3px; padding:3px; }
    button:disabled { opacity:.5; cursor:not-allowed; } .pager { display:flex; gap:4px; flex-wrap:wrap; margin-top:4px; }
    a:focus-visible, button:focus-visible, select:focus-visible { outline:2px solid var(--uui-color-focus); outline-offset:1px; }
  `;
}
declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-form-navigation": InqivoFormNavigationElement; } }
