import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import {
  cancelDeployment,
  getDeployment,
  listDeployments,
  type DeploymentDto,
} from "../api/deployments.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/status-badge.element.js";
import "../ui/empty-state.element.js";
import "../ui/transfer-progress.element.js";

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
  @state() private _selectedId = "";
  @state() private _cancelBusy = false;
  @state() private _actionError = "";
  @state() private _statusFilter = "";

  #abort?: AbortController;
  #pollTimer?: ReturnType<typeof setInterval>;

  override connectedCallback(): void {
    super.connectedCallback();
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
    }
    this.#pollTimer = undefined;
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
    this._actionError = "";
    try {
      const signal = this.#abort.signal;
      const [deployments, envs] = await this.#withAuth(async (getConfig) =>
        Promise.all([listDeployments(getConfig, { take: 100 }, signal), fetchEnvironments(getConfig, signal)]),
      );
      this._items = deployments;
      this._envs = envs.items;
      if (this._selectedId && !this._items.some((d) => d.id === this._selectedId)) {
        this._selectedId = "";
      }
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
      // Browser disconnect: stop polling only; never cancel server transfer.
      this.#stopPolling();
    }
  }

  #envName(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #filtered(): DeploymentDto[] {
    let items = this._items;
    if (this._tab === "active") {
      items = items.filter((d) => ACTIVE_STATUSES.has(d.status));
    } else if (this._tab === "history") {
      items = items.filter((d) => !ACTIVE_STATUSES.has(d.status));
    }
    if (this._statusFilter) {
      items = items.filter((d) => d.status === this._statusFilter);
    }
    return items;
  }

  #selected(): DeploymentDto | undefined {
    return this._items.find((d) => d.id === this._selectedId);
  }

  #needsRecovery(d: DeploymentDto): boolean {
    return ["Failed", "PartiallyApplied", "Cancelled", "RecoveryRequired"].includes(d.status);
  }

  #canRequestCancel(d: DeploymentDto): boolean {
    return ACTIVE_STATUSES.has(d.status) && !d.cancellationRequested && d.status !== "Cancelling";
  }

  async #cancelSelected(): Promise<void> {
    const d = this.#selected();
    if (!d || !this.#canRequestCancel(d)) {
      return;
    }
    const ok = window.confirm(
      "Request cancellation of remaining steps? Already applied mutations are not rolled back. Use Recovery for supported restore.",
    );
    if (!ok) {
      return;
    }
    this._cancelBusy = true;
    this._actionError = "";
    try {
      const updated = await this.#withAuth((getConfig) => cancelDeployment(getConfig, d.id));
      this._items = this._items.map((x) => (x.id === updated.id ? updated : x));
      this.#syncPolling();
    } catch (error) {
      this._actionError = (error as Error).message || "Cancel failed";
    } finally {
      this._cancelBusy = false;
    }
  }

  override render() {
    const items = this.#filtered();
    const selected = this.#selected();
    const statuses = [...new Set(this._items.map((d) => d.status))].sort();

    return html`
      <section class="em-shell">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_deploymentsTitle")}
          subtitle=${this.localize.term("environmentManager_deploymentsSubtitle")}
        >
          <div slot="actions">
            ${this._polling
              ? html`<span class="live" role="status">${this.localize.term("environmentManager_deploymentsPolling")}</span>`
              : nothing}
            <uui-button
              look="secondary"
              label=${this.localize.term("environmentManager_deploymentsRefresh")}
              @click=${() => this.#load()}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        <div class="toolbar">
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
          <label class="filter">
            <span class="em-meta">${this.localize.term("environmentManager_deploymentsStatus")}</span>
            <select .value=${this._statusFilter} @change=${(e: Event) => (this._statusFilter = (e.target as HTMLSelectElement).value)}>
              <option value="">All statuses</option>
              ${statuses.map((s) => html`<option value=${s}>${s}</option>`)}
            </select>
          </label>
        </div>

        ${this._actionError ? html`<p class="em-error" role="alert">${this._actionError}</p>` : nothing}

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_deploymentsLoading")}</p>`
          : this._error
            ? html`<p class="em-error">${this.localize.term("environmentManager_deploymentsError")}</p>`
            : items.length === 0
              ? html`
                  <umbfy-em-empty-state
                    heading=${this.localize.term("environmentManager_deploymentsEmpty")}
                    detail="Create and approve a plan from Compare, then execute."
                  >
                    <uui-button
                      slot="actions"
                      look="primary"
                      href=${`${UMBFY_EM_SECTION_PATH}/view/compare`}
                      label=${this.localize.term("environmentManager_overviewGoCompare")}
                    ></uui-button>
                  </umbfy-em-empty-state>
                `
              : html`
                  <div class="layout">
                    <ul class="list">
                      ${repeat(
                        items,
                        (d) => d.id,
                        (d) => html`
                          <li>
                            <button
                              type="button"
                              class="row ${this._selectedId === d.id ? "selected" : ""}"
                              @click=${() => (this._selectedId = d.id)}
                            >
                              <div class="row-head">
                                <umbfy-em-status-badge status=${d.status}></umbfy-em-status-badge>
                                <span class="id">${d.id.slice(0, 8)}</span>
                              </div>
                              <span class="em-meta"
                                >${this.#envName(d.sourceEnvironmentId)} → ${this.#envName(d.targetEnvironmentId)}</span
                              >
                              <span class="em-meta"
                                >${d.succeededSteps}/${d.totalSteps} steps · ${d.startedUtc}</span
                              >
                            </button>
                          </li>
                        `,
                      )}
                    </ul>

                    <div class="detail">
                      ${selected
                        ? html`
                            <umbfy-em-transfer-progress
                              .deployment=${selected}
                              source-name=${this.#envName(selected.sourceEnvironmentId)}
                              target-name=${this.#envName(selected.targetEnvironmentId)}
                            ></umbfy-em-transfer-progress>
                            <div class="detail-actions">
                              ${this.#canRequestCancel(selected)
                                ? html`
                                    <uui-button
                                      look="secondary"
                                      color="danger"
                                      ?disabled=${this._cancelBusy}
                                      label=${this._cancelBusy ? "Requesting…" : "Request cancel remaining"}
                                      @click=${() => this.#cancelSelected()}
                                    ></uui-button>
                                  `
                                : nothing}
                              ${selected.cancellationRequested
                                ? html`<span class="em-warn">Cancellation requested — remaining steps will stop; applied steps stay.</span>`
                                : nothing}
                              <uui-button
                                look="secondary"
                                href=${`${UMBFY_EM_SECTION_PATH}/view/verification`}
                                label=${this.localize.term("environmentManager_navVerification")}
                              ></uui-button>
                              ${this.#needsRecovery(selected)
                                ? html`
                                    <uui-button
                                      look="primary"
                                      href=${`${UMBFY_EM_SECTION_PATH}/view/recovery`}
                                      label=${this.localize.term("environmentManager_deploymentsRecover")}
                                    ></uui-button>
                                  `
                                : nothing}
                            </div>
                          `
                        : html`<p class="em-muted">Select a deployment to inspect live progress and steps.</p>`}
                    </div>
                  </div>
                `}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .toolbar {
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        align-items: center;
      }

      .tabs {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .filter {
        display: grid;
        gap: 0.25rem;
      }

      .filter select {
        min-width: 10rem;
        padding: 0.35rem 0.5rem;
        border-radius: var(--uui-border-radius);
        border: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface, transparent);
        color: var(--uui-color-text);
      }

      .live {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-current, #1565c0);
      }

      .layout {
        display: grid;
        grid-template-columns: minmax(14rem, 22rem) 1fr;
        gap: var(--uui-size-space-4);
        align-items: start;
      }

      .list {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
        max-height: 70vh;
        overflow: auto;
      }

      .row {
        width: 100%;
        text-align: left;
        display: grid;
        gap: 0.25rem;
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface, transparent);
        color: inherit;
        cursor: pointer;
      }

      .row:hover,
      .row:focus-visible {
        border-color: var(--uui-color-border-emphasis);
        outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
        outline-offset: 1px;
      }

      .row.selected {
        border-color: var(--uui-color-current, #1565c0);
      }

      .row-head {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      .id {
        font-family: var(--uui-font-family-monospace, monospace);
        font-size: var(--uui-type-small-size);
      }

      .detail {
        display: grid;
        gap: var(--uui-size-space-3);
        min-width: 0;
      }

      .detail-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      @media (max-width: 1023px) {
        .layout {
          grid-template-columns: 1fr;
        }

        .list {
          max-height: none;
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerDeploymentsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-deployments": UmbfyEnvironmentManagerDeploymentsElement;
  }
}
