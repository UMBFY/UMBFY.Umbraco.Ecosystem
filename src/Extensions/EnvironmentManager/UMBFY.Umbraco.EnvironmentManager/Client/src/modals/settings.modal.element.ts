import { css, html, customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMBFY_EM_PACKAGE_VERSION, UMBFY_EM_SECTION_PATH } from "../constants.js";
import type { EmSettingsModalData, EmSettingsModalValue } from "./settings.modal.token.js";
import { UMBFY_EM_SETUP_WIZARD_MODAL } from "./setup-wizard.modal.token.js";

@customElement("umbfy-em-settings-modal")
export class UmbfyEmSettingsModalElement extends UmbModalBaseElement<
  EmSettingsModalData,
  EmSettingsModalValue
> {
  async #openSetup(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_SETUP_WIZARD_MODAL, { data: {} });
    } catch {
      /* cancelled */
    }
  }

  override render() {
    return html`
      <umb-body-layout headline="Environment Manager settings">
        <div class="groups">
          <section>
            <h3>General</h3>
            <p>Package version <code>v${UMBFY_EM_PACKAGE_VERSION}</code>. V1 manages <strong>schema</strong> synchronization only — not content or media.</p>
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/settings`} label="Open full settings"></uui-button>
          </section>
          <section>
            <h3>Connections and security</h3>
            <p>Manage promotion routes and inbound local credentials from the full Settings workspace. Remote mutation remains denied by default.</p>
          </section>
          <section>
            <h3>Licensing</h3>
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/licensing`} label="Licensing"></uui-button>
          </section>
          <section>
            <h3>First-time setup</h3>
            <ol>
              <li>Grant the Environment Manager section to your user group.</li>
              <li>Confirm Local auto-registration on Overview.</li>
              <li>Add Staging or Production with API key authentication.</li>
              <li>Test connection, capture snapshots, then use Schema Sync &amp; Deploy.</li>
              <li>Review Activity for history, verification, and recovery eligibility.</li>
            </ol>
            <uui-button look="primary" label="Open setup wizard" @click=${() => this.#openSetup()}></uui-button>
          </section>
          <section>
            <h3>Advanced</h3>
            <p>Bootstrap a fresh target from a source snapshot when the destination has near-zero managed schema.</p>
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/bootstrap`} label="Bootstrap"></uui-button>
          </section>
        </div>
        <div slot="actions">
          <uui-button
            look="primary"
            label="Close"
            @click=${() => {
              this.value = { closed: true };
              this.modalContext?.submit();
            }}
          ></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .groups {
      display: grid;
      gap: var(--uui-size-space-5);
    }
    section {
      display: grid;
      gap: var(--uui-size-space-2);
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
    }
    h3 {
      margin: 0;
      font-size: var(--uui-type-h5-size);
    }
    p,
    ol {
      margin: 0;
      color: var(--uui-color-text-alt);
      line-height: 1.5;
    }
    code {
      font-family: var(--uui-font-family-monospace, monospace);
    }
  `;
}

export default UmbfyEmSettingsModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-settings-modal": UmbfyEmSettingsModalElement;
  }
}
