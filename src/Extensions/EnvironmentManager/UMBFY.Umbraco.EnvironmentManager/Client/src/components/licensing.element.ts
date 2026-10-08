import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { activateLicense, fetchLicenseStatus, type LicenseStatusDto } from "../api/licensing.api.js";

@customElement("umbfy-environment-manager-licensing")
export class UmbfyEnvironmentManagerLicensingElement extends UmbLitElement {
  @state() private _status?: LicenseStatusDto;
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _envelope = "";
  @state() private _message = "";

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      const getConfig = async () => auth.getOpenApiConfiguration();
      this._status = await fetchLicenseStatus(getConfig, this.#abort.signal);
    } catch {
      this._error = true;
      this._status = undefined;
    } finally {
      this._loading = false;
    }
  }

  async #activate(): Promise<void> {
    this._message = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      const getConfig = async () => auth.getOpenApiConfiguration();
      const result = await activateLicense(getConfig, this._envelope.trim());
      this._message = result.message;
      await this.#load();
    } catch (error) {
      this._message = (error as Error).message;
    }
  }

  override render() {
    const s = this._status;
    return html`
      <section class="shell">
        <header>
          <h1>Licensing</h1>
          <p>Commercial edition, activation, and capability entitlements. Remote API credentials are separate.</p>
        </header>

        ${this._loading
          ? html`<p class="muted">Loading license status…</p>`
          : this._error
            ? html`<p class="error">Unable to load license status.</p>`
            : s
              ? html`
                  <section class="card">
                    <h2>License status</h2>
                    <dl>
                      <dt>Edition</dt>
                      <dd>${s.edition}</dd>
                      <dt>Activated</dt>
                      <dd>${s.activated ? "Yes" : "No"}</dd>
                      <dt>License id</dt>
                      <dd>${s.licenseId ?? "—"}</dd>
                      <dt>Expires</dt>
                      <dd>${s.expiresUtc ?? "—"}</dd>
                      <dt>Hub state</dt>
                      <dd>${s.hubState} (${s.connectivity})</dd>
                      <dt>Site counting</dt>
                      <dd>${s.siteCountingModel}</dd>
                      <dt>Policy</dt>
                      <dd>${s.policyVersion}</dd>
                    </dl>
                    ${s.warnings.length
                      ? html`<ul class="warn">
                          ${repeat(
                            s.warnings,
                            (w) => w,
                            (w) => html`<li>${w}</li>`,
                          )}
                        </ul>`
                      : nothing}
                  </section>

                  <section class="card">
                    <h2>Capabilities</h2>
                    <p class="muted">Granted</p>
                    <ul>
                      ${repeat(
                        s.grantedCapabilities,
                        (c) => c,
                        (c) => html`<li>${c}</li>`,
                      )}
                    </ul>
                    <p class="muted">Restricted</p>
                    <ul>
                      ${repeat(
                        s.restrictedCapabilities,
                        (c) => c,
                        (c) => html`<li>${c}</li>`,
                      )}
                    </ul>
                  </section>

                  <section class="card">
                    <h2>Activate license</h2>
                    <p class="muted">Paste a signed license envelope JSON. Administrators only. Never paste private signing keys.</p>
                    <textarea
                      .value=${this._envelope}
                      @input=${(e: Event) => (this._envelope = (e.target as HTMLTextAreaElement).value)}
                      rows="8"
                      placeholder='{"payload":"...","signature":"...","kid":"env14-test-2026","alg":"RS256"}'
                    ></textarea>
                    <uui-button look="primary" label="Activate" @click=${() => this.#activate()}></uui-button>
                    ${this._message ? html`<p class="muted">${this._message}</p>` : nothing}
                  </section>
                `
              : nothing}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      max-width: 48rem;
      display: grid;
      gap: var(--uui-size-space-5);
    }
    h1,
    h2 {
      margin: 0 0 var(--uui-size-space-2);
    }
    .card {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-4);
      display: grid;
      gap: var(--uui-size-space-3);
    }
    dl {
      display: grid;
      grid-template-columns: 10rem 1fr;
      gap: var(--uui-size-space-2);
      margin: 0;
    }
    dt {
      color: var(--uui-color-text-alt);
    }
    dd {
      margin: 0;
    }
    textarea {
      width: 100%;
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: 12px;
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error,
    .warn {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyEnvironmentManagerLicensingElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-licensing": UmbfyEnvironmentManagerLicensingElement;
  }
}
