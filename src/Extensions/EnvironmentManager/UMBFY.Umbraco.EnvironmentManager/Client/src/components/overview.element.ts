import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { describeConnectionStatus } from "../api/environments.api.js";
import { fetchDashboard, sortTopology, type DashboardSummaryDto } from "../api/dashboard.api.js";
import { UMBFY_EM_PACKAGE_VERSION, UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/metric-card.element.js";
import "../ui/status-badge.element.js";
import "../ui/empty-state.element.js";

@customElement("umbfy-environment-manager-overview")
export class UmbfyEnvironmentManagerOverviewElement extends UmbLitElement {
  @state() private _data?: DashboardSummaryDto;
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _refreshedAt = "";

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
      this._refreshedAt = new Date().toISOString();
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
    return this._data?.environments.items.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #alerts(data: DashboardSummaryDto): Array<{ tone: string; text: string; href?: string }> {
    const alerts: Array<{ tone: string; text: string; href?: string }> = [];
    if (data.setupIncomplete) {
      alerts.push({
        tone: "warning",
        text: this.localize.term("environmentManager_overviewSetupHint"),
        href: `${UMBFY_EM_SECTION_PATH}/view/setup`,
      });
    }
    if (data.approvals.pending > 0) {
      alerts.push({
        tone: "info",
        text: `${data.approvals.pending} pending approval(s)${data.approvals.highRisk ? ` · ${data.approvals.highRisk} high risk` : ""}`,
        href: `${UMBFY_EM_SECTION_PATH}/view/compare`,
      });
    }
    if (data.deployments.recoveryRequired > 0) {
      alerts.push({
        tone: "danger",
        text: `${data.deployments.recoveryRequired} deployment(s) require recovery`,
        href: `${UMBFY_EM_SECTION_PATH}/view/recovery`,
      });
    }
    if (data.deployments.verificationMismatch > 0) {
      alerts.push({
        tone: "warning",
        text: `${data.deployments.verificationMismatch} verification mismatch(es)`,
        href: `${UMBFY_EM_SECTION_PATH}/view/verification`,
      });
    }
    if (data.cluster?.warnings?.length) {
      for (const w of data.cluster.warnings.slice(0, 3)) {
        alerts.push({ tone: "warning", text: w });
      }
    }
    const unhealthy = data.environments.total - data.environments.healthy;
    if (unhealthy > 0) {
      alerts.push({
        tone: "warning",
        text: `${unhealthy} environment(s) not healthy`,
        href: `${UMBFY_EM_SECTION_PATH}/view/environments`,
      });
    }
    return alerts;
  }

  #readiness(data: DashboardSummaryDto): string {
    if (data.setupIncomplete) return "Setup incomplete";
    if (data.deployments.recoveryRequired > 0) return "Recovery required";
    if (data.cluster?.promotionReadiness) return data.cluster.promotionReadiness;
    if (data.environments.healthy === data.environments.total && data.environments.total > 0) {
      return "Operational";
    }
    if (data.environments.total === 0) return "No environments";
    return "Degraded";
  }

  override render() {
    const data = this._data;
    const topology = data ? sortTopology(data.environments.items) : [];
    const alerts = data ? this.#alerts(data) : [];

    return html`
      <section class="em-shell">
        <umbfy-em-page-header
          show-brand
          package-version=${UMBFY_EM_PACKAGE_VERSION}
          heading=${this.localize.term("environmentManager_overviewTitle")}
          subtitle=${this.localize.term("environmentManager_overviewSubtitle")}
          refreshed-at=${this._refreshedAt}
        >
          <div slot="actions">
            ${data
              ? html`<umbfy-em-status-badge status=${this.#readiness(data)}></umbfy-em-status-badge>`
              : nothing}
            <uui-button
              look="secondary"
              label=${this.localize.term("environmentManager_deploymentsRefresh")}
              @click=${() => this.#load()}
            ></uui-button>
            <uui-button
              look="primary"
              href=${`${UMBFY_EM_SECTION_PATH}/view/compare`}
              label=${this.localize.term("environmentManager_overviewGoCompare")}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._loading
          ? html`<p class="em-muted" role="status">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="em-error" role="alert">${this.localize.term("environmentManager_overviewError")}</p>`
            : data
              ? html`
                  ${alerts.length
                    ? html`
                        <section class="alerts" aria-label="Alerts">
                          ${repeat(
                            alerts,
                            (a, i) => `${a.text}-${i}`,
                            (a) => html`
                              <div class="alert tone-${a.tone}">
                                <span>${a.text}</span>
                                ${a.href
                                  ? html`<uui-button look="secondary" compact href=${a.href} label="Open"></uui-button>`
                                  : nothing}
                              </div>
                            `,
                          )}
                        </section>
                      `
                    : nothing}

                  <div class="em-grid-4" data-testid="overview-metrics">
                    <umbfy-em-metric-card
                      label=${this.localize.term("environmentManager_overviewEnvSummary")}
                      value=${String(data.environments.total)}
                      meta=${`${this.localize.term("environmentManager_overviewEnvHealthy")}: ${data.environments.healthy} · ${this.localize.term("environmentManager_overviewEnvConnected")}: ${data.environments.connected}`}
                    ></umbfy-em-metric-card>
                    <umbfy-em-metric-card
                      label=${this.localize.term("environmentManager_overviewDeployments")}
                      value=${String(data.deployments.active)}
                      meta=${`${this.localize.term("environmentManager_overviewDeploySucceeded")}: ${data.deployments.succeeded} · ${this.localize.term("environmentManager_overviewDeployFailed")}: ${data.deployments.failed}`}
                      ?warn=${data.deployments.failed > 0 || data.deployments.recoveryRequired > 0}
                    ></umbfy-em-metric-card>
                    <umbfy-em-metric-card
                      label=${this.localize.term("environmentManager_overviewApprovals")}
                      value=${String(data.approvals.pending)}
                      meta=${`${this.localize.term("environmentManager_overviewApprovalsHighRisk")}: ${data.approvals.highRisk} · ${this.localize.term("environmentManager_overviewApprovalsStale")}: ${data.approvals.stale}`}
                      ?warn=${data.approvals.highRisk > 0}
                    ></umbfy-em-metric-card>
                    <umbfy-em-metric-card
                      label=${this.localize.term("environmentManager_overviewDrift")}
                      value=${String(data.drift.environmentsWithActiveFindings)}
                      meta=${this.localize.term("environmentManager_overviewDriftActive")}
                      ?warn=${data.drift.environmentsWithActiveFindings > 0}
                    ></umbfy-em-metric-card>
                  </div>

                  <section class="panel">
                    <h2>${this.localize.term("environmentManager_overviewTopology")}</h2>
                    ${topology.length === 0
                      ? html`
                          <umbfy-em-empty-state
                            heading=${this.localize.term("environmentManager_overviewEmptyTopology")}
                            detail=${this.localize.term("environmentManager_environmentsEmptyDetail")}
                          >
                            <uui-button
                              slot="actions"
                              look="primary"
                              href=${`${UMBFY_EM_SECTION_PATH}/view/environments`}
                              label=${this.localize.term("environmentManager_addEnvironment")}
                            ></uui-button>
                          </umbfy-em-empty-state>
                        `
                      : html`
                          <ol class="topology">
                            ${repeat(
                              topology,
                              (item) => item.id,
                              (item, index) => html`
                                <li>
                                  <div class="topo-card">
                                    <strong>${item.name}</strong>
                                    <span class="em-meta">${item.environmentType}</span>
                                    <umbfy-em-status-badge
                                      status=${describeConnectionStatus(item.connectionStatus)}
                                    ></umbfy-em-status-badge>
                                  </div>
                                  ${index < topology.length - 1
                                    ? html`<div class="arrow" aria-hidden="true">↓</div>`
                                    : nothing}
                                </li>
                              `,
                            )}
                          </ol>
                        `}
                  </section>

                  ${data.cluster
                    ? html`
                        <section class="panel" data-testid="cluster-summary">
                          <h2>${this.localize.term("environmentManager_navCluster")}</h2>
                          <div class="cluster-head">
                            <umbfy-em-status-badge status=${data.cluster.promotionReadiness}></umbfy-em-status-badge>
                            <span class="em-meta"
                              >${data.cluster.logicalEnvironmentIdentity} · ${data.cluster.clusterMode} ·
                              ${data.cluster.hostingProvider}</span
                            >
                          </div>
                          <p class="em-meta">
                            Nodes ${data.cluster.nodeCount} · Healthy ${data.cluster.healthyNodes} · Unhealthy
                            ${data.cluster.unhealthyNodes} · Convergence ${data.cluster.convergence} · Topology
                            ${data.cluster.topologyConfidence}
                          </p>
                          ${data.cluster.nodes.length
                            ? html`
                                <ul class="nodes">
                                  ${repeat(
                                    data.cluster.nodes,
                                    (n) => n.nodeIdentity,
                                    (n) => html`
                                      <li>
                                        <strong>${n.nodeIdentity.slice(0, 16)}</strong>
                                        <span class="em-meta">${n.role}</span>
                                        <umbfy-em-status-badge status=${n.healthStatus}></umbfy-em-status-badge>
                                        <span class="em-meta">${n.packageVersion ?? "—"}</span>
                                      </li>
                                    `,
                                  )}
                                </ul>
                              `
                            : html`<p class="em-muted">No cluster nodes observed yet.</p>`}
                        </section>
                      `
                    : nothing}

                  <div class="quick-links">
                    <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/environments`} label=${this.localize.term("environmentManager_navEnvironments")}></uui-button>
                    <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/deployments`} label=${this.localize.term("environmentManager_overviewGoDeployments")}></uui-button>
                    <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/verification`} label=${this.localize.term("environmentManager_navVerification")}></uui-button>
                    <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/recovery`} label=${this.localize.term("environmentManager_overviewGoRecovery")}></uui-button>
                    <uui-button look="secondary" href=${`${UMBFY_EM_SECTION_PATH}/view/activity`} label=${this.localize.term("environmentManager_navActivity")}></uui-button>
                  </div>

                  <section class="panel">
                    <h2>${this.localize.term("environmentManager_overviewActivity")}</h2>
                    ${data.recentActivity.length === 0
                      ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewActivityEmpty")}</p>`
                      : html`
                          <ul class="activity">
                            ${repeat(
                              data.recentActivity,
                              (a, i) => `${a.occurredUtc}-${i}`,
                              (a) => html`
                                <li>
                                  <strong>${a.kind}</strong>
                                  <span>${a.summary}</span>
                                  <span class="em-meta">${a.occurredUtc}</span>
                                  ${a.environmentId
                                    ? html`<span class="em-meta">${this.#envName(a.environmentId)}</span>`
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

  static override styles = [
    emShellStyles,
    css`
      h2 {
        margin: 0 0 var(--uui-size-space-3);
        font-size: var(--uui-type-h5-size);
      }

      .panel {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-4);
        background: var(--uui-color-surface, transparent);
      }

      .alerts {
        display: grid;
        gap: var(--uui-size-space-2);
      }

      .alert {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border-radius: var(--uui-border-radius);
        border-left: 3px solid var(--uui-color-border-emphasis);
        background: var(--uui-color-surface-alt, transparent);
      }

      .alert.tone-danger {
        border-left-color: var(--uui-color-danger);
      }

      .alert.tone-warning {
        border-left-color: var(--uui-color-warning);
      }

      .alert.tone-info {
        border-left-color: var(--uui-color-current, #1565c0);
      }

      .topology {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        max-width: 28rem;
      }

      .topo-card {
        display: grid;
        gap: 0.35rem;
        padding: var(--uui-size-space-3);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }

      .arrow {
        text-align: center;
        color: var(--uui-color-text-alt);
      }

      .cluster-head {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
        margin-bottom: var(--uui-size-space-2);
      }

      .nodes {
        list-style: none;
        margin: var(--uui-size-space-3) 0 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
      }

      .nodes li {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
        border-bottom: 1px solid var(--uui-color-border);
        padding-bottom: var(--uui-size-space-2);
      }

      .quick-links {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .activity {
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

      @media (min-width: 1024px) {
        .topology {
          flex-direction: row;
          flex-wrap: wrap;
          align-items: stretch;
          max-width: none;
        }

        .topology li {
          display: flex;
          align-items: center;
          gap: var(--uui-size-space-2);
        }

        .arrow {
          transform: rotate(-90deg);
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerOverviewElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-overview": UmbfyEnvironmentManagerOverviewElement;
  }
}
