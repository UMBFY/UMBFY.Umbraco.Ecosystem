import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import { listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import {
  assessRecovery,
  listRecoveryExecutions,
  type RecoveryAssessmentDto,
  type RecoveryExecutionDto,
} from "../api/recovery.api.js";

@customElement("umbfy-environment-manager-recovery")
export class UmbfyEnvironmentManagerRecoveryElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _executions: RecoveryExecutionDto[] = [];
  @state() private _deployments: DeploymentDto[] = [];
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _selectedDeploymentId = "";
  @state() private _assessment?: RecoveryAssessmentDto;
  @state() private _busy = false;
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

  async #withAuth<T>(
    run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>,
  ): Promise<T> {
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
      const [executions, deployments, envs] = await this.#withAuth(async (getConfig) =>
        Promise.all([
          listRecoveryExecutions(getConfig, signal),
          listDeployments(getConfig, { take: 50 }, signal),
          fetchEnvironments(getConfig, signal),
        ]),
      );
      this._executions = executions;
      this._deployments = deployments;
      this._envs = envs.items;
      if (!this._selectedDeploymentId && deployments[0]) {
        this._selectedDeploymentId = deployments[0].id;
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

  async #assess(): Promise<void> {
    if (!this._selectedDeploymentId) {
      return;
    }
    this._busy = true;
    this._message = "";
    this._assessment = undefined;
    try {
      this._assessment = await this.#withAuth((getConfig) =>
        assessRecovery(getConfig, this._selectedDeploymentId),
      );
    } catch (error) {
      this._message = (error as Error).message || this.localize.term("environmentManager_recoveryFailed");
    } finally {
      this._busy = false;
    }
  }

  #envName(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  override render() {
    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_recoveryTitle")}</h1>
          <p>${this.localize.term("environmentManager_recoverySubtitle")}</p>
        </header>

        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_recoveryLoading")}</p>`
          : this._error
            ? html`<p class="error">${this.localize.term("environmentManager_recoveryError")}</p>`
            : html`
                <section>
                  <h2>${this.localize.term("environmentManager_recoveryExecutions")}</h2>
                  ${this._executions.length === 0
                    ? html`
                        <p class="muted">${this.localize.term("environmentManager_recoveryEmptyExecutions")}</p>
                        <p class="muted">${this.localize.term("environmentManager_recoveryEmptyHint")}</p>
                      `
                    : html`
                        <ul>
                          ${repeat(
                            this._executions,
                            (e) => e.id,
                            (e) => html`
                              <li>
                                <strong>${e.status}</strong>
                                <div class="meta">
                                  <span>Target: ${this.#envName(e.targetEnvironmentId)}</span>
                                  <span>Deployment: ${e.deploymentId.slice(0, 8)}…</span>
                                  <span>${e.startedUtc}</span>
                                  <span>${e.succeededSteps} succeeded · ${e.failedSteps} failed</span>
                                </div>
                              </li>
                            `,
                          )}
                        </ul>
                      `}
                </section>

                <section class="assess">
                  <h2>${this.localize.term("environmentManager_recoveryDeployments")}</h2>
                  ${this._deployments.length === 0
                    ? html`<p class="muted">${this.localize.term("environmentManager_recoveryNoDeployments")}</p>`
                    : html`
                        <label>
                          <span>Deployment</span>
                          <select
                            .value=${this._selectedDeploymentId}
                            @change=${(e: Event) =>
                              (this._selectedDeploymentId = (e.target as HTMLSelectElement).value)}
                          >
                            ${this._deployments.map(
                              (d) =>
                                html`<option value=${d.id}>
                                  ${d.status} · ${this.#envName(d.sourceEnvironmentId)} →
                                  ${this.#envName(d.targetEnvironmentId)} · ${d.startedUtc}
                                </option>`,
                            )}
                          </select>
                        </label>
                        <div class="actions">
                          <uui-button
                            look="primary"
                            .disabled=${this._busy || !this._selectedDeploymentId}
                            label=${this._busy
                              ? this.localize.term("environmentManager_recoveryAssessing")
                              : this.localize.term("environmentManager_recoveryAssessSelected")}
                            @click=${() => this.#assess()}
                          ></uui-button>
                          <uui-button
                            look="secondary"
                            href="section/environment-manager/view/compare"
                            label=${this.localize.term("environmentManager_recoveryOpenCompare")}
                          ></uui-button>
                        </div>
                      `}
                  ${this._assessment
                    ? html`
                        <div class="panel">
                          <strong>${this._assessment.status}</strong>
                          <p>
                            ${this.localize.term("environmentManager_recoveryApplied")}:
                            ${this._assessment.summary.appliedCount} ·
                            ${this.localize.term("environmentManager_recoveryUnapplied")}:
                            ${this._assessment.summary.unappliedCount} ·
                            ${this.localize.term("environmentManager_recoverySubsequent")}:
                            ${this._assessment.summary.subsequentCount} ·
                            ${this.localize.term("environmentManager_recoveryConflicts")}:
                            ${this._assessment.summary.conflictCount}
                          </p>
                          <p class="muted">${this.localize.term("environmentManager_recoveryManagedOnly")}</p>
                          <uui-button
                            look="secondary"
                            href="section/environment-manager/view/compare"
                            label=${this.localize.term("environmentManager_recoveryOpenCompare")}
                          ></uui-button>
                        </div>
                      `
                    : nothing}
                  ${this._message ? html`<p class="error">${this._message}</p>` : nothing}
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
      max-width: 56rem;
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
    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-3);
    }
    li {
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-3);
    }
    .meta {
      margin-top: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      display: grid;
      gap: 0.15rem;
    }
    .assess {
      display: grid;
      gap: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-border);
      padding-top: var(--uui-size-space-4);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    select {
      min-height: 2.5rem;
      padding: 0.4rem 0.6rem;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    .panel {
      display: grid;
      gap: var(--uui-size-space-2);
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyEnvironmentManagerRecoveryElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-recovery": UmbfyEnvironmentManagerRecoveryElement;
  }
}
