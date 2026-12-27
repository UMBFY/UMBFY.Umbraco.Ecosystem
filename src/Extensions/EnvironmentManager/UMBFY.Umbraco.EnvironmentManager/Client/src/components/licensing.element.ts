import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchLicenseStatus, type LicenseStatusDto } from "../api/licensing.api.js";
import { humanizeCapabilities } from "../ui/capability-labels.js";
import { describeLicenceStatus } from "../ui/licence-status.js";
import { UMBFY_EM_LICENSE_ACTIVATE_MODAL } from "../modals/license-activate.modal.token.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/status-badge.element.js";

@customElement("umbfy-environment-manager-licensing")
export class UmbfyEnvironmentManagerLicensingElement extends UmbLitElement {
  @state() private _status?: LicenseStatusDto;
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _message = "";
  @state() private _showTechnical = false;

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
      if (!auth) throw new Error("Missing auth context");
      const getConfig = async () => auth.getOpenApiConfiguration();
      this._status = await fetchLicenseStatus(getConfig, this.#abort.signal);
    } catch {
      this._error = true;
      this._status = undefined;
    } finally {
      this._loading = false;
    }
  }

  async #openActivate(): Promise<void> {
    try {
      const result = await umbOpenModal(this, UMBFY_EM_LICENSE_ACTIVATE_MODAL, { data: {} });
      this._message = result?.message ?? "License activated.";
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  override render() {
    const s = this._status;
    const granted = humanizeCapabilities(s?.grantedCapabilities);
    const restricted = humanizeCapabilities(s?.restrictedCapabilities);
    const licenceStatus = describeLicenceStatus(s?.activated, s?.hubUsable, s?.edition);

    return html`
      <section class="environment-manager-page" data-testid="em-licensing">
        <umbfy-em-page-header
          heading="Licensing"
          subtitle="Edition status and enabled features. Remote API credentials are managed separately in Settings."
        >
          <div slot="actions">
            <uui-button look="outline" label="Refresh" @click=${() => this.#load()}></uui-button>
            <uui-button look="primary" label="Activate license" @click=${() => this.#openActivate()}></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._message ? html`<p class="ok" role="status">${this._message}</p>` : nothing}

        ${this._loading
          ? html`<p class="em-muted">Loading license status…</p>`
          : this._error
            ? html`<p class="em-error">Unable to load license status.</p>`
            : s
              ? html`
                  <div class="cards">
                    <uui-box headline="License">
                      <dl class="grid">
                        <dt>Edition</dt>
                        <dd>${s.edition}</dd>
                        <dt>Status</dt>
                        <dd>
                          <umbfy-em-status-badge
                            status=${licenceStatus.status}
                            label=${licenceStatus.label}
                          ></umbfy-em-status-badge>
                        </dd>
                        <dt>Expires</dt>
                        <dd>${s.expiresUtc ?? "—"}</dd>
                        <dt>License id</dt>
                        <dd>${s.licenseId ?? "—"}</dd>
                        <dt>Connectivity</dt>
                        <dd>${s.hubState} (${s.connectivity})</dd>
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
                    </uui-box>

                    <uui-box headline="Enabled features">
                      ${granted.length
                        ? html`<ul class="features">
                            ${granted.map((c) => html`<li>${c}</li>`)}
                          </ul>`
                        : html`<p class="em-muted">No granted features reported.</p>`}
                    </uui-box>

                    <uui-box headline="Restricted features">
                      ${restricted.length
                        ? html`
                            <p class="em-muted">
                              These capabilities require a commercial license or upgrade. Free edition blocks are enforced
                              by the server during Sync &amp; Deploy.
                            </p>
                            <ul class="features restricted">
                              ${restricted.map((c) => html`<li>${c}</li>`)}
                            </ul>
                          `
                        : html`<p class="em-muted">No restricted features reported.</p>`}
                    </uui-box>
                  </div>

                  <details class="tech" ?open=${this._showTechnical} @toggle=${(e: Event) => (this._showTechnical = (e.target as HTMLDetailsElement).open)}>
                    <summary>Advanced diagnostics (technical entitlement identifiers)</summary>
                    <pre>${JSON.stringify(
                      {
                        grantedCapabilities: s.grantedCapabilities,
                        restrictedCapabilities: s.restrictedCapabilities,
                        policyVersion: s.policyVersion,
                        siteCountingModel: s.siteCountingModel,
                      },
                      null,
                      2,
                    )}</pre>
                  </details>
                `
              : nothing}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .cards {
        display: grid;
        gap: var(--uui-size-space-4);
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 260px), 1fr));
      }
      .grid {
        display: grid;
        grid-template-columns: 8rem 1fr;
        gap: var(--uui-size-space-2);
        margin: 0;
      }
      dt {
        color: var(--uui-color-text-alt);
      }
      dd {
        margin: 0;
      }
      .features {
        margin: 0;
        padding-left: 1.2rem;
        display: grid;
        gap: 0.35rem;
      }
      .features.restricted li {
        color: var(--uui-color-warning-contrast, inherit);
      }
      .warn {
        color: var(--uui-color-warning-contrast, inherit);
      }
      .ok {
        color: var(--uui-color-positive, inherit);
      }
      .tech {
        margin-top: var(--uui-size-space-5);
      }
      .tech pre {
        overflow: auto;
        font-size: 12px;
        background: var(--uui-color-surface-alt, transparent);
        padding: var(--uui-size-space-3);
        border-radius: var(--uui-border-radius);
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerLicensingElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-licensing": UmbfyEnvironmentManagerLicensingElement;
  }
}
