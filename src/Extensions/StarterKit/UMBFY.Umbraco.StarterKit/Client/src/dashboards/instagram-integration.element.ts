import { css, html, customElement, state, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { serverErrorMessage, type StarterKitAuthConfigProvider } from "../api/starter-kit.api.js";
import {
  connectInstagramManual,
  disconnectInstagram,
  fetchInstagramStatus,
  isConnected,
  listInstagramConnections,
  refreshInstagramFeed,
  resolveInstagramWebsite,
  startInstagramOAuth,
  statusLabel,
  type InstagramConnectionSummary,
  type InstagramIntegrationStatus,
} from "../api/instagram.api.js";

/**
 * Site Settings › Instagram: connect a Business/Creator account (OAuth or manual token),
 * refresh the feed cache, or disconnect. Tokens and the App Secret never appear in the UI after save.
 */
@customElement("umbfy-sk-instagram-integration")
export class UmbfySkInstagramIntegrationElement extends UmbLitElement {
  @state() private _status?: InstagramIntegrationStatus;
  @state() private _websiteId?: string;
  @state() private _websiteName?: string;
  @state() private _connections: InstagramConnectionSummary[] = [];
  @state() private _token = "";
  @state() private _loading = true;
  @state() private _busy = false;
  @state() private _error?: string;
  @state() private _message?: { ok: boolean; text: string };
  @state() private _showManual = false;

  #siteSettingsId?: string;
  #getConfig?: StarterKitAuthConfigProvider;

  constructor() {
    super();
    this.#readOAuthResult();
    this.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (workspace) => {
      this.#siteSettingsId = workspace?.getUnique() ?? undefined;
      void this.#load();
    });
    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      if (!auth) return;
      this.#getConfig = async () => auth.getOpenApiConfiguration();
      void this.#load();
    });
  }

  /** The OAuth callback returns here with ?umbfyIg=ok|err&umbfyIgMsg=…; show it once, then drop it from the URL. */
  #readOAuthResult(): void {
    const url = new URL(globalThis.location.href);
    const result = url.searchParams.get("umbfyIg");
    if (result !== "ok" && result !== "err") return;
    const text = url.searchParams.get("umbfyIgMsg") ?? (result === "ok" ? "Instagram account connected." : "Instagram connection failed.");
    this._message = { ok: result === "ok", text };
    url.searchParams.delete("umbfyIg");
    url.searchParams.delete("umbfyIgMsg");
    globalThis.history.replaceState(globalThis.history.state, "", url.toString());
  }

  async #load(): Promise<void> {
    if (!this.#getConfig || !this.#siteSettingsId) return;
    this._loading = true;
    this._error = undefined;
    try {
      this._status = await fetchInstagramStatus(this.#getConfig);
      const resolved = await resolveInstagramWebsite(this.#getConfig, this.#siteSettingsId);
      this._websiteId = resolved.websiteId ?? undefined;
      this._websiteName = resolved.websiteName ?? undefined;
      if (this._websiteId) {
        this._connections = await listInstagramConnections(this.#getConfig, this._websiteId);
      } else {
        this._connections = [];
      }
    } catch (error) {
      this._error = serverErrorMessage(error) ?? "Instagram settings could not be loaded.";
    }
    this._loading = false;
  }

  async #connectManual(): Promise<void> {
    if (!this.#getConfig || !this._websiteId || !this._token.trim()) return;
    this._busy = true;
    this._message = undefined;
    try {
      await connectInstagramManual(this.#getConfig, this._websiteId, this._token.trim());
      this._token = "";
      this._showManual = false;
      this._message = { ok: true, text: "Instagram account connected." };
      await this.#load();
    } catch (error) {
      this._message = { ok: false, text: serverErrorMessage(error) ?? "The token was rejected." };
    }
    this._busy = false;
  }

  async #connectOAuth(): Promise<void> {
    if (!this.#getConfig || !this._websiteId) return;
    this._busy = true;
    this._message = undefined;
    try {
      const start = await startInstagramOAuth(this.#getConfig, this._websiteId, this.#siteSettingsId);
      globalThis.location.assign(start.authorizeUrl);
    } catch (error) {
      this._message = { ok: false, text: serverErrorMessage(error) ?? "OAuth could not be started." };
      this._busy = false;
    }
  }

  async #refresh(connection: InstagramConnectionSummary): Promise<void> {
    if (!this.#getConfig || !this._websiteId) return;
    this._busy = true;
    try {
      await refreshInstagramFeed(this.#getConfig, connection.connectionId, this._websiteId);
      this._message = { ok: true, text: "Feed refreshed." };
      await this.#load();
    } catch (error) {
      this._message = { ok: false, text: serverErrorMessage(error) ?? "Refresh failed." };
    }
    this._busy = false;
  }

  async #disconnect(connection: InstagramConnectionSummary): Promise<void> {
    if (!this.#getConfig || !this._websiteId) return;
    if (!globalThis.confirm(`Disconnect @${connection.username}? Cached posts for this connection will be removed.`)) {
      return;
    }
    this._busy = true;
    try {
      await disconnectInstagram(this.#getConfig, connection.connectionId, this._websiteId);
      this._message = { ok: true, text: "Disconnected." };
      await this.#load();
    } catch (error) {
      this._message = { ok: false, text: serverErrorMessage(error) ?? "Disconnect failed." };
    }
    this._busy = false;
  }

  #format(iso?: string | null): string {
    if (!iso) return "—";
    try {
      return new Date(iso).toLocaleString();
    } catch {
      return iso;
    }
  }

  #nextRefresh(): string {
    const minutes = this._status?.syncIntervalMinutes ?? 60;
    const last = this._connections
      .map((c) => c.lastSuccessfulSync)
      .filter(Boolean)
      .map((s) => new Date(s!).getTime())
      .sort((a, b) => b - a)[0];
    if (!last) return `About every ${minutes} minutes when a connection is active.`;
    return new Date(last + minutes * 60_000).toLocaleString();
  }

  override render() {
    if (this._loading) {
      return html`<uui-box><uui-loader-bar></uui-loader-bar></uui-box>`;
    }
    if (this._error) {
      return html`<uui-box headline="Instagram"><p class="error" role="alert">${this._error}</p></uui-box>`;
    }
    if (!this._websiteId) {
      return html`<uui-box headline="Instagram">
        <p class="muted">
          Link a Home page to these Site Settings (Home › Configuration › Website Settings) before connecting Instagram.
          Connections are scoped to that website.
        </p>
      </uui-box>`;
    }

    const oauth = this._status?.oAuthConfigured === true;
    return html`
      <uui-box headline="Instagram">
        <p class="lead">
          Connect a Business or Creator Instagram account for
          <strong>${this._websiteName ?? "this website"}</strong>. Posts sync about every
          ${this._status?.syncIntervalMinutes ?? 60} minutes. Visitors never see tokens; the App Secret stays on the server.
        </p>

        ${this._message
          ? html`<div class="notice notice--${this._message.ok ? "positive" : "danger"}" role=${this._message.ok ? "status" : "alert"}>
              ${this._message.text}
            </div>`
          : nothing}

        ${this._connections.length === 0
          ? html`<div class="empty" role="status">
              <p>No Instagram account is connected yet.</p>
              <p class="muted">
                Use <strong>Connect Instagram</strong> (Meta app required) or paste a long-lived access token.
                Without a connection, the Instagram Feed block can still show curated public post URLs you paste by hand —
                that is not an automatic public feed.
              </p>
            </div>`
          : html`<ul class="accounts">
              ${this._connections.map((c) => this.#renderConnection(c))}
            </ul>`}

        <div class="actions">
          ${oauth
            ? html`<uui-button look="primary" label="Connect Instagram" ?disabled=${this._busy} @click=${this.#connectOAuth}
                >Connect Instagram</uui-button
              >`
            : html`<p class="muted">
                Connect Instagram (OAuth) needs AppId, AppSecret and RedirectUri in
                <code>UMBFY:StarterKit:Instagram</code>.
              </p>`}
          <uui-button
            look="secondary"
            label=${this._showManual ? "Hide token form" : "Use access token"}
            ?disabled=${this._busy}
            @click=${() => (this._showManual = !this._showManual)}
            >${this._showManual ? "Hide token form" : "Use access token"}</uui-button
          >
        </div>

        ${this._showManual
          ? html`<uui-form-layout-item>
              <uui-label slot="label" for="ig-token">Long-lived Instagram access token</uui-label>
              <span slot="description"
                >Paste a token from Meta. It is encrypted at rest and never shown again. Do not share it in chat or
                tickets.</span
              >
              <uui-input
                id="ig-token"
                type="password"
                .value=${this._token}
                autocomplete="off"
                @input=${(e: Event) => (this._token = (e.target as HTMLInputElement).value)}
              ></uui-input>
              <uui-button
                look="primary"
                label="Validate and connect"
                ?disabled=${this._busy || !this._token.trim()}
                .state=${this._busy ? "waiting" : undefined}
                @click=${this.#connectManual}
                >Validate and connect</uui-button
              >
            </uui-form-layout-item>`
          : nothing}

        <dl class="meta">
          <dt>Scheduled refresh</dt>
          <dd>Every ${this._status?.syncIntervalMinutes ?? 60} minutes (scheduling / single server)</dd>
          <dt>Next refresh (approx.)</dt>
          <dd>${this.#nextRefresh()}</dd>
          <dt>Stale cache retention</dt>
          <dd>${this._status?.cacheRetentionHours ?? 72} hours during API outages</dd>
          ${this._status?.redirectUri
            ? html`<dt>OAuth redirect</dt>
                <dd><code>${this._status.redirectUri}</code></dd>`
            : nothing}
        </dl>
      </uui-box>
    `;
  }

  #renderConnection(c: InstagramConnectionSummary) {
    const label = statusLabel(c.status);
    const tone = isConnected(c.status) ? "positive" : label === "Expired" || label === "Revoked" ? "danger" : "warning";
    return html`<li class="account">
      <div class="account__main">
        ${c.profilePictureUrl
          ? html`<img class="avatar" src=${c.profilePictureUrl} alt="" width="40" height="40" loading="lazy" />`
          : html`<span class="avatar avatar--empty" aria-hidden="true">IG</span>`}
        <div>
          <strong>@${c.username}</strong>
          ${c.displayName ? html`<span class="muted"> · ${c.displayName}</span>` : nothing}
          <div class="status status--${tone}">${label}${c.mode === "oauth" ? " · OAuth" : " · Manual token"}</div>
          ${c.lastError ? html`<p class="error">${c.lastError}</p>` : nothing}
          <dl class="meta meta--inline">
            <dt>Last sync</dt>
            <dd>${this.#format(c.lastSuccessfulSync)}</dd>
            <dt>Token expires</dt>
            <dd>${this.#format(c.tokenExpiresAt)}</dd>
            <dt>Connection id</dt>
            <dd>
              <code title="Paste into the Instagram Feed block">${c.connectionId}</code>
              ${this._connections.length === 1
                ? html`<span class="muted">Optional: Instagram Feed blocks use this account when their Connection Id is empty.</span>`
                : html`<span class="muted">Paste into the Instagram Feed block's Connection Id.</span>`}
            </dd>
          </dl>
        </div>
      </div>
      <div class="account__actions">
        <uui-button look="secondary" label="Refresh feed" ?disabled=${this._busy} @click=${() => this.#refresh(c)}
          >Refresh feed</uui-button
        >
        <uui-button look="danger" label="Disconnect" ?disabled=${this._busy} @click=${() => this.#disconnect(c)}
          >Disconnect</uui-button
        >
      </div>
    </li>`;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-space-5);
    }
    .lead {
      margin: 0 0 1rem;
      max-width: 44rem;
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
    .empty {
      padding: 1rem 0 1.25rem;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      align-items: center;
      margin: 1rem 0;
    }
    .accounts {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: 1rem;
    }
    .account {
      display: grid;
      gap: 0.75rem;
      padding: 1rem;
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }
    .account__main {
      display: flex;
      gap: 0.75rem;
      align-items: flex-start;
    }
    .account__actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }
    .avatar {
      width: 40px;
      height: 40px;
      border-radius: 50%;
      object-fit: cover;
      flex: none;
    }
    .avatar--empty {
      display: grid;
      place-items: center;
      background: var(--uui-color-surface-alt);
      font-size: 0.7rem;
      font-weight: 700;
    }
    .status {
      font-size: 0.85rem;
      margin-top: 0.15rem;
    }
    .status--positive {
      color: var(--uui-color-positive);
    }
    .status--warning {
      color: var(--uui-color-warning);
    }
    .status--danger {
      color: var(--uui-color-danger);
    }
    .meta {
      display: grid;
      grid-template-columns: max-content 1fr;
      gap: 0.25rem 1rem;
      margin: 1.25rem 0 0;
      font-size: 0.9rem;
    }
    .meta--inline {
      margin: 0.5rem 0 0;
    }
    .meta dt {
      color: var(--uui-color-text-alt);
    }
    .meta dd {
      margin: 0;
    }
    .notice {
      padding: 0.65rem 0.85rem;
      border-radius: var(--uui-border-radius);
      margin-bottom: 1rem;
    }
    .notice--positive {
      background: color-mix(in srgb, var(--uui-color-positive) 12%, transparent);
    }
    .notice--danger {
      background: color-mix(in srgb, var(--uui-color-danger) 12%, transparent);
    }
    code {
      font-size: 0.85em;
      word-break: break-all;
    }
    uui-form-layout-item {
      display: block;
      margin-top: 1rem;
    }
    uui-input {
      width: 100%;
      max-width: 36rem;
      margin-bottom: 0.5rem;
    }
  `;
}

export default UmbfySkInstagramIntegrationElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-instagram-integration": UmbfySkInstagramIntegrationElement;
  }
}
