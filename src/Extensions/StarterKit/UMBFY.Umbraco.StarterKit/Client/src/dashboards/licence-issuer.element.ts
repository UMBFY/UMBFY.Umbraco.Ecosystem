import { css, html, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import { splitList } from "../api/starter-sites.api.js";
import {
  defaultExpiry,
  deletePlan,
  fetchIssuer,
  groupFeatures,
  issueLicence,
  missingForKits,
  savePlan,
  withKitRequirements,
  type IssuedLicence,
  type IssuerData,
  type LicencePlan,
} from "../api/licensing.api.js";

interface PlanDraft {
  id?: string;
  name: string;
  description: string;
  features: string[];
}

/**
 * "Plans & licences" (0.99, UMBFY issuing install only): build plans by ticking the features they include, then
 * issue a signed licence for a customer's production domain.
 */
@customElement("umbfy-sk-licence-issuer")
export class UmbfyLicenceIssuerElement extends UmbLitElement {
  @property({ attribute: false }) getConfig?: StarterKitAuthConfigProvider;

  @state() private _data?: IssuerData;
  @state() private _loadError = false;
  @state() private _draft?: PlanDraft;
  @state() private _planError?: string;
  @state() private _planId = "";
  @state() private _customer = "";
  @state() private _domains = "";
  @state() private _hosts = "";
  @state() private _expires = defaultExpiry();
  @state() private _busy = false;
  @state() private _issueError?: string;
  @state() private _issued?: IssuedLicence;
  @state() private _copied?: string;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #load(): Promise<void> {
    if (!this.getConfig) return;
    try {
      this._data = await fetchIssuer(this.getConfig);
      if (!this._planId && this._data.plans[0]) this._planId = this._data.plans[0].id;
    } catch {
      this._loadError = true;
    }
  }

  #edit(plan?: LicencePlan): void {
    this._planError = undefined;
    this._draft = plan
      ? { id: plan.id, name: plan.name, description: plan.description ?? "", features: [...plan.features] }
      : { name: "", description: "", features: [] };
  }

  #toggle(key: string, on: boolean): void {
    if (!this._draft) return;
    const features = new Set(this._draft.features);
    if (on) features.add(key);
    else features.delete(key);
    this._draft = { ...this._draft, features: [...features] };
  }

  async #savePlan(): Promise<void> {
    if (!this.getConfig || !this._draft) return;
    try {
      const saved = await savePlan(this.getConfig, this._draft);
      this._draft = undefined;
      this._planId = saved.id;
      await this.#load();
    } catch (error) {
      this._planError = (error as Error).message;
    }
  }

  async #deletePlan(plan: LicencePlan): Promise<void> {
    if (!this.getConfig || !confirm(`Delete the plan "${plan.name}"? Licences already issued from it keep working.`)) return;
    await deletePlan(this.getConfig, plan.id);
    if (this._planId === plan.id) this._planId = "";
    await this.#load();
  }

  async #issue(): Promise<void> {
    if (!this.getConfig) return;
    this._busy = true;
    this._issueError = undefined;
    this._issued = undefined;
    try {
      this._issued = await issueLicence(this.getConfig, {
        planId: this._planId,
        customer: this._customer.trim() || undefined,
        domains: splitList(this._domains),
        nonProductionHosts: splitList(this._hosts),
        expiresUtc: new Date(`${this._expires}T23:59:59Z`).toISOString(),
      });
      await this.#load();
    } catch (error) {
      this._issueError = (error as Error).message;
    }
    this._busy = false;
  }

  async #copy(key: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(key);
      this._copied = key;
    } catch {
      this._copied = undefined;
    }
  }

  override render() {
    if (this._loadError) return html`<uui-box><p class="error">Plans could not be loaded.</p></uui-box>`;
    const d = this._data;
    if (!d) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    if (!d.configured) {
      return html`<uui-box headline="Plans & licences"><p class="muted">${d.problem}</p></uui-box>`;
    }
    return html`
      <uui-box headline="Plans">
        <p class="muted">A plan is a package you sell: tick the blocks, modules, looks and starter kits it includes. The basics are in every plan.</p>
        ${d.plans.length
          ? html`<ul class="plans">${d.plans.map(
              (p) => html`<li>
                <div><strong>${p.name}</strong> <span class="muted">· ${p.features.length} features</span>
                  ${p.description ? html`<br /><span class="muted">${p.description}</span>` : nothing}</div>
                <div class="actions">
                  <uui-button look="secondary" compact label="Edit" @click=${() => this.#edit(p)}>Edit</uui-button>
                  <uui-button look="secondary" color="danger" compact label="Delete" @click=${() => this.#deletePlan(p)}>Delete</uui-button>
                </div>
              </li>`,
            )}</ul>`
          : html`<p>No plans yet.</p>`}
        ${this._draft ? this.#renderEditor(d) : html`<uui-button look="primary" label="New plan" @click=${() => this.#edit()}>New plan</uui-button>`}
      </uui-box>

      <uui-box headline="Issue a licence">
        ${d.plans.length
          ? html`<div class="fields">
              <uui-form-layout-item>
                <uui-label slot="label" for="issue-plan" required>Plan</uui-label>
                <uui-select id="issue-plan" .options=${d.plans.map((p) => ({ name: p.name, value: p.id, selected: p.id === this._planId }))}
                  @change=${(e: Event) => (this._planId = (e.target as HTMLSelectElement).value)}></uui-select>
              </uui-form-layout-item>
              <uui-form-layout-item>
                <uui-label slot="label" for="issue-customer">Customer</uui-label>
                <uui-input id="issue-customer" .value=${this._customer} @input=${(e: Event) => (this._customer = (e.target as HTMLInputElement).value)}></uui-input>
              </uui-form-layout-item>
              <uui-form-layout-item>
                <uui-label slot="label" for="issue-domains" required>Production domain</uui-label>
                <span slot="description">e.g. example.com. It also covers www.example.com and staging, UAT and test subdomains (staging.example.com, uat.example.com).</span>
                <uui-input id="issue-domains" .value=${this._domains} placeholder="example.com" @input=${(e: Event) => (this._domains = (e.target as HTMLInputElement).value)}></uui-input>
              </uui-form-layout-item>
              <uui-form-layout-item>
                <uui-label slot="label" for="issue-hosts">Other staging or UAT addresses</uui-label>
                <span slot="description">Optional, for test sites on another domain, e.g. client-uat.azurewebsites.net.</span>
                <uui-input id="issue-hosts" .value=${this._hosts} @input=${(e: Event) => (this._hosts = (e.target as HTMLInputElement).value)}></uui-input>
              </uui-form-layout-item>
              <uui-form-layout-item>
                <uui-label slot="label" for="issue-expires" required>Valid until</uui-label>
                <span slot="description">After this date the licence keeps working for a 14-day grace period.</span>
                <uui-input id="issue-expires" type="date" .value=${this._expires} @input=${(e: Event) => (this._expires = (e.target as HTMLInputElement).value)}></uui-input>
              </uui-form-layout-item>
            </div>
            <uui-button look="primary" color="positive" label="Issue licence" ?disabled=${this._busy || !this._planId || !this._domains.trim()}
              .state=${this._busy ? "waiting" : undefined} @click=${this.#issue}>Issue licence</uui-button>
            ${this._issueError ? html`<div class="notice notice--danger" role="alert">${this._issueError}</div>` : nothing}
            ${this._issued
              ? html`<div class="notice notice--positive" role="status">
                  <strong>Licence ${this._issued.licenceId} issued</strong> (${this._issued.plan}, ${this._issued.domains.join(", ")}). Send this key to the
                  customer; they paste it in UMBFY › Starter Kit › Licence.
                  <textarea readonly rows="4" class="key">${this._issued.key}</textarea>
                  <uui-button look="secondary" label="Copy key" @click=${() => this.#copy(this._issued!.key)}>${this._copied === this._issued.key ? "Copied" : "Copy key"}</uui-button>
                </div>`
              : nothing}`
          : html`<p class="muted">Create a plan first.</p>`}
      </uui-box>

      <uui-box headline="Issued licences (${d.issued.length})">
        ${d.issued.length
          ? html`<table>
              <thead><tr><th>Licence</th><th>Customer</th><th>Plan</th><th>Domains</th><th>Valid until</th><th></th></tr></thead>
              <tbody>${d.issued.map(
                (i) => html`<tr>
                  <td><code>${i.licenceId}</code><br /><span class="muted">${new Date(i.issuedUtc).toLocaleDateString()}</span></td>
                  <td>${i.customer ?? ""}</td>
                  <td>${i.plan}</td>
                  <td>${i.domains.join(", ")}</td>
                  <td>${new Date(i.expiresUtc).toLocaleDateString()}</td>
                  <td><uui-button look="secondary" compact label="Copy key" @click=${() => this.#copy(i.key)}>${this._copied === i.key ? "Copied" : "Copy key"}</uui-button></td>
                </tr>`,
              )}</tbody>
            </table>`
          : html`<p class="muted">None yet.</p>`}
      </uui-box>
    `;
  }

  #renderEditor(d: IssuerData) {
    const draft = this._draft!;
    const missing = missingForKits(draft.features, d.kits);
    return html`
      <div class="editor">
        <h3>${draft.id ? `Edit ${draft.name}` : "New plan"}</h3>
        <div class="fields">
          <uui-form-layout-item>
            <uui-label slot="label" for="plan-name" required>Name</uui-label>
            <uui-input id="plan-name" .value=${draft.name} placeholder="e.g. Business"
              @input=${(e: Event) => (this._draft = { ...draft, name: (e.target as HTMLInputElement).value })}></uui-input>
          </uui-form-layout-item>
          <uui-form-layout-item>
            <uui-label slot="label" for="plan-description">Description</uui-label>
            <uui-input id="plan-description" .value=${draft.description}
              @input=${(e: Event) => (this._draft = { ...draft, description: (e.target as HTMLInputElement).value })}></uui-input>
          </uui-form-layout-item>
        </div>
        <div class="groups">
          ${groupFeatures(d.features).map(
            (g) => html`<fieldset>
              <legend>${g.group}</legend>
              ${g.features.map(
                (f) => html`<uui-checkbox label=${f.name} title=${f.description} ?disabled=${f.core}
                  .checked=${f.core || draft.features.includes(f.key)}
                  @change=${(e: Event) => this.#toggle(f.key, (e.target as HTMLInputElement).checked)}>${f.name}</uui-checkbox>`,
              )}
            </fieldset>`,
          )}
        </div>
        ${missing.length
          ? html`<div class="notice notice--warning" role="status">
              ${missing.map((m) => html`<div>The ${m.kit} starter site uses ${m.missing.length} feature(s) this plan leaves out; they would be hidden on sites created from it.</div>`)}
              <uui-button look="secondary" compact label="Add what the kits need"
                @click=${() => (this._draft = { ...draft, features: withKitRequirements(draft.features, d.kits) })}>Add what the kits need</uui-button>
            </div>`
          : nothing}
        ${this._planError ? html`<div class="notice notice--danger" role="alert">${this._planError}</div>` : nothing}
        <div class="actions">
          <uui-button look="primary" label="Save plan" ?disabled=${!draft.name.trim()} @click=${this.#savePlan}>Save plan</uui-button>
          <uui-button look="secondary" label="Cancel" @click=${() => (this._draft = undefined)}>Cancel</uui-button>
        </div>
      </div>
    `;
  }

  static override styles = css`
    :host { display: block; }
    uui-box { margin-top: var(--uui-size-space-5); }
    .muted { color: var(--uui-color-text-alt); }
    .error { color: var(--uui-color-danger); }
    .plans { list-style: none; padding: 0; margin: 0 0 var(--uui-size-space-5); }
    .plans li { display: flex; justify-content: space-between; gap: var(--uui-size-space-4); padding: var(--uui-size-space-3) 0; border-bottom: 1px solid var(--uui-color-border); }
    .actions { display: flex; gap: var(--uui-size-space-2); align-items: flex-start; flex-wrap: wrap; }
    .editor { border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius-3, 6px); padding: var(--uui-size-space-5); }
    .editor h3 { margin-top: 0; }
    .groups { display: grid; grid-template-columns: repeat(auto-fill, minmax(230px, 1fr)); gap: var(--uui-size-space-4); margin: var(--uui-size-space-4) 0; }
    .groups { align-items: start; }
    fieldset { border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius-3, 6px); display: grid; align-content: start; gap: var(--uui-size-space-1); }
    legend { font-weight: 600; padding: 0 var(--uui-size-space-2); }
    .fields { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 0 var(--uui-size-space-5); }
    .notice { padding: var(--uui-size-space-4) var(--uui-size-space-5); border-radius: var(--uui-border-radius-3, 6px); margin: var(--uui-size-space-4) 0; display: grid; gap: var(--uui-size-space-3); justify-items: start; }
    .notice--positive { background: color-mix(in srgb, var(--uui-color-positive) 12%, transparent); border: 1px solid var(--uui-color-positive); }
    .notice--warning { background: color-mix(in srgb, var(--uui-color-warning) 14%, transparent); border: 1px solid var(--uui-color-warning); }
    .notice--danger { background: color-mix(in srgb, var(--uui-color-danger) 10%, transparent); border: 1px solid var(--uui-color-danger); }
    .key { width: 100%; font-family: monospace; font-size: 12px; word-break: break-all; }
    table { width: 100%; border-collapse: collapse; }
    th, td { text-align: left; padding: var(--uui-size-space-2) var(--uui-size-space-3); border-bottom: 1px solid var(--uui-color-border); vertical-align: top; }
  `;
}

export default UmbfyLicenceIssuerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-licence-issuer": UmbfyLicenceIssuerElement;
  }
}
