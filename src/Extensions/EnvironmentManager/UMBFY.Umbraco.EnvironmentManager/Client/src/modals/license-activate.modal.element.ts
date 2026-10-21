import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { activateLicense } from "../api/licensing.api.js";
import type {
  LicenseActivateModalData,
  LicenseActivateModalValue,
} from "./license-activate.modal.token.js";

@customElement("umbfy-em-license-activate-modal")
export class UmbfyEmLicenseActivateModalElement extends UmbModalBaseElement<
  LicenseActivateModalData,
  LicenseActivateModalValue
> {
  @state() private _envelope = "";
  @state() private _busy = false;
  @state() private _error = "";

  async #activate(): Promise<void> {
    this._busy = true;
    this._error = "";
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) throw new Error("Missing auth context");
      const getConfig = async () => auth.getOpenApiConfiguration();
      const result = await activateLicense(getConfig, this._envelope.trim());
      this.value = { activated: true, message: result.message };
      this._submitModal();
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = false;
    }
  }

  override render() {
    return html`
      <umb-body-layout headline="Activate license">
        <p class="muted">
          Paste a signed license envelope. Administrators only. Never paste private signing keys. The envelope is sent
          only to this site’s licensing API.
        </p>
        <uui-form-layout-item>
          <uui-label slot="label" for="envelope">Signed license envelope</uui-label>
          <textarea
            id="envelope"
            rows="10"
            .value=${this._envelope}
            @input=${(e: Event) => (this._envelope = (e.target as HTMLTextAreaElement).value)}
            placeholder='{"payload":"...","signature":"...","kid":"...","alg":"RS256"}'
          ></textarea>
        </uui-form-layout-item>
        ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
        <div slot="actions">
          <uui-button look="secondary" label="Cancel" @click=${() => this._rejectModal()}></uui-button>
          <uui-button
            look="primary"
            .disabled=${this._busy || !this._envelope.trim()}
            label=${this._busy ? "Activating…" : "Activate"}
            @click=${() => this.#activate()}
          ></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    textarea {
      width: 100%;
      font-family: var(--uui-font-family-monospace, monospace);
      font-size: 12px;
      min-height: 12rem;
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyEmLicenseActivateModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-license-activate-modal": UmbfyEmLicenseActivateModalElement;
  }
}
