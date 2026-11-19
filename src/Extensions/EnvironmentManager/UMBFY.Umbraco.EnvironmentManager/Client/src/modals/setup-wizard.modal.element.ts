import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { ensureLocalEnvironment, fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import { listPromotionRoutes, type PromotionRouteDto } from "../api/routes.api.js";
import {
  fetchLocalSettings,
  saveLocalSettings,
  settingFor,
  type LocalSettingsDto,
} from "../api/settings.api.js";
import { fetchReadiness, type ReadinessReportDto } from "../api/readiness.api.js";
import { saveSetup, SETUP_STEPS } from "../api/setup.api.js";
import type { GetConfig } from "../api/request.js";
import { UMBFY_EM_CONNECT_ENVIRONMENT_MODAL } from "./connect-environment.modal.token.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import type { SetupWizardModalData, SetupWizardModalValue } from "./setup-wizard.modal.token.js";
import "../ui/readiness-panel.element.js";

type StepId = "identify" | "connect" | "verify";

const STEPS: Array<{ id: StepId; title: string; summary: string }> = [
  {
    id: "identify",
    title: "Name this environment",
    summary: "Give this installation a stable identity and the right type.",
  },
  {
    id: "connect",
    title: "Connect another environment",
    summary: "Paste a pairing code, or share one so another site can connect to this one.",
  },
  {
    id: "verify",
    title: "Check readiness",
    summary: "Confirm nothing blocks compare → plan → promote.",
  },
];

/**
 * Three-step guided setup. Every step performs the work inline and derives its own completion
 * from server state — there are no "mark complete" buttons to click, because a checkbox the
 * user ticks themselves tells nobody whether the environment actually works.
 */
@customElement("umbfy-em-setup-wizard-modal")
export class UmbfyEmSetupWizardModalElement extends UmbModalBaseElement<
  SetupWizardModalData,
  SetupWizardModalValue
> {
  @state() private _step: StepId = "identify";
  @state() private _loading = true;
  @state() private _busy = false;
  @state() private _error = "";
  @state() private _message = "";

  @state() private _settings?: LocalSettingsDto;
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _routes: PromotionRouteDto[] = [];
  @state() private _readiness?: ReadinessReportDto;

  @state() private _identity = "";
  @state() private _type = "";

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load(true);
  }

  async #auth(): Promise<GetConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }

    return async () => auth.getOpenApiConfiguration();
  }

  async #load(selectStep = false): Promise<void> {
    this._loading = true;
    this._error = "";
    try {
      const getConfig = await this.#auth();
      const [settings, envs, routes, readiness] = await Promise.all([
        fetchLocalSettings(getConfig),
        fetchEnvironments(getConfig).catch(() => ({ items: [], total: 0 })),
        listPromotionRoutes(getConfig).catch(() => [] as PromotionRouteDto[]),
        fetchReadiness(getConfig).catch(() => undefined),
      ]);

      this._settings = settings;
      this._envs = envs.items;
      this._routes = routes;
      this._readiness = readiness;
      this._identity = settings.localIdentity === "ENV-LOCAL" ? settings.suggestedIdentity : settings.localIdentity;
      this._type = settings.localEnvironmentType;

      if (selectStep) {
        this._step = this.#firstIncompleteStep();
      }
    } catch (error) {
      this._error = error instanceof Error ? error.message : "Setup state could not be loaded.";
    } finally {
      this._loading = false;
    }
  }

  /** Step completion is derived from server state, never from a stored checkbox. */
  #isDone(step: StepId): boolean {
    switch (step) {
      case "identify":
        return (
          !!this._settings &&
          this._settings.localIdentity !== "ENV-LOCAL" &&
          this._envs.some((e) => e.type.toLowerCase() === "local")
        );
      case "connect":
        // A registered peer, and nothing else. An inbound key counted as "done" here, so the
        // step showed Done while the readiness check directly below it said no environment was
        // connected — and an inbound key from configuration had never involved pairing at all.
        return this._envs.some((e) => e.type.toLowerCase() !== "local");
      case "verify":
        return this._readiness?.isReady === true;
      default:
        return false;
    }
  }

  #firstIncompleteStep(): StepId {
    return STEPS.find((step) => !this.#isDone(step.id))?.id ?? "verify";
  }

  async #saveIdentity(): Promise<void> {
    this._busy = true;
    this._error = "";
    this._message = "";
    try {
      const getConfig = await this.#auth();
      const identityEditable = settingFor(this._settings, "LocalIdentity")?.isEditable ?? true;
      const typeEditable = settingFor(this._settings, "LocalEnvironmentType")?.isEditable ?? true;

      if (identityEditable || typeEditable) {
        await saveLocalSettings(getConfig, {
          localIdentity: identityEditable ? this._identity.trim() : undefined,
          localEnvironmentType: typeEditable ? this._type : undefined,
        });
      }

      // Register this installation so it can be a promotion source or target.
      await ensureLocalEnvironment(getConfig);
      this._message = "This environment is named and registered.";
      await this.#load();
      this._step = "connect";
    } catch (error) {
      this._error = error instanceof Error ? error.message : "The identity could not be saved.";
    } finally {
      this._busy = false;
    }
  }

  async #openPairing(mode: "paste" | "share"): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_CONNECT_ENVIRONMENT_MODAL, { data: { mode } });
    } catch {
      /* cancelled */
    }

    await this.#load();
  }

  async #finish(): Promise<void> {
    this._busy = true;
    try {
      // Keep the legacy step record in sync for installs that read it, then close.
      const getConfig = await this.#auth();
      await saveSetup(getConfig, [...SETUP_STEPS]).catch(() => undefined);
      this.value = { completed: this._readiness?.isReady ?? false };
      this._submitModal();
    } finally {
      this._busy = false;
    }
  }

  override render() {
    return html`
      <umb-body-layout headline="Set up Environment Manager">
        ${this._loading
          ? html`<p class="muted">Loading…</p>`
          : html`
              ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
              ${this._message ? html`<p class="ok" role="status">${this._message}</p>` : nothing}
              <ol class="steps">
                ${STEPS.map((step, index) => this.#renderStep(step, index))}
              </ol>
            `}
        <div slot="actions">
          <uui-button look="secondary" label="Close" @click=${() => this._rejectModal()}></uui-button>
          ${this._readiness?.isReady
            ? html`<uui-button
                look="primary"
                label="Finish"
                ?disabled=${this._busy}
                @click=${() => this.#finish()}
              ></uui-button>`
            : nothing}
        </div>
      </umb-body-layout>
    `;
  }

  #renderStep(step: { id: StepId; title: string; summary: string }, index: number) {
    const done = this.#isDone(step.id);
    const active = this._step === step.id;

    return html`
      <li class=${active ? "active" : done ? "done" : ""} data-step=${step.id}>
        <button type="button" class="step-head" @click=${() => (this._step = step.id)}>
          <span class="index">${index + 1}</span>
          <span class="title">
            <strong>${step.title}</strong>
            <span class="muted">${step.summary}</span>
          </span>
          <span class="state">${done ? "Done" : active ? "Now" : "To do"}</span>
        </button>
        ${active ? html`<div class="body">${this.#renderStepBody(step.id)}</div>` : nothing}
      </li>
    `;
  }

  #renderStepBody(step: StepId) {
    switch (step) {
      case "identify":
        return this.#renderIdentify();
      case "connect":
        return this.#renderConnect();
      case "verify":
        return this.#renderVerify();
      default:
        return nothing;
    }
  }

  #renderIdentify() {
    const identityPinned = settingFor(this._settings, "LocalIdentity")?.isEditable === false;
    const typePinned = settingFor(this._settings, "LocalEnvironmentType")?.isEditable === false;

    return html`
      <p>
        Peers recognise this installation by its identity — it is never guessed from the URL, and licensing
        counts logical environments by it. Keep one identity per environment, even behind a load balancer.
      </p>
      <label>
        <span>Identity</span>
        <uui-input
          .value=${this._identity}
          label="Identity"
          placeholder=${this._settings?.suggestedIdentity ?? ""}
          ?disabled=${identityPinned}
          @input=${(e: Event) => (this._identity = (e.target as HTMLInputElement).value)}
        ></uui-input>
        ${identityPinned
          ? html`<span class="muted">Set in appsettings; change it there.</span>`
          : html`<span class="muted">Suggested: ${this._settings?.suggestedIdentity}</span>`}
      </label>
      <label>
        <span>Environment type</span>
        <select
          .value=${this._type}
          ?disabled=${typePinned}
          @change=${(e: Event) => (this._type = (e.target as HTMLSelectElement).value)}
        >
          ${(this._settings?.environmentTypes ?? []).map(
            (type) => html`<option value=${type} ?selected=${type === this._type}>${type}</option>`,
          )}
        </select>
        ${typePinned ? html`<span class="muted">Set in appsettings; change it there.</span>` : nothing}
      </label>
      <div class="actions">
        <uui-button
          look="primary"
          label=${this._busy ? "Saving…" : "Save and continue"}
          ?disabled=${this._busy || !this._identity.trim()}
          @click=${() => this.#saveIdentity()}
        ></uui-button>
      </div>
    `;
  }

  #renderConnect() {
    const peers = this._envs.filter((e) => e.type.toLowerCase() !== "local");
    return html`
      <p>
        Environment Manager needs a second environment to compare against. Pairing moves the endpoint,
        identity, and key in one copy/paste — and tests the connection immediately.
      </p>
      <div class="actions">
        <uui-button
          look="primary"
          label="Paste a pairing code"
          ?disabled=${this._busy}
          @click=${() => this.#openPairing("paste")}
        ></uui-button>
        <uui-button
          look="secondary"
          label="Share this environment"
          ?disabled=${this._busy}
          @click=${() => this.#openPairing("share")}
        ></uui-button>
      </div>
      ${peers.length > 0
        ? html`
            <ul class="peers">
              ${peers.map(
                (peer) => html`
                  <li>
                    <strong>${peer.name}</strong>
                    <span class="muted">
                      ${peer.type} ·
                      ${peer.lastSuccessfulConnectionUtc
                        ? `connected ${new Date(peer.lastSuccessfulConnectionUtc).toLocaleString()}`
                        : "never connected — test it from Environments"}
                    </span>
                  </li>
                `,
              )}
            </ul>
            <p class="muted">
              ${this._routes.length > 0
                ? `${this._routes.length} promotion route(s) defined.`
                : "No promotion route yet — add one in Settings, or tick the route options while pairing."}
            </p>
          `
        : html`<p class="muted">No other environment is connected yet.</p>`}
      <div class="actions">
        <uui-button look="secondary" label="Continue" @click=${() => (this._step = "verify")}></uui-button>
      </div>
    `;
  }

  #renderVerify() {
    return html`
      <umbfy-em-readiness-panel .report=${this._readiness} actionable-only></umbfy-em-readiness-panel>
      <div class="actions">
        <uui-button
          look="secondary"
          label="Re-run checks"
          ?disabled=${this._busy}
          @click=${() => this.#load()}
        ></uui-button>
        <uui-button
          look="secondary"
          href=${`${UMBFY_EM_SECTION_PATH}/view/settings`}
          label="Open Settings"
        ></uui-button>
      </div>
    `;
  }

  static override styles = css`
    .steps {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-3);
    }

    li {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      overflow: hidden;
    }

    li.active {
      border-color: var(--uui-color-current, var(--uui-color-border-emphasis));
    }

    .step-head {
      display: grid;
      grid-template-columns: auto 1fr auto;
      align-items: center;
      gap: var(--uui-size-space-3);
      width: 100%;
      border: none;
      background: var(--uui-color-surface);
      color: inherit;
      font: inherit;
      text-align: left;
      padding: var(--uui-size-space-3);
      cursor: pointer;
    }

    .index {
      width: 1.75rem;
      height: 1.75rem;
      border-radius: 999px;
      border: 1px solid var(--uui-color-border-emphasis);
      display: inline-grid;
      place-items: center;
      font-weight: 650;
    }

    li.done .index {
      border-color: var(--uui-color-positive, var(--uui-color-current));
      color: var(--uui-color-positive, var(--uui-color-current));
    }

    .title {
      display: grid;
      gap: 2px;
      min-width: 0;
    }

    .state {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }

    .body {
      display: grid;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-4);
      border-top: 1px solid var(--uui-color-divider-standalone, var(--uui-color-border));
    }

    .body p {
      margin: 0;
      line-height: 1.5;
    }

    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }

    uui-input,
    select {
      width: 100%;
    }

    select {
      min-height: 2.5rem;
      padding: 0.4rem 0.6rem;
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: inherit;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }

    .peers {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-2);
    }

    .peers li {
      border: none;
      display: grid;
      gap: 2px;
    }

    .muted {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }

    .error {
      color: var(--uui-color-danger);
    }

    .ok {
      color: var(--uui-color-positive, var(--uui-color-current));
    }
  `;
}

export default UmbfyEmSetupWizardModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-setup-wizard-modal": UmbfyEmSetupWizardModalElement;
  }
}
