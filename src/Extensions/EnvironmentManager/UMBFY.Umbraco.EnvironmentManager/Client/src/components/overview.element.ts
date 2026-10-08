import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { describeConnectionStatus } from "../api/environments.api.js";
import { fetchDashboard, sortTopology, type DashboardSummaryDto } from "../api/dashboard.api.js";

@customElement("umbfy-environment-manager-overview")
export class UmbfyEnvironmentManagerOverviewElement extends UmbLitElement {
  @state() private _data?: DashboardSummaryDto;
  @state() private _loading = true;
  @state() private _error = false;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      if (!auth) {
        throw new Error("Missing auth context");
      }
      const getConfig = async () => auth.getOpenApiConfiguration();
      this._data = await fetchDashboard(getConfig, this.#abort.signal);
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._data = undefined;
    } finally {
      this._loading = false;
    }
  }

  #envName(id: string): string {
    const item = this._data?.environments.items.find((e) => e.id === id);
    return item?.name ?? id.slice(0, 8);
  }

  override render() {
    const data = this._data;
    const topology = data ? sortTopology(data.environments.items) : [];

    return html`
      <section class="shell">
        <header>
          <h1>${this.localize.term("environmentManager_overviewTitle")}</h1>
          <p>${this.localize.term("environmentManager_overviewSubtitle")}</p>
        </header>

        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="error">${this.localize.term("environmentManager_overviewError")}</p>`
            : data
              ? html`
                  ${data.setupIncomplete
                    ? html`
                        <div class="cta-banner" data-testid="setup-incomplete">
                          <div>
                            <strong>${this.localize.term("environmentManager_overviewSetupHint")}</strong>
                          </div>
                          <uui-button
                            look="primary"
                            href="section/environment-manager/view/setup"
                            label=${this.localize.term("environmentManager_overviewSetupCta")}
                          ></uui-button>
                        </div>
                      `
                    : nothing}

                  <div class="summary-row">
                    <div class="stat">
                      <span class="stat-label">${this.localize.term("environmentManager_overviewEnvSummary")}</span>
                      <span class="stat-value">${data.environments.total}</span>
                      <span class="stat-meta"
                        >${this.localize.term("environmentManager_overviewEnvConnected")}: ${data.environments.connected}
                        · ${this.localize.term("environmentManager_overviewEnvHealthy")}: ${data.environments.healthy}</span
                      >
                    </div>
                    <div class="stat">
                      <span class="stat-label">${this.localize.term("environmentManager_overviewDeployments")}</span>
                      <span class="stat-value">${data.deployments.active}</span>
                      <span class="stat-meta"
                        >${this.localize.term("environmentManager_overviewDeploySucceeded")}: ${data.deployments.succeeded}
                        · ${this.localize.term("environmentManager_overviewDeployFailed")}: ${data.deployments.failed}
                        · ${this.localize.term("environmentManager_overviewDeployPartial")}:
                        ${data.deployments.partiallyApplied}</span
                      >
                      ${data.deployments.recoveryRequired || data.deployments.verificationMismatch
                        ? html`<span class="stat-meta warn"
                            >${this.localize.term("environmentManager_overviewDeployRecovery")}:
                            ${data.deployments.recoveryRequired}
                            · ${this.localize.term("environmentManager_overviewDeployMismatch")}:
                            ${data.deployments.verificationMismatch}</span
                          >`
                        : nothing}
                    </div>
                    <div class="stat">
                      <span class="stat-label">${this.localize.term("environmentManager_overviewApprovals")}</span>
                      <span class="stat-value">${data.approvals.pending}</span>
                      <span class="stat-meta"
                        >${this.localize.term("environmentManager_overviewApprovalsHighRisk")}: ${data.approvals.highRisk}
                        · ${this.localize.term("environmentManager_overviewApprovalsStale")}: ${data.approvals.stale}</span
                      >
                    </div>
                    <div class="stat">
                      <span class="stat-label">${this.localize.term("environmentManager_overviewDrift")}</span>
                      <span class="stat-value">${data.drift.environmentsWithActiveFindings}</span>
                      <span class="stat-meta">${this.localize.term("environmentManager_overviewDriftActive")}</span>
                    </div>
                  </div>

                  <section class="topology">
                    <h2>${this.localize.term("environmentManager_overviewTopology")}</h2>
                    ${topology.length === 0
                      ? html`<p class="muted">${this.localize.term("environmentManager_overviewEmptyTopology")}</p>`
                      : html`
                          <ol class="topology-strip">
                            ${repeat(
                              topology,
                              (item) => item.id,
                              (item) => html`
                                <li>
                                  <strong>${item.name}</strong>
                                  <span class="meta">${item.environmentType}</span>
                                  <span class="meta">${describeConnectionStatus(item.connectionStatus)}</span>
                                </li>
                              `,
                            )}
                          </ol>
                        `}
                  </section>

                  ${data.cluster
                    ? html`
                        <section class="cluster" data-testid="cluster-summary">
                          <h2>Cluster</h2>
                          <p class="muted">
                            ${data.cluster.logicalEnvironmentIdentity} · ${data.cluster.clusterMode} ·
                            ${data.cluster.hostingProvider} · readiness ${data.cluster.promotionReadiness}
                          </p>
                          <span class="stat-meta"
                            >Nodes ${data.cluster.nodeCount} · Healthy ${data.cluster.healthyNodes} · Unhealthy
                            ${data.cluster.unhealthyNodes} · Convergence ${data.cluster.convergence} · Topology
                            ${data.cluster.topologyConfidence}</span
                          >
                          ${data.cluster.activeCoordinatorNodeIdentity
                            ? html`<span class="stat-meta"
                                >Coordinator ${data.cluster.activeCoordinatorNodeIdentity}
                                ${data.cluster.activeFenceToken != null
                                  ? html` · fence ${data.cluster.activeFenceToken}`
                                  : nothing}</span
                              >`
                            : nothing}
                          ${data.cluster.warnings.length
                            ? html`<p class="warn">${data.cluster.warnings.join(" · ")}</p>`
                            : nothing}
                          ${data.cluster.nodes.length
                            ? html`
                                <ul>
                                  ${repeat(
                                    data.cluster.nodes,
                                    (n) => n.nodeIdentity,
                                    (n) => html`
                                      <li>
                                        <strong>${n.nodeIdentity.slice(0, 12)}</strong>
                                        <span class="meta">${n.role}</span>
                                        <span class="meta">${n.healthStatus}</span>
                                        <span class="meta">${n.packageVersion ?? "—"}</span>
                                      </li>
                                    `,
                                  )}
                                </ul>
                              `
                            : html`<p class="muted">No cluster nodes observed yet.</p>`}
                        </section>
                      `
                    : nothing}

                  <div class="cta-links">
                    <uui-button
                      look="secondary"
                      href="section/environment-manager/view/compare"
                      label=${this.localize.term("environmentManager_overviewGoCompare")}
                    ></uui-button>
                    <uui-button
                      look="secondary"
                      href="section/environment-manager/view/deployments"
                      label=${this.localize.term("environmentManager_overviewGoDeployments")}
                    ></uui-button>
                    <uui-button
                      look="secondary"
                      href="section/environment-manager/view/recovery"
                      label=${this.localize.term("environmentManager_overviewGoRecovery")}
                    ></uui-button>
                  </div>

                  <section class="activity">
                    <h2>${this.localize.term("environmentManager_overviewActivity")}</h2>
                    ${data.recentActivity.length === 0
                      ? html`<p class="muted">${this.localize.term("environmentManager_overviewActivityEmpty")}</p>`
                      : html`
                          <ul>
                            ${repeat(
                              data.recentActivity,
                              (a, i) => `${a.occurredUtc}-${i}`,
                              (a) => html`
                                <li>
                                  <strong>${a.kind}</strong>
                                  <span>${a.summary}</span>
                                  <span class="meta">${a.occurredUtc}</span>
                                  ${a.environmentId
                                    ? html`<span class="meta">${this.#envName(a.environmentId)}</span>`
                                    : nothing}
                                </li>
                              `,
                            )}
                          </ul>
                        `}
                  </section>
                `
              : nothing}
      </section>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
      color: var(--uui-color-text);
    }
    .shell {
      max-width: 60rem;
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
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .error {
      color: var(--uui-color-danger);
    }
    .cta-banner {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: var(--uui-size-space-4);
      border-left: 3px solid var(--uui-color-border-emphasis);
      padding-left: var(--uui-size-space-4);
    }
    .summary-row {
      display: grid;
      grid-template-columns: repeat(4, minmax(0, 1fr));
      gap: var(--uui-size-space-4);
    }
    @media (max-width: 900px) {
      .summary-row {
        grid-template-columns: 1fr 1fr;
      }
    }
    .stat {
      display: grid;
      gap: 0.2rem;
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-3);
    }
    .stat-label {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
    .stat-value {
      font-size: var(--uui-type-h3-size);
      font-weight: 600;
    }
    .stat-meta {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
    .stat-meta.warn {
      color: var(--uui-color-warning-standalone, var(--uui-color-text));
    }
    .topology-strip {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
    }
    .topology-strip li {
      display: grid;
      gap: 0.15rem;
      min-width: 8rem;
      border-left: 2px solid var(--uui-color-border);
      padding-left: var(--uui-size-space-3);
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .cta-links {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    .activity ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-3);
    }
    .activity li {
      display: grid;
      gap: 0.15rem;
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-3);
    }
  `;
}

export default UmbfyEnvironmentManagerOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-overview": UmbfyEnvironmentManagerOverviewElement;
  }
}
