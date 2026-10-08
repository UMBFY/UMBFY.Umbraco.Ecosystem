import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import { getDeployment, listDeployments, type DeploymentDto } from "../api/deployments.api.js";

const ACTIVE_STATUSES = new Set(["Running", "Pending", "Queued", "Cancelling"]);
const POLL_MS = 4000;

@customElement("umbfy-environment-manager-deployments")
export class UmbfyEnvironmentManagerDeploymentsElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _items: DeploymentDto[] = [];
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _tab: "all" | "active" | "history" = "all";
  @state() private _polling = false;

  #abort?: AbortController;
  #pollTimer?: ReturnType<typeof setInterval>;

  override connectedCallback(): void {
    super.connectedCallback();
    // History alias opens the same element; default to history tab when path ends with /history
    if (typeof location !== "undefined" && /\/history\/?$/.test(location.pathname)) {
      this._tab = "history";
    }
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#stopPolling();
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  #stopPolling(): void {
    if (this.#pollTimer) {
      clearInterval(this.#pollTimer);
      this.#pollTimer = undefined;
    }
    this._polling = false;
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
        Promise.all([listDeployments(getConfig, { take: 100 }, signal), fetchEnvironments(getConfig, signal)]),
      );
      this._items = deployments;
      this._envs = envs.items;
      this.#syncPolling();
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._items = [];
    } finally {
      this._loading = false;
    }
  }

  #syncPolling(): void {
    const hasActive = this._items.some((d) => ACTIVE_STATUSES.has(d.status));
    if (hasActive && !this.#pollTimer) {
      this._polling = true;
      this.#pollTimer = setInterval(() => void this.#pollActive(), POLL_MS);
    } else if (!hasActive) {
      this.#stopPolling();
    }
  }

  async #pollActive(): Promise<void> {
    const active = this._items.filter((d) => ACTIVE_STATUSES.has(d.status));
    if (active.length === 0) {
      this.#stopPolling();
      return;
    }
    try {
      const updated = await this.#withAuth(async (getConfig) =>
        Promise.all(active.map((d) => getDeployment(getConfig, d.id))),
      );
      const byId = new Map(updated.map((d) => [d.id, d]));
      this._items = this._items.map((d) => byId.get(d.id) ?? d);
      this.#syncPolling();
    } catch {
      // Browser disconnect / transient errors: stop polling only; never cancel server transfer.
      this.#stopPolling();
    }
  }

  #envName(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #filtered(): DeploymentDto[] {
    if (this._tab === "active") {
      return this._items.filter((d) => ACTIVE_STATUSES.has(d.status));
    }
    if (this._tab === "history") {
      return this._items.filter((d) => !ACTIVE_STATUSES.has(d.status));
    }
    return this._items;
  }

  #needsRecovery(d: DeploymentDto): boolean {
    return ["Failed", "PartiallyApplied", "Cancelled"].includes(d.status);
  }

  override render() {
    const items = this.#filtered();
    return html`
      <section class="shell">
        <header class="header">
          <div>
            <h1>${this.localize.term("environmentManager_deploymentsTitle")}</h1>
            <p>${this.localize.term("environmentManager_deploymentsSubtitle")}</p>
          </div>
          <uui-button
            look="secondary"
            label=${this.localize.term("environmentManager_deploymentsRefresh")}
            @click=${() => this.#load()}
          ></uui-button>
        </header>

        <div class="tabs" role="tablist">
          <uui-button
            look=${this._tab === "all" ? "primary" : "secondary"}
            label=${this.localize.term("environmentManager_deploymentsTabAll")}
            @click=${() => (this._tab = "all")}
          ></uui-button>
          <uui-button
            look=${this._tab === "active" ? "primary" : "secondary"}
            label=${this.localize.term("environmentManager_deploymentsTabActive")}
            @click=${() => (this._tab = "active")}
          ></uui-button>
          <uui-button
            look=${this._tab === "history" ? "primary" : "secondary"}
            label=${this.localize.term("environmentManager_deploymentsTabHistory")}
            @click=${() => (this._tab = "history")}
          ></uui-button>
        </div>

        ${this._polling
          ? html`<p class="muted">${this.localize.term("environmentManager_deploymentsPolling")}</p>`
          : nothing}

        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_deploymentsLoading")}</p>`
          : this._error
            ? html`<p class="error">${this.localize.term("environmentManager_deploymentsError")}</p>`
            : items.length === 0
              ? html`<p class="muted">${this.localize.term("environmentManager_deploymentsEmpty")}</p>`
              : html`
                  <ul>
                    ${repeat(
                      items,
                      (d) => d.id,
                      (d) => html`
                        <li>
                          <div class="row">
                            <div>
                              <strong>${d.status}</strong>
                              <div class="meta">
                                <span
                                  >${this.localize.term("environmentManager_deploymentsSourceTarget")}:
                                  ${this.#envName(d.sourceEnvironmentId)} → ${this.#envName(d.targetEnvironmentId)}</span
                                >
                                <span
                                  >${this.localize.term("environmentManager_deploymentsProgress")}:
                                  ${d.succeededSteps}/${d.totalSteps}
                                  ${d.failedSteps ? ` (${d.failedSteps} failed)` : ""}</span
                                >
                                <span>${this.localize.term("environmentManager_deploymentsStarted")}: ${d.startedUtc}</span>
                                ${d.failureMessage ? html`<span class="error">${d.failureMessage}</span>` : nothing}
                              </div>
                            </div>
                            ${this.#needsRecovery(d)
                              ? html`
                                  <uui-button
                                    look="secondary"
                                    href="section/environment-manager/view/recovery"
                                    label=${this.localize.term("environmentManager_deploymentsRecover")}
                                  ></uui-button>
                                `
                              : nothing}
                          </div>
                        </li>
                      `,
                    )}
                  </ul>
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
      max-width: 60rem;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    .header {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }
    h1 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h3-size);
    }
    p {
      margin: 0;
      line-height: 1.5;
      color: var(--uui-color-text-alt);
    }
    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    li {
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-4);
    }
    .row {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }
    .meta {
      margin-top: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      display: grid;
      gap: 0.15rem;
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyEnvironmentManagerDeploymentsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-deployments": UmbfyEnvironmentManagerDeploymentsElement;
  }
}
