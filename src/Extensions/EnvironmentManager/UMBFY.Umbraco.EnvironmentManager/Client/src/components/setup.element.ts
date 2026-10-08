import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  captureSnapshot,
  createEnvironment,
  fetchEnvironments,
  fetchSafetyStatus,
  testConnection,
  type EnvironmentDto,
  type EnvironmentSafetyDto,
} from "../api/environments.api.js";
import {
  getSetup,
  nextIncompleteStep,
  saveSetup,
  withStepCompleted,
  SETUP_STEPS,
  type SetupStepName,
  type SetupStateDto,
} from "../api/setup.api.js";
import { createPromotionRoute, listPromotionRoutes, type PromotionRouteDto } from "../api/routes.api.js";

type OpenApiConfig = { base?: string; token: () => Promise<string | undefined> };

@customElement("umbfy-environment-manager-setup")
export class UmbfyEnvironmentManagerSetupElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _saving = false;
  @state() private _message = "";
  @state() private _setup?: SetupStateDto;
  @state() private _step: SetupStepName = "CurrentEnvironmentIdentified";
  @state() private _safety?: EnvironmentSafetyDto;
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _routes: PromotionRouteDto[] = [];
  @state() private _selectedEnvId = "";
  @state() private _routeSource = "";
  @state() private _routeTarget = "";
  @state() private _regName = "";
  @state() private _regType = "Development";
  @state() private _regEndpoint = "";
  @state() private _regApiKey = "";
  @state() private _regIdentity = "";
  @state() private _probeDetail = "";

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(run: (getConfig: () => Promise<OpenApiConfig>) => Promise<T>): Promise<T> {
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
    this._error = false;
    try {
      const signal = this.#abort.signal;
      const [setup, safety, envs, routes] = await this.#withAuth(async (getConfig) =>
        Promise.all([
          getSetup(getConfig, signal),
          fetchSafetyStatus(getConfig, signal),
          fetchEnvironments(getConfig, signal),
          listPromotionRoutes(getConfig, signal),
        ]),
      );
      this._setup = setup;
      this._safety = safety;
      this._envs = envs.items;
      this._routes = routes;
      this._step = nextIncompleteStep(setup.completedSteps);
      if (!this._selectedEnvId && envs.items[0]) {
        this._selectedEnvId = envs.items[0].id;
      }
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  async #persist(step: SetupStepName): Promise<void> {
    this._saving = true;
    this._message = "";
    try {
      const current = this._setup?.completedSteps ?? [];
      const next = withStepCompleted(current, step);
      const saved = await this.#withAuth((getConfig) => saveSetup(getConfig, next, this.#abort?.signal));
      this._setup = saved;
      this._message = this.localize.term("environmentManager_setupSaved");
      this._step = nextIncompleteStep(saved.completedSteps);
    } catch (error) {
      this._message = (error as Error).message;
    } finally {
      this._saving = false;
    }
  }

  async #registerRemote(): Promise<void> {
    this._saving = true;
    this._message = "";
    try {
      const created = await this.#withAuth((getConfig) =>
        createEnvironment(getConfig, {
          name: this._regName,
          type: this._regType,
          endpoint: this._regEndpoint,
          isEnabled: true,
          authenticationType: "ApiKey",
          expectedRemoteIdentity: this._regIdentity || undefined,
          apiKey: this._regApiKey,
        }),
      );
      this._envs = [...this._envs, created];
      this._selectedEnvId = created.id;
      await this.#persist("RemoteRegistered");
    } catch (error) {
      this._message = (error as Error).message || this.localize.term("environmentManager_formError");
      this._saving = false;
    }
  }

  async #testSelected(): Promise<void> {
    if (!this._selectedEnvId) {
      return;
    }
    this._saving = true;
    this._probeDetail = "";
    try {
      const probe = await this.#withAuth((getConfig) => testConnection(getConfig, this._selectedEnvId));
      this._probeDetail = `${probe.status}: ${probe.detail}`;
      await this.#persist("ConnectionTested");
    } catch (error) {
      this._message = (error as Error).message || this.localize.term("environmentManager_probeFailed");
      this._saving = false;
    }
  }

  async #addRoute(): Promise<void> {
    if (!this._routeSource || !this._routeTarget || this._routeSource === this._routeTarget) {
      this._message = this.localize.term("environmentManager_bootstrapSelectBoth");
      return;
    }
    this._saving = true;
    try {
      const route = await this.#withAuth((getConfig) =>
        createPromotionRoute(getConfig, {
          sourceEnvironmentId: this._routeSource,
          targetEnvironmentId: this._routeTarget,
        }),
      );
      this._routes = [...this._routes, route];
      await this.#persist("RoutesDefined");
    } catch (error) {
      this._message = (error as Error).message;
      this._saving = false;
    }
  }

  async #capture(): Promise<void> {
    if (!this._selectedEnvId) {
      return;
    }
    this._saving = true;
    try {
      await this.#withAuth((getConfig) => captureSnapshot(getConfig, this._selectedEnvId));
      await this.#persist("InitialSnapshotCaptured");
    } catch (error) {
      this._message = (error as Error).message || this.localize.term("environmentManager_snapshotCaptureFailed");
      this._saving = false;
    }
  }

  #envLabel(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #stepIndex(step: SetupStepName): number {
    return SETUP_STEPS.indexOf(step);
  }

  #renderStepBody() {
    switch (this._step) {
      case "CurrentEnvironmentIdentified":
        return html`
          <p>${this.localize.term("environmentManager_setupStepIdentifyBody")}</p>
          ${this._envs.length
            ? html`
                <ul class="list">
                  ${this._envs.map(
                    (e) => html`<li><strong>${e.name}</strong> · ${e.type}${e.isProduction ? " · Production" : ""}</li>`,
                  )}
                </ul>
              `
            : html`<p class="muted">${this.localize.term("environmentManager_setupNoEnvs")}</p>`}
          <uui-button
            look="primary"
            .disabled=${this._saving}
            label=${this.localize.term("environmentManager_setupMarkStep")}
            @click=${() => this.#persist("CurrentEnvironmentIdentified")}
          ></uui-button>
        `;
      case "RemoteAccessConfigured":
        return html`
          <p>${this.localize.term("environmentManager_setupStepRemoteAccessBody")}</p>
          <div class="panel">
            <strong>${this.localize.term("environmentManager_safetyDenied")}</strong>
            <p>${this._safety?.denialReason ?? ""}</p>
            <p class="mono">${this._safety?.pipeline ?? this.localize.term("environmentManager_safetyPipeline")}</p>
          </div>
          <uui-button
            look="primary"
            .disabled=${this._saving}
            label=${this.localize.term("environmentManager_setupMarkStep")}
            @click=${() => this.#persist("RemoteAccessConfigured")}
          ></uui-button>
        `;
      case "RemoteRegistered":
        return html`
          <p>${this.localize.term("environmentManager_setupStepRegisterBody")}</p>
          <form
            class="form"
            @submit=${(e: Event) => {
              e.preventDefault();
              void this.#registerRemote();
            }}
          >
            <label
              ><span>${this.localize.term("environmentManager_name")}</span
              ><uui-input .value=${this._regName} @input=${(e: Event) => (this._regName = (e.target as HTMLInputElement).value)} required></uui-input
            ></label>
            <label
              ><span>${this.localize.term("environmentManager_type")}</span>
              <select .value=${this._regType} @change=${(e: Event) => (this._regType = (e.target as HTMLSelectElement).value)}>
                <option>Local</option>
                <option>Development</option>
                <option>Testing</option>
                <option>Staging</option>
                <option>Production</option>
                <option>Custom</option>
              </select></label
            >
            <label
              ><span>${this.localize.term("environmentManager_endpoint")}</span
              ><uui-input .value=${this._regEndpoint} @input=${(e: Event) => (this._regEndpoint = (e.target as HTMLInputElement).value)}></uui-input
            ></label>
            <label
              ><span>${this.localize.term("environmentManager_expectedIdentity")}</span
              ><uui-input .value=${this._regIdentity} @input=${(e: Event) => (this._regIdentity = (e.target as HTMLInputElement).value)}></uui-input
            ></label>
            <label
              ><span>${this.localize.term("environmentManager_apiKey")}</span
              ><uui-input type="password" .value=${this._regApiKey} @input=${(e: Event) => (this._regApiKey = (e.target as HTMLInputElement).value)}></uui-input
            ></label>
            <uui-button type="submit" look="primary" .disabled=${this._saving} label=${this.localize.term("environmentManager_addEnvironment")}></uui-button>
          </form>
          ${this._envs.length
            ? html`<uui-button
                look="secondary"
                .disabled=${this._saving}
                label=${this.localize.term("environmentManager_setupMarkStep")}
                @click=${() => this.#persist("RemoteRegistered")}
              ></uui-button>`
            : nothing}
        `;
      case "ConnectionTested":
        return html`
          <p>${this.localize.term("environmentManager_setupStepTestBody")}</p>
          ${this.#renderEnvSelect()}
          <uui-button
            look="primary"
            .disabled=${this._saving || !this._selectedEnvId}
            label=${this.localize.term("environmentManager_testConnection")}
            @click=${() => this.#testSelected()}
          ></uui-button>
          ${this._probeDetail ? html`<p class="mono">${this._probeDetail}</p>` : nothing}
        `;
      case "RoutesDefined":
        return html`
          <p>${this.localize.term("environmentManager_setupStepRoutesBody")}</p>
          <div class="form">
            <label
              ><span>${this.localize.term("environmentManager_setupSource")}</span>
              <select .value=${this._routeSource} @change=${(e: Event) => (this._routeSource = (e.target as HTMLSelectElement).value)}>
                <option value="">—</option>
                ${this._envs.map((e) => html`<option value=${e.id}>${e.name}</option>`)}
              </select></label
            >
            <label
              ><span>${this.localize.term("environmentManager_setupTarget")}</span>
              <select .value=${this._routeTarget} @change=${(e: Event) => (this._routeTarget = (e.target as HTMLSelectElement).value)}>
                <option value="">—</option>
                ${this._envs.map((e) => html`<option value=${e.id}>${e.name}</option>`)}
              </select></label
            >
            <uui-button
              look="primary"
              .disabled=${this._saving}
              label=${this.localize.term("environmentManager_setupAddRoute")}
              @click=${() => this.#addRoute()}
            ></uui-button>
          </div>
          <ul class="list">
            ${this._routes.map(
              (r) =>
                html`<li>${this.#envLabel(r.sourceEnvironmentId)} → ${this.#envLabel(r.targetEnvironmentId)}${r.isEnabled ? "" : " (disabled)"}</li>`,
            )}
          </ul>
          ${this._routes.length
            ? html`<uui-button
                look="secondary"
                .disabled=${this._saving}
                label=${this.localize.term("environmentManager_setupMarkStep")}
                @click=${() => this.#persist("RoutesDefined")}
              ></uui-button>`
            : nothing}
        `;
      case "InitialSnapshotCaptured":
        return html`
          <p>${this.localize.term("environmentManager_setupStepSnapshotBody")}</p>
          ${this.#renderEnvSelect()}
          <uui-button
            look="primary"
            .disabled=${this._saving || !this._selectedEnvId}
            label=${this.localize.term("environmentManager_setupCapture")}
            @click=${() => this.#capture()}
          ></uui-button>
        `;
      case "Completed":
        return html`
          <p>${this.localize.term("environmentManager_setupStepSummaryBody")}</p>
          <ul class="list">
            ${SETUP_STEPS.filter((s) => s !== "Completed").map(
              (s) => html`
                <li>
                  ${this._setup?.completedSteps.includes(s) ? "✓" : "○"}
                  ${this.#stepLabel(s)}
                </li>
              `,
            )}
          </ul>
          ${this._setup && !this._setup.completedSteps.includes("Completed")
            ? html`<uui-button
                look="primary"
                .disabled=${this._saving}
                label=${this.localize.term("environmentManager_setupFinish")}
                @click=${() => this.#persist("Completed")}
              ></uui-button>`
            : html`<p><strong>${this.localize.term("environmentManager_setupComplete")}</strong></p>`}
        `;
      default:
        return nothing;
    }
  }

  #renderEnvSelect() {
    return html`
      <label>
        <span>${this.localize.term("environmentManager_setupSelectEnv")}</span>
        <select .value=${this._selectedEnvId} @change=${(e: Event) => (this._selectedEnvId = (e.target as HTMLSelectElement).value)}>
          ${this._envs.map((e) => html`<option value=${e.id}>${e.name} (${e.type})</option>`)}
        </select>
      </label>
    `;
  }

  #stepLabel(step: SetupStepName): string {
    switch (step) {
      case "CurrentEnvironmentIdentified":
        return this.localize.term("environmentManager_setupStepIdentify");
      case "RemoteAccessConfigured":
        return this.localize.term("environmentManager_setupStepRemoteAccess");
      case "RemoteRegistered":
        return this.localize.term("environmentManager_setupStepRegister");
      case "ConnectionTested":
        return this.localize.term("environmentManager_setupStepTest");
      case "RoutesDefined":
        return this.localize.term("environmentManager_setupStepRoutes");
      case "InitialSnapshotCaptured":
        return this.localize.term("environmentManager_setupStepSnapshot");
      case "Completed":
        return this.localize.term("environmentManager_setupStepSummary");
      default:
        return step;
    }
  }

  override render() {
    const idx = this.#stepIndex(this._step);
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_setupTitle")}</h1>
          <p>${this.localize.term("environmentManager_setupSubtitle")}</p>
        </header>

        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_setupLoading")}</p>`
          : this._error
            ? html`<p class="error">${this.localize.term("environmentManager_setupError")}</p>`
            : html`
                <ol class="steps">
                  ${SETUP_STEPS.map(
                    (s, i) => html`
                      <li class=${i === idx ? "current" : this._setup?.completedSteps.includes(s) ? "done" : ""}>
                        <button type="button" @click=${() => (this._step = s)}>${this.#stepLabel(s)}</button>
                      </li>
                    `,
                  )}
                </ol>
                <section class="step-body">
                  <h2>${this.#stepLabel(this._step)}</h2>
                  ${this.#renderStepBody()}
                  ${this._message ? html`<p class="muted">${this._message}</p>` : nothing}
                  ${this._saving ? html`<p class="muted">${this.localize.term("environmentManager_setupSaving")}</p>` : nothing}
                </section>
              `}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .shell {
      max-width: 52rem;
      display: grid;
      gap: var(--uui-size-space-5);
    }
    h1,
    h2 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h3-size);
    }
    h2 {
      font-size: var(--uui-type-h5-size);
    }
    p {
      margin: 0;
      line-height: 1.5;
      color: var(--uui-color-text-alt);
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
    .steps {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    .steps button {
      background: transparent;
      border: 1px solid var(--uui-color-border);
      padding: 0.35rem 0.6rem;
      cursor: pointer;
      color: var(--uui-color-text);
    }
    .steps .done button {
      border-color: var(--uui-color-border-emphasis);
    }
    .steps .current button {
      font-weight: 600;
      border-color: var(--uui-color-interactive);
    }
    .step-body {
      display: grid;
      gap: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-border);
      padding-top: var(--uui-size-space-4);
    }
    .form,
    .panel {
      display: grid;
      gap: var(--uui-size-space-3);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    select {
      min-height: 2.5rem;
      padding: 0.4rem 0.6rem;
    }
    .list {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-2);
    }
    .mono {
      font-family: var(--uui-font-family-monospace);
      font-size: var(--uui-type-small-size);
    }
  `;
}

export default UmbfyEnvironmentManagerSetupElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-setup": UmbfyEnvironmentManagerSetupElement;
  }
}
