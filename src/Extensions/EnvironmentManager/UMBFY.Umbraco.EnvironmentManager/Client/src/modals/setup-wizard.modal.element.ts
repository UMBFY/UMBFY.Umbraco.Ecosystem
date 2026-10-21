import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchDashboard } from "../api/dashboard.api.js";
import { ensureLocalEnvironment, fetchEnvironments } from "../api/environments.api.js";
import { listPromotionRoutes } from "../api/routes.api.js";
import {
  getSetup,
  nextIncompleteStep,
  saveSetup,
  SETUP_STEPS,
  withStepCompleted,
  type SetupStepName,
} from "../api/setup.api.js";
import { UMBFY_EM_ENVIRONMENT_FORM_MODAL } from "./environment-form.modal.token.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import type { SetupWizardModalData, SetupWizardModalValue } from "./setup-wizard.modal.token.js";

const STEP_COPY: Record<SetupStepName, { title: string; detail: string }> = {
  CurrentEnvironmentIdentified: {
    title: "1. Current instance",
    detail: "Identify this Umbraco site as the Local environment.",
  },
  RemoteAccessConfigured: {
    title: "2. Remote access",
    detail: "Confirm remote mutation stays denied by default and inbound credentials are understood.",
  },
  RemoteRegistered: {
    title: "3. Add remote environment",
    detail: "Register Staging, Production, or another remote with endpoint and authentication.",
  },
  ConnectionTested: {
    title: "4. Test connection",
    detail: "Probe a remote environment successfully before promoting schema.",
  },
  RoutesDefined: {
    title: "5. Configure routes",
    detail: "Define at least one promotion route (source → target).",
  },
  InitialSnapshotCaptured: {
    title: "6. Initial snapshot",
    detail: "Capture a successful schema snapshot for Local or a remote.",
  },
  Completed: {
    title: "7. Review",
    detail: "Setup is complete. Use Overview and Sync & Deploy for day-to-day operations.",
  },
};

@customElement("umbfy-em-setup-wizard-modal")
export class UmbfyEmSetupWizardModalElement extends UmbModalBaseElement<
  SetupWizardModalData,
  SetupWizardModalValue
> {
  @state() private _completed: string[] = [];
  @state() private _step: SetupStepName = "CurrentEnvironmentIdentified";
  @state() private _loading = true;
  @state() private _busy = false;
  @state() private _error = "";
  @state() private _derived: string[] = [];

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  async #auth() {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return async () => auth.getOpenApiConfiguration();
  }

  async #load(): Promise<void> {
    this._loading = true;
    this._error = "";
    try {
      const getConfig = await this.#auth();
      const [setup, dashboard, envs, routes] = await Promise.all([
        getSetup(getConfig),
        fetchDashboard(getConfig).catch(() => null),
        fetchEnvironments(getConfig).catch(() => ({ items: [], total: 0 })),
        listPromotionRoutes(getConfig).catch(() => []),
      ]);

      const derived: string[] = [];
      const hasLocal = envs.items.some((e) => e.type.toLowerCase() === "local");
      if (hasLocal || (dashboard?.environments.items.some((e) => e.isLocalInstance) ?? false)) {
        derived.push("CurrentEnvironmentIdentified");
      }
      if (envs.items.some((e) => e.type.toLowerCase() !== "local")) {
        derived.push("RemoteRegistered");
      }
      if (envs.items.some((e) => e.lastSuccessfulConnectionUtc || /healthy|degraded/i.test(e.connectionStatus))) {
        derived.push("ConnectionTested");
      }
      if (routes.length > 0) {
        derived.push("RoutesDefined");
      }
      if (dashboard?.environments.items.some((e) => e.lastSnapshotUtc)) {
        derived.push("InitialSnapshotCaptured");
      }

      this._derived = derived;
      const merged = withStepCompleted(
        [...setup.completedSteps, ...derived] as SetupStepName[],
        nextIncompleteStep([...setup.completedSteps, ...derived]),
      );
      // Keep authoritative store steps + derived hints without auto-writing Completed.
      this._completed = [...new Set([...setup.completedSteps, ...derived])];
      this._step = nextIncompleteStep(this._completed);
      void merged;
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._loading = false;
    }
  }

  async #persist(step: SetupStepName): Promise<void> {
    this._busy = true;
    this._error = "";
    try {
      const getConfig = await this.#auth();
      const next = withStepCompleted(this._completed, step);
      const saved = await saveSetup(getConfig, next);
      this._completed = saved.completedSteps;
      this._step = nextIncompleteStep(this._completed);
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = false;
    }
  }

  async #ensureLocal(): Promise<void> {
    this._busy = true;
    try {
      const getConfig = await this.#auth();
      await ensureLocalEnvironment(getConfig);
      await this.#persist("CurrentEnvironmentIdentified");
      await this.#load();
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = false;
    }
  }

  async #addRemote(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_FORM_MODAL, { data: { mode: "create" } });
      await this.#persist("RemoteRegistered");
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  #isDone(step: SetupStepName): boolean {
    return this._completed.includes(step) || this._derived.includes(step);
  }

  override render() {
    return html`
      <umb-body-layout headline="Environment Manager setup">
        ${this._loading
          ? html`<p class="muted">Loading setup state…</p>`
          : html`
              ${this._error ? html`<p class="error">${this._error}</p>` : nothing}
              <p class="muted">
                Steps marked complete from server configuration when possible. Manual confirmation remains available for
                steps the API cannot infer.
              </p>
              <ol class="steps">
                ${SETUP_STEPS.map((step) => {
                  const copy = STEP_COPY[step];
                  const done = this.#isDone(step);
                  const active = this._step === step;
                  return html`
                    <li class=${active ? "active" : done ? "done" : ""}>
                      <button type="button" class="step-btn" @click=${() => (this._step = step)}>
                        <strong>${copy.title}</strong>
                        <span>${done ? "Complete" : active ? "Current" : "Pending"}</span>
                      </button>
                      ${active
                        ? html`
                            <p>${copy.detail}</p>
                            ${this.#renderActions(step, done)}
                          `
                        : nothing}
                    </li>
                  `;
                })}
              </ol>
            `}
        <div slot="actions">
          <uui-button look="secondary" label="Close" @click=${() => this._rejectModal()}></uui-button>
          <uui-button
            look="primary"
            label="Finish"
            @click=${() => {
              this.value = { completed: !this._completed.includes("Completed") ? false : true };
              this._submitModal();
            }}
          ></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  #renderActions(step: SetupStepName, done: boolean) {
    switch (step) {
      case "CurrentEnvironmentIdentified":
        return html`
          <div class="actions">
            <uui-button look="primary" .disabled=${this._busy} label="Register local instance" @click=${() => this.#ensureLocal()}></uui-button>
            ${done ? nothing : html`<uui-button look="secondary" .disabled=${this._busy} label="Mark complete" @click=${() => this.#persist(step)}></uui-button>`}
          </div>
        `;
      case "RemoteAccessConfigured":
        return html`
          <div class="actions">
            <uui-button look="primary" .disabled=${this._busy || done} label="Confirm remote access posture" @click=${() => this.#persist(step)}></uui-button>
          </div>
        `;
      case "RemoteRegistered":
        return html`
          <div class="actions">
            <uui-button look="primary" .disabled=${this._busy} label="Add remote environment" @click=${() => this.#addRemote()}></uui-button>
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/environments`} label="Open Environments"></uui-button>
          </div>
        `;
      case "ConnectionTested":
        return html`
          <div class="actions">
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/environments`} label="Test in Environments"></uui-button>
            <uui-button look="secondary" .disabled=${this._busy || done} label="Mark complete" @click=${() => this.#persist(step)}></uui-button>
          </div>
        `;
      case "RoutesDefined":
        return html`
          <div class="actions">
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/settings`} label="Open Settings routes"></uui-button>
            <uui-button look="secondary" .disabled=${this._busy || done} label="Mark complete" @click=${() => this.#persist(step)}></uui-button>
          </div>
        `;
      case "InitialSnapshotCaptured":
        return html`
          <div class="actions">
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/environments`} label="Capture snapshot"></uui-button>
            <uui-button look="secondary" .disabled=${this._busy || done} label="Mark complete" @click=${() => this.#persist(step)}></uui-button>
          </div>
        `;
      case "Completed":
        return html`
          <div class="actions">
            <uui-button look="primary" .disabled=${this._busy} label="Mark setup complete" @click=${() => this.#persist(step)}></uui-button>
            <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/overview`} label="Go to Overview"></uui-button>
          </div>
        `;
      default:
        return nothing;
    }
  }

  static override styles = css`
    .steps {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-3);
    }
    .step-btn {
      display: flex;
      justify-content: space-between;
      width: 100%;
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
      color: inherit;
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3);
      cursor: pointer;
      text-align: left;
    }
    li.done .step-btn {
      border-color: var(--uui-color-positive, var(--uui-color-border-emphasis));
    }
    li.active .step-btn {
      border-color: var(--uui-color-current, var(--uui-color-border-emphasis));
      box-shadow: 0 0 0 1px var(--uui-color-current, transparent);
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin: var(--uui-size-space-2) 0 var(--uui-size-space-4);
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyEmSetupWizardModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-setup-wizard-modal": UmbfyEmSetupWizardModalElement;
  }
}
