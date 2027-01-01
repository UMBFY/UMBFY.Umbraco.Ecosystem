import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { FormsError, type SiteRoot } from "../api/inqivo-forms.js";
import { InqivoAnalyticsApi, analyticsRange, shiftUtcDate, type AnalyticsSnapshot, type SubmissionAnalytics } from "../api/inqivo-analytics.js";

const ROOT_SIZE = 100;
const number = new Intl.NumberFormat();
const today = () => new Date().toISOString().slice(0, 10);

@customElement("umbfy-inqivo-analytics")
export class InqivoAnalyticsElement extends UmbLitElement {
  @state() private _sites: SiteRoot[] = [];
  @state() private _root = "";
  @state() private _sitePage = 1;
  @state() private _siteTotal = 0;
  @state() private _from = shiftUtcDate(today(), -29);
  @state() private _through = today();
  @state() private _snapshot?: AnalyticsSnapshot;
  @state() private _busy = true;
  @state() private _error = "";
  #request?: AbortController;

  override connectedCallback(): void { super.connectedCallback(); void this.#loadSites(1); }
  override disconnectedCallback(): void {
    this.#request?.abort(); this.#request = undefined;
    this._sites = []; this._root = ""; this._snapshot = undefined;
    super.disconnectedCallback();
  }
  #begin() {
    this.#request?.abort();
    const request = new AbortController(); this.#request = request;
    this._busy = true; this._snapshot = undefined; this._error = "";
    return request;
  }
  #current(request: AbortController): boolean { return this.isConnected && this.#request === request && !request.signal.aborted; }
  async #api(signal: AbortSignal) {
    const auth = await this.getContext(UMB_AUTH_CONTEXT); signal.throwIfAborted();
    if (!auth) throw new FormsError("unauthorized");
    return new InqivoAnalyticsApi(auth.getOpenApiConfiguration());
  }
  #failed(request: AbortController, error: unknown) {
    if (!this.#current(request)) return;
    this._snapshot = undefined;
    const kind = error instanceof FormsError ? error.kind : "failed";
    this._error = kind === "forbidden" ? "You do not have access to these analytics."
      : kind === "unauthorized" ? "Your session has expired. Sign in again."
      : kind === "invalid" ? "Select a valid UTC date range of up to 90 days."
      : "Unable to load analytics. Refresh and try again.";
    if (kind === "forbidden" || kind === "unauthorized") { this._sites = []; this._root = ""; this._siteTotal = 0; }
  }
  async #read(api: InqivoAnalyticsApi, request: AbortController) {
    const range = analyticsRange(this._from, this._through, today());
    if (!range) throw new FormsError("invalid");
    const result = await api.read(this._root, range.from, range.before, request.signal);
    if (this.#current(request)) this._snapshot = result;
  }
  async #loadSites(page: number) {
    const request = this.#begin(); this._sites = []; this._siteTotal = 0;
    try {
      const api = await this.#api(request.signal);
      const result = await api.sites(page, ROOT_SIZE, request.signal);
      if (!this.#current(request)) return;
      this._sites = result.items; this._sitePage = page; this._siteTotal = result.total;
      this._root = result.items.some(site => site.key === this._root) ? this._root : result.items[0]?.key ?? "";
      if (this._root) await this.#read(api, request);
    } catch (error) { this.#failed(request, error); }
    finally { if (this.#current(request)) this._busy = false; }
  }
  async #load(root = this._root) {
    if (!this._sites.some(site => site.key === root)) return;
    const request = this.#begin(); this._root = root;
    try { await this.#read(await this.#api(request.signal), request); }
    catch (error) { this.#failed(request, error); }
    finally { if (this.#current(request)) this._busy = false; }
  }
  #setDate(which: "from" | "through", value: string) {
    this.#request?.abort(); this.#request = undefined;
    this._busy = false; this._snapshot = undefined; this._error = "";
    if (which === "from") this._from = value; else this._through = value;
  }
  #preset(days: number) {
    this._through = today(); this._from = shiftUtcDate(this._through, 1 - days);
    void this.#load();
  }
  #metrics(items: Array<[string, number]>) {
    return html`<dl class="metrics">${items.map(([label, value]) => html`<div><dt>${label}</dt><dd>${number.format(value)}</dd></div>`)}</dl>`;
  }
  #submissions(data: SubmissionAnalytics) {
    const max = Math.max(1, ...data.days.map(day => day.count));
    return html`<uui-box headline="Accepted submissions" data-testid="inqivo-analytics-submissions">
      <div class="total">${number.format(data.total)}</div>
      <p class="muted">Retained submissions accepted in the selected UTC dates.</p>
      ${data.total === 0 ? html`<p class="empty">No submissions in this period.</p>` : html`
        <div class="chart" role="img" aria-label="Daily accepted submissions; exact values in the table below">
          ${data.days.map(day => html`<div class="bar-slot" title=${day.date + ": " + number.format(day.count)}
            ><div class="bar" style=${"height:" + (day.count / max * 100) + "%"}></div></div>`)}
        </div>
        <div class="axis"><span>${data.days[0]?.date}</span><span>${data.days[data.days.length - 1]?.date}</span></div>
      `}
      <details><summary>Daily counts</summary><table><thead><tr><th scope="col">Date (UTC)</th><th scope="col">Submissions</th></tr></thead><tbody>
        ${data.days.map(day => html`<tr><th scope="row">${day.date}</th><td>${number.format(day.count)}</td></tr>`)}
      </tbody></table></details>
    </uui-box>`;
  }
  #panels(snapshot: AnalyticsSnapshot) {
    const lead = snapshot.leads, workflow = snapshot.workflows;
    return html`<div class="panels">
      ${snapshot.submissions ? this.#submissions(snapshot.submissions) : nothing}
      ${lead ? html`<uui-box headline="Lead pipeline" data-testid="inqivo-analytics-leads">
        <p class="muted">Current status of leads created in the selected dates.</p>
        ${this.#metrics([["New", lead.new], ["Contacted", lead.contacted], ["Qualified", lead.qualified], ["Won", lead.won], ["Lost", lead.lost], ...(lead.unknown ? [["Unknown", lead.unknown] as [string, number]] : [])])}
        <div class="follow-up"><span>Overdue follow-ups as of ${snapshot.asOf} UTC</span><strong>${number.format(lead.overdue)}</strong></div>
      </uui-box>` : nothing}
      ${workflow ? html`<uui-box headline="Workflow outcomes" data-testid="inqivo-analytics-workflows">
        <p class="muted">Current state of executions created in the selected dates.</p>
        ${this.#metrics([["Pending", workflow.pending], ["Running", workflow.running], ["Succeeded", workflow.succeeded], ["Dead-lettered", workflow.deadLettered], ...(workflow.unknown ? [["Unknown", workflow.unknown] as [string, number]] : [])])}
      </uui-box>` : nothing}
    </div>`;
  }
  override render() {
    const valid = !!analyticsRange(this._from, this._through, today());
    return html`<main aria-label="Inqivo analytics" data-testid="inqivo-analytics">
      <header><div><h1>Analytics</h1><p class="muted">Submissions, lead pipeline and workflow health.</p></div>
        <uui-button label="Refresh analytics" look="secondary" ?disabled=${this._busy} @click=${() => void this.#loadSites(this._sitePage)}>Refresh</uui-button>
      </header>
      ${this._sites.length ? html`<uui-box><form class="filters" @submit=${(event: SubmitEvent) => { event.preventDefault(); void this.#load(); }}>
        <label>Site <select aria-label="Site" ?disabled=${this._busy} .value=${this._root}
          @change=${(e: Event) => void this.#load((e.target as HTMLSelectElement).value)}>${this._sites.map(site => html`<option value=${site.key} ?selected=${site.key === this._root}>${site.name}</option>`)}</select></label>
        ${this._siteTotal > ROOT_SIZE ? html`<uui-button type="button" label="Previous sites" ?disabled=${this._busy || this._sitePage === 1} @click=${() => void this.#loadSites(this._sitePage - 1)}>Previous</uui-button>
          <uui-button type="button" label="Next sites" ?disabled=${this._busy || this._sitePage * ROOT_SIZE >= this._siteTotal} @click=${() => void this.#loadSites(this._sitePage + 1)}>Next</uui-button>` : nothing}
        <label>From (UTC)<input type="date" aria-label="From (UTC)" min="2000-01-01" max=${today()} .value=${this._from}
          ?disabled=${this._busy} @change=${(e: Event) => this.#setDate("from", (e.target as HTMLInputElement).value)}></label>
        <label>Through (UTC)<input type="date" aria-label="Through (UTC)" min="2000-01-01" max=${today()} .value=${this._through}
          ?disabled=${this._busy} @change=${(e: Event) => this.#setDate("through", (e.target as HTMLInputElement).value)}></label>
        <uui-button type="submit" label="Apply date range" look="primary" ?disabled=${!valid || this._busy}>Apply</uui-button>
        <div class="presets">${[7, 30, 90].map(days => html`<uui-button type="button" label=${"Last " + days + " days"} look="secondary" ?disabled=${this._busy} @click=${() => this.#preset(days)}>${days} days</uui-button>`)}</div>
        ${!valid ? html`<p class="muted">Choose up to 90 days, ending no later than today.</p>` : nothing}
      </form></uui-box>` : nothing}
      ${this._busy ? html`<p role="status"><uui-loader></uui-loader> Loading analytics…</p>`
        : this._error ? html`<p role="alert">${this._error}</p>`
        : this._snapshot ? this.#panels(this._snapshot)
        : this._sites.length ? html`<p role="status">Apply the date range to view analytics.</p>`
        : html`<p role="status">No sites with analytics access are available.</p>`}
    </main>`;
  }
  static override styles = [UmbTextStyles, css`
    :host { display: block; width: 100%; min-width: 0; color: var(--uui-color-text); }
    main { box-sizing: border-box; width: 100%; padding: var(--uui-size-layout-1); }
    header { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 12px; margin-bottom: 20px; }
    h1, p { margin: 0; }
    .muted { color: var(--uui-color-text-alt); margin-top: 4px; }
    .filters { display: flex; align-items: end; flex-wrap: wrap; gap: 12px; }
    label { display: grid; gap: 4px; font-weight: 600; min-width: 0; }
    select, input { box-sizing: border-box; max-width: 100%; min-height: 34px; color: var(--uui-color-text); background: var(--uui-color-surface); border: 1px solid var(--uui-color-border); border-radius: 3px; padding: 4px 8px; font: inherit; }
    select { width: min(240px, 100%); }
    .presets { display: flex; flex-wrap: wrap; gap: 4px; }
    .panels { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(340px, 100%), 1fr)); gap: 16px; margin-top: 16px; align-items: start; }
    [data-testid="inqivo-analytics-submissions"] { grid-column: 1 / -1; min-width: 0; }
    .total { font-size: 36px; font-weight: 700; line-height: 1.2; }
    .chart { display: flex; align-items: end; gap: 2px; height: 150px; margin-top: 18px; border-bottom: 1px solid var(--uui-color-border); }
    .bar-slot { flex: 1 1 0; height: 100%; min-width: 0; display: flex; align-items: end; }
    .bar { width: 100%; background: var(--uui-color-selected); border-radius: 2px 2px 0 0; }
    .axis { display: flex; justify-content: space-between; gap: 8px; margin-top: 4px; color: var(--uui-color-text-alt); font-size: 12px; }
    .empty { margin: 16px 0; }
    details { margin-top: 16px; } summary { cursor: pointer; font-weight: 600; }
    table { width: 100%; border-collapse: collapse; margin-top: 8px; text-align: left; } th, td { padding: 6px; border-bottom: 1px solid var(--uui-color-border); }
    .metrics { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; margin: 16px 0 0; }
    .metrics div { padding: 12px; border: 1px solid var(--uui-color-border); border-radius: 4px; }
    dt { font-weight: 600; color: var(--uui-color-text-alt); } dd { margin: 4px 0 0; font-size: 24px; font-weight: 700; overflow-wrap: anywhere; }
    .follow-up { display: flex; align-items: center; justify-content: space-between; gap: 12px; margin-top: 16px; padding-top: 12px; border-top: 1px solid var(--uui-color-border); }
    .follow-up strong { font-size: 20px; }
    [role="status"], [role="alert"] { margin-top: 12px; }
    @media (max-width: 520px) { .filters { align-items: stretch; flex-direction: column; } select { width: 100%; } }
  `];
}

declare global { interface HTMLElementTagNameMap { "umbfy-inqivo-analytics": InqivoAnalyticsElement; } }
export default InqivoAnalyticsElement;
export { InqivoAnalyticsElement as element };
