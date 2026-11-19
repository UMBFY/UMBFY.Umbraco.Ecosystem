import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchReadiness, type ReadinessReportDto } from "../api/readiness.api.js";
import type { GetConfig } from "../api/request.js";
import { UMBFY_EM_SETUP_WIZARD_MODAL } from "../modals/setup-wizard.modal.token.js";
import { UMBFY_EM_CONNECT_ENVIRONMENT_MODAL } from "../modals/connect-environment.modal.token.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/readiness-panel.element.js";

/**
 * Setup landing page. The guided steps live in the setup wizard modal, which is the one
 * implementation; this page shows current readiness and opens it, so there is no second
 * copy of the setup flow to keep in sync.
 */
@customElement("umbfy-environment-manager-setup")
export class UmbfyEnvironmentManagerSetupElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _readiness?: ReadinessReportDto;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(run: (getConfig: GetConfig) => Promise<T>): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }

    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = "";
    try {
      this._readiness = await this.#withAuth((getConfig) => fetchReadiness(getConfig, this.#abort?.signal));
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }

      this._error = error instanceof Error ? error.message : "Readiness checks could not be loaded.";
    } finally {
      this._loading = false;
    }
  }

  async #openWizard(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_SETUP_WIZARD_MODAL, { data: {} });
    } catch {
      /* cancelled */
    }

    await this.#load();
  }

  async #openPairing(mode: "paste" | "share"): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_CONNECT_ENVIRONMENT_MODAL, { data: { mode } });
    } catch {
      /* cancelled */
    }

    await this.#load();
  }

  override render() {
    return html`
      <section class="environment-manager-page" data-testid="em-setup">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_setupTitle")}
          subtitle=${this.localize.term("environmentManager_setupSubtitle")}
        >
          <div slot="actions">
            <uui-button look="primary" label="Open setup" @click=${() => this.#openWizard()}></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._error ? html`<p class="em-error" role="alert">${this._error}</p>` : nothing}

        <uui-box headline="Set up in three steps">
          <ol class="plan">
            <li><strong>Name this environment</strong> — identity and type, saved from the backoffice.</li>
            <li>
              <strong>Connect another environment</strong> — paste a pairing code, or share one from here.
            </li>
            <li><strong>Check readiness</strong> — fix anything that would block a promotion.</li>
          </ol>
          <div class="actions">
            <uui-button look="primary" label="Open setup" @click=${() => this.#openWizard()}></uui-button>
            <uui-button
              look="secondary"
              label="Paste a pairing code"
              @click=${() => this.#openPairing("paste")}
            ></uui-button>
            <uui-button
              look="secondary"
              label="Share this environment"
              @click=${() => this.#openPairing("share")}
            ></uui-button>
            <uui-button
              look="secondary"
              href=${`${UMBFY_EM_SECTION_PATH}/view/settings`}
              label=${this.localize.term("environmentManager_navSettings")}
            ></uui-button>
          </div>
        </uui-box>

        <uui-box headline="Readiness">
          <umbfy-em-readiness-panel
            .report=${this._readiness}
            .loading=${this._loading}
          ></umbfy-em-readiness-panel>
          <uui-button look="secondary" label="Re-run checks" @click=${() => this.#load()}></uui-button>
        </uui-box>
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      uui-box {
        display: block;
      }

      .plan {
        margin: 0 0 var(--uui-size-space-4);
        padding-left: 1.2rem;
        display: grid;
        gap: var(--uui-size-space-2);
        line-height: 1.5;
      }

      .actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      umbfy-em-readiness-panel {
        margin-bottom: var(--uui-size-space-4);
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerSetupElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-setup": UmbfyEnvironmentManagerSetupElement;
  }
}
