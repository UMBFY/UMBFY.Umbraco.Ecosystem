import { css, html, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "./compare.element.js";

type SyncStep = 1 | 2 | 3 | 4;

/**
 * Guided Schema Sync & Deploy workspace.
 * Reuses the existing compare/plan/execute surface while presenting a clear step model.
 * Backend remains authoritative for eligibility, approvals, and execution.
 */
@customElement("umbfy-environment-manager-sync-deploy")
export class UmbfyEnvironmentManagerSyncDeployElement extends UmbLitElement {
  @state() private _step: SyncStep = 1;

  #setStep(step: SyncStep): void {
    this._step = step;
  }

  override render() {
    return html`
      <section class="environment-manager-page" data-testid="em-sync-deploy">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_syncDeployTitle")}
          subtitle=${this.localize.term("environmentManager_syncDeploySubtitle")}
        ></umbfy-em-page-header>

        <p class="scope" role="note">${this.localize.term("environmentManager_syncDeployScopeNote")}</p>
        <p class="scope license-note" role="note">
          Free edition may restrict schema deployment, bootstrap, verification, recovery, or advanced approvals.
          Restricted capabilities are enforced by the licensing service — open Licensing for enabled vs restricted features.
        </p>

        <ol class="steps" aria-label="Sync and deploy steps">
          <li class=${this._step === 1 ? "active" : ""}>
            <button type="button" @click=${() => this.#setStep(1)}>1. Select</button>
          </li>
          <li class=${this._step === 2 ? "active" : ""}>
            <button type="button" @click=${() => this.#setStep(2)}>2. Compare</button>
          </li>
          <li class=${this._step === 3 ? "active" : ""}>
            <button type="button" @click=${() => this.#setStep(3)}>3. Review</button>
          </li>
          <li class=${this._step === 4 ? "active" : ""}>
            <button type="button" @click=${() => this.#setStep(4)}>4. Deploy</button>
          </li>
        </ol>

        <p class="em-meta step-hint">
          ${this._step === 1
            ? "Choose source and destination environments. Identical selection is blocked by the planner."
            : this._step === 2
              ? "Run comparison, inspect differences, dependencies, and impact."
              : this._step === 3
                ? "Generate the server-side plan and review approvals, risks, and blockers."
                : "Authorize and execute. Progress reflects durable server state — closing this view does not cancel a running transfer."}
        </p>

        <div class="workflow" data-step=${this._step}>
          <umbfy-environment-manager-compare></umbfy-environment-manager-compare>
        </div>
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .scope {
        margin: 0;
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border-left: 3px solid var(--uui-color-current, #3544b1);
        background: var(--uui-color-surface-alt, transparent);
        color: var(--uui-color-text-alt);
        line-height: 1.45;
      }

      .steps {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        grid-template-columns: repeat(4, minmax(0, 1fr));
        gap: var(--uui-size-space-2);
      }

      .steps button {
        width: 100%;
        min-height: 2.5rem;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface, transparent);
        color: var(--uui-color-text);
        cursor: pointer;
        font: inherit;
      }

      .steps li.active button {
        border-color: var(--uui-color-current, #3544b1);
        box-shadow: inset 0 -2px 0 var(--uui-color-current, #3544b1);
        font-weight: 650;
      }

      .steps button:focus-visible {
        outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
        outline-offset: 1px;
      }

      .step-hint {
        margin: 0;
      }

      .workflow {
        min-width: 0;
      }

      @media (max-width: 767px) {
        .steps {
          grid-template-columns: 1fr 1fr;
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerSyncDeployElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-sync-deploy": UmbfyEnvironmentManagerSyncDeployElement;
  }
}
