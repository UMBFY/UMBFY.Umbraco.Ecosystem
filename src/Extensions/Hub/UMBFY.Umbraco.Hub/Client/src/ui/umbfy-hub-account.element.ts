import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchHubActivationStatus, startHubActivation, type HubAuthConfigProvider, type HubSummaryDto } from "../api/hub.api.js";

/**
 * The UMBFY account of this site: connected or not, and "Connect UMBFY Account".
 * @fires umbfy-connected - when the portal confirmed the connection
 */
@customElement("umbfy-hub-account")
export class UmbfyHubAccountElement extends UmbLitElement {
  @property({ attribute: false })
  summary?: HubSummaryDto;

  @state() private _connecting = false;
  @state() private _connectError?: string;
  @state() private _activationUrl?: string;

  #pollTimer?: number;

  override disconnectedCallback(): void {
    this.#stopPolling();
    super.disconnectedCallback();
  }

  async #config(): Promise<HubAuthConfigProvider> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return async () => auth.getOpenApiConfiguration();
  }

  async connect(): Promise<void> {
    if (this._connecting) return;
    this._connecting = true;
    this._connectError = undefined;
    this._activationUrl = undefined;
    // Opened inside the click: the first connection registers the site first, and a tab opened after that wait is
    // blocked as a pop-up. If it is blocked anyway, the card shows the link.
    const tab = window.open("", "_blank");
    if (tab) tab.opener = null;
    try {
      const getConfig = await this.#config();
      const started = await startHubActivation(getConfig);
      if (!started.activationUrl) throw new Error("Activation URL was empty.");
      if (!/^https?:\/\//i.test(started.activationUrl)) throw new Error(this.localize.term("umbfyHub_connectError"));
      this._activationUrl = started.activationUrl;
      if (tab && !tab.closed) tab.location.replace(started.activationUrl);
      this.#startPolling(getConfig);
    } catch (error) {
      tab?.close();
      this._connectError = error instanceof Error ? error.message : this.localize.term("umbfyHub_connectError");
      this._connecting = false;
    }
  }

  #startPolling(getConfig: HubAuthConfigProvider): void {
    this.#stopPolling();
    const startedAt = Date.now();
    const maxMs = 16 * 60 * 1000;
    const tick = async () => {
      try {
        const status = await fetchHubActivationStatus(getConfig);
        if (status.isConnected) {
          this.#stopPolling();
          this._connecting = false;
          this.dispatchEvent(new CustomEvent("umbfy-connected", { bubbles: true, composed: true }));
          return;
        }
      } catch {
        // keep polling until timeout
      }
      if (Date.now() - startedAt > maxMs) {
        this.#stopPolling();
        this._connecting = false;
        this._connectError = this.localize.term("umbfyHub_connectTimeout");
        return;
      }
      this.#pollTimer = window.setTimeout(() => void tick(), 2500);
    };
    this.#pollTimer = window.setTimeout(() => void tick(), 2500);
  }

  #stopPolling(): void {
    if (this.#pollTimer) {
      window.clearTimeout(this.#pollTimer);
      this.#pollTimer = undefined;
    }
  }

  override render() {
    const summary = this.summary;
    if (!summary) return nothing;
    const connected = Boolean(summary.isConnected);
    // On a development host every feature is already on and no licence applies: connecting is offered, not promoted.
    const developmentHost = Boolean(summary.isDevelopmentHost) && !connected;
    return html`
      <uui-box headline=${this.localize.term("umbfyHub_accountTitle")}>
        <p class="account-state">
          <span class="dot dot--${connected ? "positive" : "default"}" aria-hidden="true"></span>
          <strong>${connected ? this.localize.term("umbfyHub_portalConnected") : this.localize.term("umbfyHub_portalNotConnected")}</strong>
        </p>
        <p class="muted">
          ${connected
            ? this.localize.term("umbfyHub_accountConnectedHint")
            : developmentHost
              ? this.localize.term("umbfyHub_accountDevelopmentHint")
              : this.localize.term(
                  summary.canConnect
                    ? "umbfyHub_accountNotConnectedHint"
                    : summary.connectionAvailable
                      ? "umbfyHub_accountAskAdministrator"
                      : "umbfyHub_accountNoPortalHint",
                )}
        </p>
        ${this._connectError ? html`<p role="alert" class="error">${this._connectError}</p>` : nothing}
        ${this._connecting ? html`<p role="status" class="muted">${this.localize.term("umbfyHub_connecting")}
              ${this._activationUrl
                ? html`<a href=${this._activationUrl} target="_blank" rel="noopener noreferrer">${this.localize.term("umbfyHub_openActivationPage")}</a>`
                : nothing}</p>` : nothing}
        <div class="stack">
          ${!connected && summary.canConnect
            ? html`<uui-button look=${developmentHost ? "secondary" : "primary"} label=${this.localize.term("umbfyHub_openPortalConnect")} .disabled=${this._connecting}
                @click=${() => void this.connect()}>${this.localize.term("umbfyHub_openPortalConnect")}</uui-button>`
            : nothing}
          ${this.#portalLink(summary.portalLicensesUrl, "umbfyHub_openPortalLicenses")}
          ${this.#portalLink(summary.portalUpdatesUrl, "umbfyHub_openPortalUpdates")}
        </div>
        <dl class="facts">
          <dt>${this.localize.term("umbfyHub_summaryHubVersion")}</dt>
          <dd class="mono">${summary.hubVersion}</dd>
          ${summary.installationId ? html`<dt>${this.localize.term("umbfyHub_installationId")}</dt><dd class="mono">${summary.installationId}</dd>` : nothing}
        </dl>
      </uui-box>
    `;
  }

  #portalLink(url: string | null | undefined, term: string) {
    return url
      ? html`<uui-button look="secondary" href=${url} target="_blank" rel="noopener noreferrer" label=${this.localize.term(term)}>${this.localize.term(term)}</uui-button>`
      : nothing;
  }

  static override styles = css`
    .account-state { display: flex; gap: var(--uui-size-space-2); align-items: center; margin: 0 0 var(--uui-size-space-2); }
    .dot { width: 10px; height: 10px; border-radius: 50%; background: var(--uui-color-border-emphasis); }
    .dot--positive { background: var(--uui-color-positive); }
    .muted { color: var(--uui-color-text-alt); margin: 0 0 var(--uui-size-space-4); line-height: 1.45; }
    .error { color: var(--uui-color-danger-standalone); }
    .stack { display: grid; gap: var(--uui-size-space-2); }
    .facts {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: var(--uui-size-space-1) var(--uui-size-space-4);
      margin: var(--uui-size-space-4) 0 0;
      font-size: var(--uui-type-small-size);
    }
    .facts dt { color: var(--uui-color-text-alt); }
    .facts dd { margin: 0; overflow-wrap: anywhere; }
    .mono { font-family: var(--uui-font-family-monospace, monospace); font-size: var(--uui-type-small-size); }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-hub-account": UmbfyHubAccountElement;
  }
}
