import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_CONFIRM_MODAL, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError, type SiteRoot } from "../api/inqivo-forms.js";
import { InqivoLeadsApi, leadError, leadStatuses, statusLabel, type LeadCapabilities, type LeadRecordKind, type ContactSummary, type LeadRecord, type LeadStatus, type LeadWorkFilter, type LeadErasure, type LeadPrivacyMatch } from "../api/inqivo-leads.js";
import { INQIVO_LEAD_RECORD_MODAL } from "./inqivo-lead-record.modal.token.js";

const SIZE = 20, ROOT_SIZE = 100;
const date = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

@customElement("umbfy-inqivo-leads")
export class InqivoLeadsElement extends UmbLitElement {
  @state() private _sites: SiteRoot[] = [];
  @state() private _sitePage = 1;
  @state() private _siteTotal = 0;
  @state() private _root = "";
  @state() private _kind: LeadRecordKind = "opportunities";
  @state() private _search = "";
  @state() private _status: LeadStatus | "" = "";
  @state() private _workFilter: LeadWorkFilter = "all";
  @state() private _audit = false;
  @state() private _privacy = false;
  @state() private _privacyKind: "id" | "email" = "id";
  @state() private _privacyQuery = "";
  @state() private _privacyItems: LeadPrivacyMatch[] = [];
  @state() private _privacyMessage = "";
  #confirming = false;
  @state() private _erasures: LeadErasure[] = [];
  @state() private _items: (LeadRecord | ContactSummary)[] = [];
  @state() private _cap?: LeadCapabilities;
  @state() private _page = 1;
  @state() private _total = 0;
  @state() private _busy = false;
  @state() private _error = "";
  #request?: AbortController;
  #sidebar?: AbortController;

  override connectedCallback(): void { super.connectedCallback(); void this.#loadSites(1); }
  override disconnectedCallback(): void {
    this.#request?.abort(); this.#sidebar?.abort(); this._items = []; this._sites = [];
    this._root = ""; this._search = ""; this._cap = undefined; this._erasures = []; this._audit = false; this._workFilter = "all";
    this._privacy = false; this._privacyQuery = ""; this._privacyItems = []; this._privacyMessage = "";
    super.disconnectedCallback();
  }
  #begin() {
    this.#request?.abort(); this.#sidebar?.abort(); this.#sidebar = undefined;
    const request = new AbortController(); this.#request = request;
    this._busy = true; this._items = []; this._erasures = []; this._total = 0; this._cap = undefined; this._error = "";
    this._privacyItems = []; this._privacyMessage = "";
    return request;
  }
  #current(request: AbortController) { return this.isConnected && this.#request === request && !request.signal.aborted; }
  async #api(signal: AbortSignal) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT); signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoLeadsApi(auth.getOpenApiConfiguration());
  }
  async #read(api: InqivoLeadsApi, request: AbortController) {
    const cap = await api.access(this._root, request.signal);
    if (!this.#current(request)) return;
    if (this._audit && cap.canDelete) {
      const result = await api.erasures(this._root, this._page, SIZE, request.signal);
      if (this.#current(request)) { this._cap = cap; this._erasures = result.items; this._total = result.total; }
      return;
    }
    if (this._audit) this._audit = false;
    if (!cap.crmEnabled || this._privacy) {
      this._privacy = cap.canDelete && (this._privacy || !cap.crmEnabled);
      this._search = "";
      this._cap = cap;
      if (!cap.crmEnabled || this._privacy) return;
    }
    const result = this._kind === "contacts"
      ? await api.contacts(this._root, this._page, SIZE, this._search.trim(), request.signal)
      : await api.leads(this._root, this._page, SIZE, this._search.trim(), this._status || null, request.signal, this._workFilter);
    if (this.#current(request)) { this._cap = cap; this._items = result.items; this._total = result.total; }
  }
  #failed(request: AbortController, error: unknown) {
    if (!this.#current(request)) return;
    this._items = []; this._erasures = []; this._cap = undefined; this._total = 0; this._error = leadError(error);
    if (error instanceof FormsError && (error.kind === "forbidden" || error.kind === "unauthorized")) {
      this._sites = []; this._root = ""; this._siteTotal = 0; this._search = ""; this._privacyQuery = "";
    }
  }
  async #loadSites(page: number) {
    const request = this.#begin(); this._sites = []; this._siteTotal = 0; this._search = ""; this._privacyQuery = ""; this._privacy = false;
    try {
      const api = await this.#api(request.signal);
      const result = await api.sites(page, ROOT_SIZE, request.signal);
      if (!this.#current(request)) return;
      this._sites = result.items; this._sitePage = page; this._siteTotal = result.total;
      this._root = result.items.some(site => site.key === this._root) ? this._root : result.items[0]?.key ?? "";
      this._page = 1;
      if (this._root) await this.#read(api, request);
    } catch (error) { this.#failed(request, error); }
    finally { if (this.#current(request)) this._busy = false; }
  }
  async #load(root = this._root, page = 1) {
    if (!this._sites.some(site => site.key === root)) return;
    const request = this.#begin();
    if (root !== this._root) { this._search = ""; this._status = ""; this._workFilter = "all"; this._audit = false; this._privacy = false; this._privacyQuery = ""; }
    this._root = root; this._page = page;
    try { await this.#read(await this.#api(request.signal), request); }
    catch (error) { this.#failed(request, error); }
    finally { if (this.#current(request)) this._busy = false; }
  }
  async #open(id?: string) {
    if (!this._root || !this._cap?.crmEnabled || this._privacy || this._audit || this._busy || (!id && !this._cap?.canManage) || this.#sidebar) return;
    const owner = new AbortController(); this.#sidebar = owner;
    try {
      await umbOpenModal(this, INQIVO_LEAD_RECORD_MODAL, { data: { root: this._root, kind: this._kind, id, ownerSignal: owner.signal } });
    } catch { /* Refresh even when a mutation was interrupted or the modal was dismissed. */ }
    finally {
      if (this.#sidebar === owner && !owner.signal.aborted && this.isConnected) {
        this.#sidebar = undefined; owner.abort(); void this.#load(this._root, 1);
      }
    }
  }
  async #lookupPrivacy() {
    if (!this._root || !this._privacy || !this._cap?.canDelete || this._busy) return;
    const query = this._privacyQuery.trim(), kind = this._privacyKind, root = this._root;
    if (!query) return;
    const request = this.#begin();
    this._privacyQuery = "";
    try {
      const api = await this.#api(request.signal);
      const cap = await api.access(root, request.signal);
      if (!this.#current(request)) return;
      if (!cap.canDelete) throw new FormsError("forbidden");
      this._cap = cap;
      const result = await api.privacyLookup(root, kind === "id" ? query : null, kind === "email" ? query : null, request.signal);
      if (!this.#current(request)) return;
      this._privacyItems = result.items;
      this._privacyMessage = result.truncated
        ? "Matches are limited. Erase confirmed records, then repeat the exact lookup."
        : result.items.length ? "Verify the identifiers before erasing. Linked leads must be erased before their contact." : "No matching records.";
    } catch (error) { this.#failed(request, error); }
    finally { if (this.#current(request)) this._busy = false; }
  }
  async #erasePrivacy(item: LeadPrivacyMatch) {
    if (!this._root || !this._privacy || !this._cap?.canDelete || this._busy || this.#confirming) return;
    const root = this._root;
    this.#confirming = true;
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: {
        headline: "Permanently erase record?", content: html`<p>Erase ${item.kind} ${item.id}? This cannot be undone. Existing ownership and association restrictions still apply.</p>`,
        confirmLabel: "Erase", cancelLabel: "Cancel", color: "danger",
      } });
    } catch { return; }
    finally { this.#confirming = false; }
    if (!this.isConnected || this._root !== root || !this._privacy || !this._cap?.canDelete || this._busy || !this._privacyItems.includes(item)) return;
    const request = this.#begin();
    try {
      const api = await this.#api(request.signal);
      const cap = await api.access(root, request.signal);
      if (!this.#current(request)) return;
      if (!cap.canDelete) throw new FormsError("forbidden");
      if (item.kind === "contact" && item.expectedUpdatedUtc)
        await api.eraseContact(root, item.id, item.expectedUpdatedUtc, request.signal);
      else if (item.kind === "lead" && item.expectedRevision !== null)
        await api.eraseLead(root, item.id, item.expectedRevision, request.signal);
      else if (item.kind === "note" && item.leadId && item.expectedRevision !== null)
        await api.eraseNote(root, item.leadId, item.id, item.expectedRevision, request.signal);
      else throw new FormsError("invalid");
      if (!this.#current(request)) return;
      this._cap = cap;
      this._privacyMessage = "Record erased. Repeat the exact lookup for fresh identifiers and revisions.";
    } catch (error) { this.#failed(request, error); }
    finally { if (this.#current(request)) this._busy = false; }
  }
  #privacyPanel() {
    return html`<uui-box><h2>Privacy lookup</h2>
      <p class="muted">For authorized erasure only. Search using a known record ID or exact contact email. Names, messages and CRM details are not shown.</p>
      <form class="toolbar" @submit=${(e: SubmitEvent) => { e.preventDefault(); void this.#lookupPrivacy(); }}>
        <label>Lookup by<select .value=${this._privacyKind} @change=${(e: Event) => { this._privacyKind = (e.target as HTMLSelectElement).value as "id" | "email"; this._privacyQuery = ""; this._privacyItems = []; this._privacyMessage = ""; }}><option value="id">Record ID</option><option value="email">Exact email</option></select></label>
        <label class="search">${this._privacyKind === "id" ? "Known record ID" : "Exact email"}<input autocomplete="off" maxlength="254" required .value=${this._privacyQuery} @input=${(e: Event) => this._privacyQuery = (e.target as HTMLInputElement).value}></label>
        <button class="apply" type="submit">Find records</button>
      </form>
      <p role="status">${this._privacyMessage}</p>
      ${this._privacyItems.length ? html`<div class="table"><table><thead><tr><th>Kind</th><th>Record ID</th><th></th></tr></thead><tbody>
        ${this._privacyItems.map(item => html`<tr><td>${item.kind}</td><td>${item.id}</td><td><uui-button color="danger" look="secondary" label="Erase record" @click=${() => void this.#erasePrivacy(item)}>Erase</uui-button></td></tr>`)}
      </tbody></table></div>` : nothing}
    </uui-box>`;
  }
  override render() {
    const contacts = this._kind === "contacts";
    return html`<section class="page" aria-label="Leads and contacts" data-testid="inqivo-leads">
      <header class="heading"><div><h1>Leads</h1><p class="muted">Manage opportunities and contacts for the selected site.</p></div>
        ${this._cap?.canManage && !this._audit && !this._privacy ? html`<uui-button look="primary" color="positive" label=${contacts ? "Create contact" : "Create lead"} ?disabled=${this._busy} @click=${() => void this.#open()}>${contacts ? "Create contact" : "Create lead"}</uui-button>` : nothing}
      </header>
      <uui-box>
        <div class="toolbar">
          <label>Site <select aria-label="Site" .value=${this._root} ?disabled=${this._busy || !this._sites.length} @change=${(e: Event) => void this.#load((e.target as HTMLSelectElement).value)}>${this._sites.map(s => html`<option value=${s.key} ?selected=${s.key === this._root}>${s.name}</option>`)}</select></label>
          ${this._siteTotal > ROOT_SIZE ? html`<uui-button label="Previous sites" ?disabled=${this._sitePage === 1 || this._busy} @click=${() => void this.#loadSites(this._sitePage - 1)}>Previous sites</uui-button><uui-button label="Next sites" ?disabled=${this._sitePage * ROOT_SIZE >= this._siteTotal || this._busy} @click=${() => void this.#loadSites(this._sitePage + 1)}>Next sites</uui-button>` : nothing}
          <uui-button label="Refresh" look="secondary" ?disabled=${this._busy} @click=${() => void this.#loadSites(this._sitePage)}>Refresh</uui-button>
        </div>
        <div class="tabs" role="group" aria-label="Record type">
          ${this._cap?.crmEnabled ? html`<uui-button label="Leads" look=${contacts || this._audit || this._privacy ? "secondary" : "primary"} ?disabled=${this._busy} @click=${() => { this._audit = false; this._privacy = false; this._privacyQuery = ""; this._kind = "opportunities"; this._search = ""; void this.#load(); }}>Leads</uui-button>
          <uui-button label="Contacts" look=${contacts && !this._audit && !this._privacy ? "primary" : "secondary"} ?disabled=${this._busy} @click=${() => { this._audit = false; this._privacy = false; this._privacyQuery = ""; this._kind = "contacts"; this._search = ""; void this.#load(); }}>Contacts</uui-button>` : nothing}
          ${this._cap?.canDelete ? html`<uui-button label="Privacy lookup" look=${this._privacy && !this._audit ? "primary" : "secondary"} ?disabled=${this._busy} @click=${() => { this._audit = false; this._privacy = true; this._privacyQuery = ""; void this.#load(); }}>Privacy lookup</uui-button>` : nothing}
          ${this._cap?.canDelete ? html`<uui-button label="Deletion history" look=${this._audit ? "primary" : "secondary"} ?disabled=${this._busy} @click=${() => { this._audit = true; this._privacy = false; this._privacyQuery = ""; void this.#load(); }}>Deletion history</uui-button>` : nothing}
        </div>
        ${this._root && !this._audit && !this._privacy && this._cap?.crmEnabled ? html`<form class="toolbar" @submit=${(e: SubmitEvent) => { e.preventDefault(); void this.#load(); }}>
          <label class="search">Search by name<input maxlength="200" .value=${this._search} @input=${(e: Event) => this._search = (e.target as HTMLInputElement).value} ?disabled=${this._busy}></label>
          ${contacts ? nothing : html`<label>Status<select .value=${this._status} @change=${(e: Event) => this._status = (e.target as HTMLSelectElement).value as LeadStatus | ""} ?disabled=${this._busy}><option value="">All statuses</option>${leadStatuses.map(s => html`<option value=${s} ?selected=${s === this._status}>${statusLabel(s)}</option>`)}</select></label>`}
          ${contacts ? nothing : html`<label>Follow-up / owner<select aria-label="Lead work filter" .value=${this._workFilter}
            @change=${(e: Event) => this._workFilter = (e.target as HTMLSelectElement).value as LeadWorkFilter} ?disabled=${this._busy}>
            ${[["all", "All leads"], ["mine", "My leads"], ["unassigned", "Unassigned"], ["upcoming", "Upcoming follow-ups"], ["overdue", "Overdue follow-ups"]].map(([value, label]) => html`<option value=${value} ?selected=${value === this._workFilter}>${label}</option>`)}
          </select></label>`}
          <button type="submit" class="apply" ?disabled=${this._busy}>Apply filters</button>
        </form>` : nothing}
      </uui-box>
      ${this._busy ? html`<uui-box><p role="status"><uui-loader></uui-loader> Loading…</p></uui-box>` : this._error ? html`<uui-box><p role="alert">${this._error}</p></uui-box>` : !this._root ? html`<uui-box><p>No authorized site is available.</p></uui-box>` : html`
        ${this._cap && !this._cap.crmEnabled ? html`<uui-box><p role="status">An active Inqivo Pro licence is required for CRM. Existing records are retained and will become available after renewal.</p></uui-box>` : nothing}
        ${this._privacy && !this._audit && this._cap?.canDelete ? this.#privacyPanel() : (this._audit || this._cap?.crmEnabled) ? html`
        <uui-box><div class="results"><h2>${this._audit ? "Deletion history" : contacts ? "Contacts" : "Leads"} <span class="muted">(${this._total})</span></h2></div>
          ${this._audit ? html`<p class="muted">Metadata only. Deleted records and note text are not retained here.</p>
            ${this._erasures.length ? html`<div class="table"><table><thead><tr><th>Operation</th><th>Date</th><th>Actor key</th></tr></thead>
              <tbody>${this._erasures.map(e => html`<tr><td>${e.kind === "lead" ? "Lead deleted" : e.kind === "contact" ? "Contact deleted" : "Note deleted"}</td><td>${date.format(new Date(e.occurredUtc))}</td><td>${e.actorKey}</td></tr>`)}</tbody></table></div>` : html`<p>No deletion events.</p>`}`
          : this._items.length ? html`<div class="table"><table><thead><tr><th>Name</th>${contacts ? nothing : html`<th>Status</th><th>Owner</th><th>Follow-up (UTC)</th>`}<th>Updated</th><th></th></tr></thead>
          <tbody>${this._items.map(item => html`<tr><td><button class="record" type="button" @click=${() => void this.#open(item.id)}>${item.displayName}</button></td>
            ${"status" in item ? html`<td><span class="status ${item.status}">${statusLabel(item.status)}</span></td><td>${item.assignedToMe ? "Me" : item.hasAssignment ? "Assigned" : "Unassigned"}</td><td>${item.followUpDate ?? "—"}</td>` : nothing}
            <td>${date.format(new Date(item.updatedUtc))}</td><td><uui-button label="Open details" look="secondary" @click=${() => void this.#open(item.id)}>Details</uui-button></td></tr>`)}</tbody></table></div>` : html`<p class="muted">No ${contacts ? "contacts" : "leads"} match the current filters.</p>`}
          ${this._total > SIZE ? html`<div class="pager"><uui-button label="Previous page" ?disabled=${this._page === 1} @click=${() => void this.#load(this._root, this._page - 1)}>Previous</uui-button><span>Page ${this._page}</span><uui-button label="Next page" ?disabled=${this._page * SIZE >= this._total} @click=${() => void this.#load(this._root, this._page + 1)}>Next</uui-button></div>` : nothing}
        </uui-box>` : nothing}`}
    </section>`;
  }
  static override styles = [UmbTextStyles, css`
    :host { display:block; width:100%; min-width:0; }
    .page { display:grid; gap:var(--uui-size-space-4); padding:var(--uui-size-space-5); color:var(--uui-color-text); }
    .heading,.toolbar,.tabs,.pager,.results { display:flex; align-items:center; gap:var(--uui-size-space-3); flex-wrap:wrap; }
    .heading { justify-content:space-between; } h1,h2,p { margin:0; } h1 { font-size:1.6rem; } h2 { font-size:1.1rem; }
    .muted { color:var(--uui-color-text-alt); } .tabs,.toolbar + .toolbar { margin-top:var(--uui-size-space-4); }
    .toolbar { align-items:end; margin-top:var(--uui-size-space-2); } label { display:grid; gap:4px; }
    input,select { font:inherit; color:inherit; background:var(--uui-color-surface); border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); padding:8px; max-width:100%; }
    .apply { padding:8px 14px; border:1px solid var(--uui-color-border); border-radius:var(--uui-border-radius); background:var(--uui-color-surface); color:inherit; cursor:pointer; font:inherit; } .search { flex:1; min-width:200px; } .table { overflow:auto; margin-top:var(--uui-size-space-3); }
    table { width:100%; border-collapse:collapse; text-align:start; } th,td { padding:12px; border-bottom:1px solid var(--uui-color-divider); text-align:start; }
    .record { background:none; border:0; color:var(--uui-color-interactive); cursor:pointer; text-align:start; padding:0; font:inherit; font-weight:600; overflow-wrap:anywhere; }
    .status { border:1px solid var(--uui-color-border); border-radius:999px; padding:4px 10px; white-space:nowrap; }
    .won { color:var(--uui-color-positive); } .lost { color:var(--uui-color-danger); } .pager { justify-content:flex-end; margin-top:12px; }
  `];
}
declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-leads": InqivoLeadsElement; } }
export default InqivoLeadsElement;
export { InqivoLeadsElement as element };
