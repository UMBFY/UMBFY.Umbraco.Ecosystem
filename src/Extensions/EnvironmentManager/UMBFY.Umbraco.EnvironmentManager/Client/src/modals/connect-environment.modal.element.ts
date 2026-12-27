import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import {
  issuePairingCode,
  looksLikePairingCode,
  redeemPairingCode,
  type PairingCodeDto,
  type PairingRedeemDto,
} from "../api/pairing.api.js";
import type { GetConfig } from "../api/request.js";
import { UMBFY_EM_ENVIRONMENT_FORM_MODAL } from "./environment-form.modal.token.js";
import type {
  ConnectEnvironmentModalData,
  ConnectEnvironmentModalValue,
} from "./connect-environment.modal.token.js";
import "../ui/status-badge.element.js";

type Tab = "paste" | "share" | "manual";

/**
 * Connects two environments with one copy/paste.
 *
 * "Paste a code" runs on the managing site and registers + tests the peer in a single action.
 * "Share this environment" runs on the site that will be read and hands out a code.
 * "Enter details manually" keeps the full form for anyone who wants it.
 */
@customElement("umbfy-em-connect-environment-modal")
export class UmbfyEmConnectEnvironmentModalElement extends UmbModalBaseElement<
  ConnectEnvironmentModalData,
  ConnectEnvironmentModalValue
> {
  @state() private _tab: Tab = "paste";
  @state() private _code = "";
  @state() private _name = "";
  @state() private _routeFromLocal = true;
  @state() private _routeToLocal = false;
  @state() private _busy = false;
  @state() private _error = "";
  @state() private _redeemed?: PairingRedeemDto;

  @state() private _shareBaseUrl = "";
  @state() private _shareLifetime = 60;
  @state() private _shareDeploy = false;
  @state() private _issued?: PairingCodeDto;
  @state() private _copied = false;

  override connectedCallback(): void {
    super.connectedCallback();
    if (this.data?.mode === "share") {
      this._tab = "share";
    }

    this._shareBaseUrl = `${globalThis.location?.origin ?? ""}`;
  }

  async #auth(): Promise<GetConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }

    return async () => auth.getOpenApiConfiguration();
  }

  async #redeem(): Promise<void> {
    if (!this._code.trim()) {
      this._error = "Paste the pairing code generated on the other environment.";
      return;
    }

    if (!looksLikePairingCode(this._code)) {
      this._error = "That does not look like a pairing code. Copy the whole value, including the UMBFY-EM1. prefix.";
      return;
    }

    this._busy = true;
    this._error = "";
    try {
      const getConfig = await this.#auth();
      this._redeemed = await redeemPairingCode(getConfig, {
        code: this._code.trim(),
        name: this._name.trim() || undefined,
        createRouteFromLocal: this._routeFromLocal,
        createRouteToLocal: this._routeToLocal,
      });
      this.value = {
        connected: true,
        environmentId: this._redeemed.environment?.id,
      };
    } catch (error) {
      this._error = error instanceof Error ? error.message : "The pairing code could not be redeemed.";
    } finally {
      this._busy = false;
    }
  }

  async #issue(): Promise<void> {
    this._busy = true;
    this._error = "";
    this._copied = false;
    try {
      const getConfig = await this.#auth();
      this._issued = await issuePairingCode(getConfig, {
        baseUrl: this._shareBaseUrl.trim() || undefined,
        lifetimeMinutes: this._shareLifetime,
        allowDeployments: this._shareDeploy,
      });
      this.value = { connected: false, sharedCode: true };
    } catch (error) {
      this._error = error instanceof Error ? error.message : "A pairing code could not be generated.";
    } finally {
      this._busy = false;
    }
  }

  async #copy(): Promise<void> {
    if (!this._issued) {
      return;
    }

    try {
      await navigator.clipboard.writeText(this._issued.code);
      this._copied = true;
    } catch {
      this._error = "Copying failed. Select the code and copy it manually.";
    }
  }

  async #openManualForm(): Promise<void> {
    try {
      const result = await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_FORM_MODAL, {
        data: { mode: "create" },
      });
      if (result?.saved) {
        this.value = { connected: true, environmentId: result.environmentId };
        this._submitModal();
      }
    } catch {
      /* cancelled */
    }
  }

  override render() {
    return html`
      <umb-body-layout headline="Connect an environment">
        <uui-box>
          <nav class="tabs" aria-label="Connection method">
            ${this.#renderTab("paste", "Paste a code")}
            ${this.#renderTab("share", "Share this environment")}
            ${this.#renderTab("manual", "Enter details manually")}
          </nav>

          ${this._tab === "paste"
            ? this.#renderPaste()
            : this._tab === "share"
              ? this.#renderShare()
              : this.#renderManual()}
          ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
        </uui-box>

        <div slot="actions">
          <uui-button look="secondary" label="Close" @click=${() => this._rejectModal()}></uui-button>
          ${this._tab === "paste"
            ? html`<uui-button
                look="primary"
                label=${this._busy ? "Connecting…" : this._redeemed ? "Done" : "Connect"}
                ?disabled=${this._busy}
                @click=${() => (this._redeemed ? this._submitModal() : this.#redeem())}
              ></uui-button>`
            : nothing}
          ${this._tab === "share"
            ? html`<uui-button
                look="primary"
                label=${this._busy ? "Generating…" : this._issued ? "Generate a new code" : "Generate code"}
                ?disabled=${this._busy}
                @click=${() => this.#issue()}
              ></uui-button>`
            : nothing}
        </div>
      </umb-body-layout>
    `;
  }

  #renderTab(tab: Tab, label: string) {
    return html`
      <button
        type="button"
        class=${this._tab === tab ? "active" : ""}
        aria-pressed=${this._tab === tab ? "true" : "false"}
        @click=${() => {
          this._tab = tab;
          this._error = "";
        }}
      >
        ${label}
      </button>
    `;
  }

  #renderPaste() {
    if (this._redeemed?.environment) {
      const environment = this._redeemed.environment;
      const probe = this._redeemed.probe;
      return html`
        <div class="done" data-testid="em-pairing-done">
          <h4>${environment.name} is connected</h4>
          <p class="meta">
            ${environment.type} · ${environment.endpoint ?? "no endpoint"} ·
            identity ${environment.expectedRemoteIdentity ?? "unknown"}
          </p>
          ${probe
            ? html`
                <div class="probe">
                  <umbfy-em-status-badge status=${probe.status}></umbfy-em-status-badge>
                  <p class="meta">${probe.detail}</p>
                </div>
              `
            : html`<p class="meta">Registered. Run "Test connection" from Environments to verify it.</p>`}
          ${this._redeemed.replacedExisting
            ? html`<p class="meta">An existing registration for this identity was updated rather than duplicated.</p>`
            : nothing}
          ${this._redeemed.routeIds.length > 0
            ? html`<p class="meta">${this._redeemed.routeIds.length} promotion route(s) created.</p>`
            : nothing}
        </div>
      `;
    }

    return html`
      <p class="lead">
        On the environment you want to connect, open Environment Manager → Settings → "Share this environment"
        and generate a pairing code. Paste it here: endpoint, identity, and key are filled in and tested for you.
      </p>
      <label>
        <span>Pairing code</span>
        <textarea
          rows="4"
          spellcheck="false"
          placeholder="UMBFY-EM1.…"
          .value=${this._code}
          @input=${(e: Event) => (this._code = (e.target as HTMLTextAreaElement).value)}
        ></textarea>
      </label>
      <label>
        <span>Display name (optional)</span>
        <uui-input
          .value=${this._name}
          label="Display name"
          placeholder="Taken from the code"
          @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
        ></uui-input>
      </label>
      <fieldset>
        <legend>Promotion routes</legend>
        <label class="check">
          <input
            type="checkbox"
            .checked=${this._routeFromLocal}
            @change=${(e: Event) => (this._routeFromLocal = (e.target as HTMLInputElement).checked)}
          />
          <span>Allow promoting from this environment to the new one</span>
        </label>
        <label class="check">
          <input
            type="checkbox"
            .checked=${this._routeToLocal}
            @change=${(e: Event) => (this._routeToLocal = (e.target as HTMLInputElement).checked)}
          />
          <span>Allow promoting from the new environment to this one</span>
        </label>
        <p class="meta">Routes can be changed later in Settings.</p>
      </fieldset>
    `;
  }

  #renderShare() {
    return html`
      <p class="lead">
        Generate a code for this environment, then paste it into the site that will manage promotions.
        The code carries this site's URL, identity, and inbound key — treat it like a password.
      </p>
      <label>
        <span>Base URL peers will call</span>
        <uui-input
          .value=${this._shareBaseUrl}
          label="Base URL"
          placeholder="https://staging.example.com"
          @input=${(e: Event) => (this._shareBaseUrl = (e.target as HTMLInputElement).value)}
        ></uui-input>
      </label>
      <label>
        <span>Valid for (minutes)</span>
        <uui-input
          type="number"
          min="1"
          max="1440"
          .value=${String(this._shareLifetime)}
          label="Lifetime in minutes"
          @input=${(e: Event) => (this._shareLifetime = Number((e.target as HTMLInputElement).value) || 60)}
        ></uui-input>
      </label>
      <fieldset>
        <legend>The other site may</legend>
        ${[
          { deploy: false, label: "Compare with this site", hint: "It can read the schema here, and change nothing." },
          {
            deploy: true,
            label: "Compare and deploy to this site",
            hint: "Also turns on “Accept deployments” in the settings of this site.",
          },
        ].map(
          (option) => html`
            <label class="check">
              <input
                type="radio"
                name="access"
                .checked=${this._shareDeploy === option.deploy}
                @change=${() => {
                  this._shareDeploy = option.deploy;
                  // The code on screen was made for the other choice.
                  this._issued = undefined;
                }}
              />
              <span>${option.label}<br /><small class="meta">${option.hint}</small></span>
            </label>
          `,
        )}
      </fieldset>
      ${this._issued
        ? html`
            <div class="code-box" data-testid="em-pairing-code">
              <code>${this._issued.code}</code>
              <div class="code-actions">
                <uui-button
                  look="secondary"
                  label=${this._copied ? "Copied" : "Copy code"}
                  @click=${() => this.#copy()}
                ></uui-button>
                <span class="meta">Expires ${new Date(this._issued.expiresUtc).toLocaleString()}</span>
              </div>
              ${this._issued.warnings.length > 0
                ? html`
                    <ul class="warnings">
                      ${this._issued.warnings.map((warning) => html`<li>${warning}</li>`)}
                    </ul>
                  `
                : nothing}
            </div>
          `
        : nothing}
    `;
  }

  #renderManual() {
    return html`
      <p class="lead">
        The full form is still available: endpoint, environment type, API key, and expected identity.
        Use it when the other site cannot generate a code — for example an older package version.
      </p>
      <uui-button look="primary" label="Open the full form" @click=${() => this.#openManualForm()}></uui-button>
    `;
  }

  static override styles = css`
    uui-box {
      display: block;
    }

    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-bottom: var(--uui-size-space-4);
    }

    .tabs button {
      font: inherit;
      cursor: pointer;
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
      color: inherit;
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
    }

    .tabs button.active {
      border-color: var(--uui-color-current, var(--uui-color-border-emphasis));
      box-shadow: inset 0 -2px 0 var(--uui-color-current, transparent);
      font-weight: 650;
    }

    .lead {
      margin: 0 0 var(--uui-size-space-4);
      line-height: 1.5;
      color: var(--uui-color-text-alt);
    }

    label {
      display: grid;
      gap: var(--uui-size-space-1);
      margin-bottom: var(--uui-size-space-4);
    }

    label.check {
      grid-template-columns: auto 1fr;
      align-items: start;
      margin-bottom: var(--uui-size-space-2);
    }

    textarea {
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: var(--uui-type-small-size);
      width: 100%;
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: inherit;
      resize: vertical;
    }

    uui-input {
      width: 100%;
    }

    fieldset {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3);
    }

    legend {
      font-size: var(--uui-type-small-size);
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: var(--uui-color-text-alt);
    }

    .code-box {
      display: grid;
      gap: var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border-emphasis);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3);
    }

    code {
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: var(--uui-type-small-size);
      word-break: break-all;
      user-select: all;
    }

    .code-actions {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
    }

    .warnings {
      margin: 0;
      padding-left: 1.1rem;
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      font-size: var(--uui-type-small-size);
      display: grid;
      gap: 0.25rem;
    }

    .done h4 {
      margin: 0 0 var(--uui-size-space-2);
    }

    .probe {
      display: grid;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-2);
    }

    .meta {
      margin: 0;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .error {
      color: var(--uui-color-danger);
      margin: var(--uui-size-space-3) 0 0;
    }
  `;
}

export default UmbfyEmConnectEnvironmentModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-connect-environment-modal": UmbfyEmConnectEnvironmentModalElement;
  }
}
