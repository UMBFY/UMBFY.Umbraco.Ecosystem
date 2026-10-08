import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import { listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import {
  getVerification,
  listVerifications,
  verifyDeployment,
  type VerificationDto,
} from "../api/verifications.api.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/status-badge.element.js";
import "../ui/empty-state.element.js";

@customElement("umbfy-environment-manager-verification")
export class UmbfyEnvironmentManagerVerificationElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _deployments: DeploymentDto[] = [];
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _selectedDeploymentId = "";
  @state() private _verifications: VerificationDto[] = [];
  @state() private _selected?: VerificationDto;
  @state() private _busy = false;
  @state() private _actionError = "";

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
      const [deployments, envs] = await this.#withAuth(async (getConfig) =>
        Promise.all([listDeployments(getConfig, { take: 50 }, signal), fetchEnvironments(getConfig, signal)]),
      );
      this._deployments = deployments;
      this._envs = envs.items;
      if (!this._selectedDeploymentId && deployments[0]) {
        this._selectedDeploymentId = deployments[0].id;
        await this.#loadVerifications();
      }
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  async #loadVerifications(): Promise<void> {
    if (!this._selectedDeploymentId) {
      this._verifications = [];
      this._selected = undefined;
      return;
    }
    this._actionError = "";
    try {
      this._verifications = await this.#withAuth((getConfig) =>
        listVerifications(getConfig, this._selectedDeploymentId),
      );
      this._selected = this._verifications[0];
    } catch (error) {
      this._actionError = (error as Error).message;
      this._verifications = [];
      this._selected = undefined;
    }
  }

  async #onSelectDeployment(e: Event): Promise<void> {
    this._selectedDeploymentId = (e.target as HTMLSelectElement).value;
    await this.#loadVerifications();
  }

  async #verify(): Promise<void> {
    if (!this._selectedDeploymentId) return;
    this._busy = true;
    this._actionError = "";
    try {
      const result = await this.#withAuth((getConfig) => verifyDeployment(getConfig, this._selectedDeploymentId));
      this._verifications = [result, ...this._verifications.filter((v) => v.id !== result.id)];
      this._selected = result;
    } catch (error) {
      this._actionError = (error as Error).message;
    } finally {
      this._busy = false;
    }
  }

  async #selectVerification(id: string): Promise<void> {
    try {
      this._selected = await this.#withAuth((getConfig) => getVerification(getConfig, id));
    } catch (error) {
      this._actionError = (error as Error).message;
    }
  }

  #envName(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  override render() {
    const v = this._selected;
    return html`
      <section class="em-shell">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_verificationTitle")}
          subtitle=${this.localize.term("environmentManager_verificationSubtitle")}
        >
          <div slot="actions">
            <uui-button
              look="primary"
              ?disabled=${this._busy || !this._selectedDeploymentId}
              label=${this._busy
                ? this.localize.term("environmentManager_verifyPhaseCapture")
                : this.localize.term("environmentManager_verifyAction")}
              @click=${() => this.#verify()}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        <p class="em-meta">${this.localize.term("environmentManager_verifyNoRepair")}</p>
        <p class="em-meta">${this.localize.term("environmentManager_verifyIndependent")}</p>

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_deploymentsLoading")}</p>`
          : this._error
            ? html`<p class="em-error">${this.localize.term("environmentManager_deploymentsError")}</p>`
            : this._deployments.length === 0
              ? html`
                  <umbfy-em-empty-state
                    heading="No deployments to verify"
                    detail="Execute a promotion first, then verify destination managed state independently."
                  ></umbfy-em-empty-state>
                `
              : html`
                  <label class="picker">
                    <span>Deployment</span>
                    <select .value=${this._selectedDeploymentId} @change=${(e: Event) => this.#onSelectDeployment(e)}>
                      ${this._deployments.map(
                        (d) => html`
                          <option value=${d.id}>
                            ${d.id.slice(0, 8)} · ${d.status} · ${this.#envName(d.sourceEnvironmentId)} →
                            ${this.#envName(d.targetEnvironmentId)}
                          </option>
                        `,
                      )}
                    </select>
                  </label>

                  ${this._actionError ? html`<p class="em-error" role="alert">${this._actionError}</p>` : nothing}

                  <div class="layout">
                    <ul class="history">
                      ${this._verifications.length === 0
                        ? html`<li class="em-muted">No verification runs for this deployment yet.</li>`
                        : repeat(
                            this._verifications,
                            (item) => item.id,
                            (item) => html`
                              <li>
                                <button type="button" class=${v?.id === item.id ? "selected" : ""} @click=${() => this.#selectVerification(item.id)}>
                                  <umbfy-em-status-badge status=${item.status}></umbfy-em-status-badge>
                                  <span class="em-meta">${item.startedUtc}</span>
                                </button>
                              </li>
                            `,
                          )}
                    </ul>

                    <div class="result">
                      ${v
                        ? html`
                            <div class="summary">
                              <umbfy-em-status-badge status=${v.status}></umbfy-em-status-badge>
                              <span class="em-meta">Fingerprint ${v.fingerprint.slice(0, 16)}…</span>
                            </div>
                            <div class="em-grid-2 counts">
                              <div><strong>${v.summary.matched}</strong><span class="em-meta"> matched</span></div>
                              <div><strong>${v.summary.mismatched}</strong><span class="em-meta"> mismatched</span></div>
                              <div><strong>${v.summary.unexpectedAdded + v.summary.unexpectedModified + v.summary.unexpectedRemoved}</strong><span class="em-meta"> unexpected</span></div>
                              <div><strong>${v.summary.dependencyIssues}</strong><span class="em-meta"> dependency issues</span></div>
                            </div>
                            <p class="em-meta">
                              Execution status and schema verification are separate. Cluster convergence is reported on Overview when available.
                            </p>
                            ${v.findings.length
                              ? html`
                                  <h3>Findings</h3>
                                  <ul class="findings">
                                    ${repeat(
                                      v.findings,
                                      (f, i) => `${f.code}-${i}`,
                                      (f) => html`
                                        <li>
                                          <umbfy-em-status-badge status=${f.severity}></umbfy-em-status-badge>
                                          <span>${f.message}</span>
                                        </li>
                                      `,
                                    )}
                                  </ul>
                                `
                              : nothing}
                          `
                        : html`<p class="em-muted">Select or run a verification.</p>`}
                    </div>
                  </div>
                `}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .picker {
        display: grid;
        gap: 0.35rem;
        max-width: 40rem;
      }

      .picker select {
        padding: 0.4rem 0.55rem;
        border-radius: var(--uui-border-radius);
        border: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface, transparent);
        color: var(--uui-color-text);
      }

      .layout {
        display: grid;
        grid-template-columns: minmax(12rem, 18rem) 1fr;
        gap: var(--uui-size-space-4);
      }

      .history {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
      }

      .history button {
        width: 100%;
        text-align: left;
        display: grid;
        gap: 0.25rem;
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: transparent;
        color: inherit;
        cursor: pointer;
      }

      .history button.selected,
      .history button:focus-visible {
        border-color: var(--uui-color-current, #1565c0);
        outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
      }

      .result {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-4);
        display: grid;
        gap: var(--uui-size-space-3);
      }

      .summary {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      .counts > div {
        padding: var(--uui-size-space-2) 0;
        border-bottom: 1px solid var(--uui-color-border);
      }

      h3 {
        margin: 0;
        font-size: var(--uui-type-h5-size);
      }

      .findings {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
      }

      .findings li {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      @media (max-width: 1023px) {
        .layout {
          grid-template-columns: 1fr;
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerVerificationElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-verification": UmbfyEnvironmentManagerVerificationElement;
  }
}
