import { css, html, customElement, property, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  activateLicence,
  describeMode,
  fetchLicensingStatus,
  groupFeatures,
  refreshSubscription,
  removeLicence,
  type InstalledLicence,
  type LicensingStatus,
  type PortalSubscription,
  describeLimit,
} from "../api/licensing.api.js";
import "./licence-issuer.element.js";

/**
 * "Licence" (0.99): this website's plan, which features it includes, and the licence keys installed here. On the
 * UMBFY issuing install it also shows Plans & licences.
 */
@customElement("umbfy-sk-licence")
export class UmbfyLicenceElement extends UmbLitElement {
  @property({ attribute: false }) getConfig?: StarterKitAuthConfigProvider;
  @property({ type: Boolean }) canCreate = false;

  @state() private _status?: LicensingStatus;
  @state() private _loadError = false;
  @state() private _key = "";
  @state() private _busy = false;
  @state() private _message?: { ok: boolean; text: string };
  @state() private _checking = false;
  @state() private _checkMessage?: { ok: boolean; text: string };

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #load(): Promise<void> {
    if (!this.getConfig || !this.canCreate) return;
    try {
      this._status = await fetchLicensingStatus(this.getConfig);
      this._loadError = false;
    } catch {
      this._loadError = true;
    }
  }

  async #activate(): Promise<void> {
    if (!this.getConfig || !this._key.trim()) return;
    this._busy = true;
    try {
      this._message = { ok: true, text: await activateLicence(this.getConfig, this._key.trim()) };
      this._key = "";
      await this.#load();
    } catch (error) {
      this._message = { ok: false, text: (error as Error).message };
    }
    this._busy = false;
  }

  async #checkSubscription(): Promise<void> {
    if (!this.getConfig) return;
    this._checking = true;
    try {
      this._status = await refreshSubscription(this.getConfig);
      const sub = this._status.subscription;
      this._checkMessage = { ok: true, text: sub?.usable ? `Checked just now: ${sub.plan ?? "subscription"} is active.` : "Checked just now." };
    } catch (error) {
      this._checkMessage = { ok: false, text: (error as Error).message };
    }
    this._checking = false;
  }

  async #remove(licence: InstalledLicence): Promise<void> {
    if (!this.getConfig) return;
    const name = licence.valid ? `${licence.plan} for ${licence.domains.join(", ")}` : "this licence key";
    if (!confirm(`Remove ${name}? The website loses its features straight away.`)) return;
    await removeLicence(this.getConfig, licence.id);
    this._message = undefined;
    await this.#load();
  }

  override render() {
    if (!this.canCreate) return html`<uui-box><p class="muted">Only administrators can see the licence.</p></uui-box>`;
    if (this._loadError) return html`<uui-box><p class="error">The licence could not be loaded. Reload the page and try again.</p></uui-box>`;
    const s = this._status;
    if (!s) return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    const mode = describeMode(s);
    return html`
      <uui-box headline="This website's plan">
        <div class="notice notice--${mode.tone}" role="status">${mode.text}</div>
        ${s.customer || s.expiresUtc
          ? html`<dl>
              ${s.customer ? html`<dt>Licensed to</dt><dd>${s.customer}</dd>` : nothing}
              ${s.expiresUtc ? html`<dt>Valid until</dt><dd>${new Date(s.expiresUtc).toLocaleDateString()}</dd>` : nothing}
            </dl>`
          : nothing}
        <div class="groups">
          ${groupFeatures(s.features).map(
            (g) => html`
              <section>
                <h4>${g.group}</h4>
                <ul class="features">
                  ${g.features.map(
                    (f) => html`<li class=${f.on ? "on" : "off"} title=${f.description}>
                      <uui-icon name=${f.on ? "icon-check" : "icon-lock"} aria-hidden="true"></uui-icon>
                      <span>${f.name}</span><span class="visually-hidden">${f.on ? " (included)" : " (not in plan)"}</span>
                    </li>`,
                  )}
                </ul>
              </section>
            `,
          )}
        </div>
        <p class="muted">
          Blocks that are not in the plan cannot be added, and blocks already on a page are not shown to visitors (their content is
          kept, so they come back when the plan includes them). Without Blog &amp; articles, article pages are not shown.
        </p>
      </uui-box>

      ${s.subscription ? this.#renderSubscription(s.subscription) : nothing}

      <uui-box headline="Licence keys">
        ${s.licences.length
          ? html`<table>
              <thead><tr><th>Plan</th><th>Domains</th><th>Valid until</th><th>Added</th><th></th></tr></thead>
              <tbody>${s.licences.map((l) => this.#renderLicence(l))}</tbody>
            </table>`
          : html`<p class="muted">No licence key has been added yet.</p>`}
        <uui-form-layout-item>
          <uui-label slot="label" for="licence-key">Add a licence key</uui-label>
          <span slot="description">
            Paste the key you received (it starts with UMBFY1.). A licence covers its domain, www., and staging, UAT and test
            subdomains such as staging.example.com. Local addresses (localhost, *.local, *.test) never need one.
          </span>
          <uui-textarea id="licence-key" .value=${this._key} rows="3" placeholder="UMBFY1.…"
            @input=${(e: Event) => (this._key = (e.target as HTMLTextAreaElement).value)}></uui-textarea>
        </uui-form-layout-item>
        <uui-button look="primary" label="Add licence" ?disabled=${this._busy || !this._key.trim()}
          .state=${this._busy ? "waiting" : undefined} @click=${this.#activate}>Add licence</uui-button>
        ${this._message
          ? html`<div class="notice notice--${this._message.ok ? "positive" : "danger"}" role=${this._message.ok ? "status" : "alert"}>${this._message.text}</div>`
          : nothing}
      </uui-box>

      ${s.isIssuer ? html`<umbfy-sk-licence-issuer .getConfig=${this.getConfig}></umbfy-sk-licence-issuer>` : nothing}
    `;
  }

  #renderSubscription(sub: PortalSubscription) {
    return html`<uui-box headline="UMBFY subscription">
      <div class="notice notice--${sub.usable ? "positive" : "warning"}" role="status">
        ${sub.usable
          ? html`<strong>${sub.plan ?? "Subscription"}</strong> (${sub.state}) through the UMBFY Hub:
              ${sub.allFeatures ? "every feature" : `${sub.featureCount} features`} on this installation's addresses that have no licence key of their own.`
          : html`The subscription cannot be used: ${(sub.reason ?? sub.state).trim().replace(/\.+$/, "")}.`}
      </div>
      <dl>
        ${sub.validUntil ? html`<dt>Valid until</dt><dd>${new Date(sub.validUntil).toLocaleDateString()}</dd>` : nothing}
        ${(sub.limits ?? []).map((limit) => html`<dt>${limit.name}</dt><dd>${describeLimit(limit)}</dd>`)}
        ${sub.manageSubscriptionUrl
          ? html`<dt>Manage</dt><dd><a href=${sub.manageSubscriptionUrl} target="_blank" rel="noopener">Plans and billing in the UMBFY portal</a></dd>`
          : nothing}
      </dl>
      <div class="actions">
        <uui-button look="secondary" label="Check subscription now" ?disabled=${this._checking}
          .state=${this._checking ? "waiting" : undefined} @click=${this.#checkSubscription}>Check subscription now</uui-button>
        <span class="muted">Changes in the portal reach this site within about 15 minutes; check now after changing plan.</span>
      </div>
      ${this._checkMessage
        ? html`<div class="notice notice--${this._checkMessage.ok ? "positive" : "danger"}" role=${this._checkMessage.ok ? "status" : "alert"}>${this._checkMessage.text}</div>`
        : nothing}
    </uui-box>`;
  }

  #renderLicence(l: InstalledLicence) {
    if (!l.valid) {
      return html`<tr class="invalid">
        <td colspan="4"><strong>Cannot be used:</strong> ${l.error}</td>
        <td>${l.source === "Backoffice" ? html`<uui-button look="secondary" color="danger" compact label="Remove" @click=${() => this.#remove(l)}>Remove</uui-button>` : nothing}</td>
      </tr>`;
    }
    return html`<tr>
      <td><strong>${l.plan}</strong>${l.customer ? html`<br /><span class="muted">${l.customer}</span>` : nothing}
        ${l.inGrace ? html`<br /><uui-tag color="warning" look="secondary">Expired (grace period)</uui-tag>` : nothing}</td>
      <td>${l.domains.join(", ")}${l.nonProductionHosts.length ? html`<br /><span class="muted">also ${l.nonProductionHosts.join(", ")}</span>` : nothing}
        ${l.coversThisHost ? html`<br /><uui-tag look="secondary">this address</uui-tag>` : nothing}</td>
      <td>${l.expiresUtc ? new Date(l.expiresUtc).toLocaleDateString() : ""}</td>
      <td>${l.source === "Configuration" ? "From appsettings" : l.activatedUtc ? new Date(l.activatedUtc).toLocaleDateString() : ""}</td>
      <td>${l.source === "Backoffice" ? html`<uui-button look="secondary" color="danger" compact label="Remove" @click=${() => this.#remove(l)}>Remove</uui-button>` : nothing}</td>
    </tr>`;
  }

  static override styles = css`
    :host { display: block; }
    uui-box + uui-box, uui-box + umbfy-sk-licence-issuer { display: block; margin-top: var(--uui-size-space-5); }
    .muted { color: var(--uui-color-text-alt); }
    .error { color: var(--uui-color-danger); }
    .notice { padding: var(--uui-size-space-4) var(--uui-size-space-5); border-radius: var(--uui-border-radius-3, 6px); margin: var(--uui-size-space-4) 0; }
    .notice--positive { background: color-mix(in srgb, var(--uui-color-positive) 12%, transparent); border: 1px solid var(--uui-color-positive); }
    .notice--warning { background: color-mix(in srgb, var(--uui-color-warning) 14%, transparent); border: 1px solid var(--uui-color-warning); }
    .notice--danger { background: color-mix(in srgb, var(--uui-color-danger) 10%, transparent); border: 1px solid var(--uui-color-danger); }
    .notice--default { background: var(--uui-color-surface-alt); border: 1px solid var(--uui-color-border); }
    dl { display: grid; grid-template-columns: max-content 1fr; gap: var(--uui-size-space-2) var(--uui-size-space-5); margin: 0 0 var(--uui-size-space-4); }
    dt { font-weight: 600; }
    dd { margin: 0; }
    .groups { display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: var(--uui-size-space-5); }
    h4 { margin: 0 0 var(--uui-size-space-2); }
    .features { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--uui-size-space-1); }
    .features li { display: flex; gap: var(--uui-size-space-2); align-items: center; }
    .features li.off { color: var(--uui-color-text-alt); }
    .features li.on uui-icon { color: var(--uui-color-positive); }
    table { width: 100%; border-collapse: collapse; margin-bottom: var(--uui-size-space-5); }
    th, td { text-align: left; padding: var(--uui-size-space-2) var(--uui-size-space-3); border-bottom: 1px solid var(--uui-color-border); vertical-align: top; }
    tr.invalid td { color: var(--uui-color-danger); }
    uui-textarea { width: 100%; font-family: monospace; }
    .actions { display: flex; flex-wrap: wrap; gap: var(--uui-size-space-3) var(--uui-size-space-5); align-items: center; }
    .visually-hidden { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  `;
}

export default UmbfyLicenceElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-licence": UmbfyLicenceElement;
  }
}
