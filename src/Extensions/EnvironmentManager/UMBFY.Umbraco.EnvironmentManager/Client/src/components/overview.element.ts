import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  buildDefaultTopologySlots,
  computeSystemReadiness,
  fetchDashboard,
  sortTopology,
  type DashboardEnvironmentItemDto,
  type DashboardSummaryDto,
  type TopologySlot,
} from "../api/dashboard.api.js";
import { ensureLocalEnvironment } from "../api/environments.api.js";
import { getDeployment, listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import { UMBFY_EM_PACKAGE_VERSION, UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import {
  formatLocalTimestamp,
  formatRelativeTime,
  humanizeActivityKind,
  humanizeClusterReadiness,
  humanizeConnectionStatus,
} from "../ui/status-copy.js";
import "../ui/page-header.element.js";
import "../ui/metric-card.element.js";
import "../ui/status-badge.element.js";
import "../ui/empty-state.element.js";
import "../ui/transfer-progress.element.js";

const POLL_MS = 4000;
const ADD_ENV_HREF = `${UMBFY_EM_SECTION_PATH}/view/environments`;

type OpenApiConfig = { base?: string; token: () => Promise<string | undefined> };

@customElement("umbfy-environment-manager-overview")
export class UmbfyEnvironmentManagerOverviewElement extends UmbLitElement {
  @state() private _data?: DashboardSummaryDto;
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _refreshedAt = "";
  @state() private _activeDeployment?: DeploymentDto;
  @state() private _ensuringLocal = false;
  @state() private _localEnsureError = "";

  #abort?: AbortController;
  #pollTimer?: ReturnType<typeof setInterval>;
  #getConfig?: () => Promise<OpenApiConfig>;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    this.#stopPoll();
    super.disconnectedCallback();
  }

  #stopPoll(): void {
    if (this.#pollTimer) {
      clearInterval(this.#pollTimer);
      this.#pollTimer = undefined;
    }
  }

  #startPoll(): void {
    this.#stopPoll();
    this.#pollTimer = setInterval(() => void this.#pollActiveTransfer(), POLL_MS);
  }

  async #authConfig(): Promise<() => Promise<OpenApiConfig>> {
    if (this.#getConfig) {
      return this.#getConfig;
    }
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }
    this.#getConfig = async () => auth.getOpenApiConfiguration();
    return this.#getConfig;
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    this._localEnsureError = "";
    try {
      const getConfig = await this.#authConfig();
      let data = await fetchDashboard(getConfig, this.#abort.signal);

      const hasLocal = data.environments.items.some(
        (i) => i.isLocalInstance || i.environmentType.toLowerCase() === "local",
      );
      if (!hasLocal) {
        this._ensuringLocal = true;
        try {
          await ensureLocalEnvironment(getConfig, this.#abort.signal);
          data = await fetchDashboard(getConfig, this.#abort.signal);
        } catch (ensureError) {
          if ((ensureError as Error).name !== "AbortError") {
            this._localEnsureError =
              "Local instance is not registered yet. Confirm registration to continue.";
          }
        } finally {
          this._ensuringLocal = false;
        }
      }

      this._data = data;
      this._refreshedAt = formatLocalTimestamp(new Date().toISOString());
      await this.#refreshActiveTransfer(getConfig, data, this.#abort.signal);
      this.#startPoll();
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._data = undefined;
      this._activeDeployment = undefined;
      this.#stopPoll();
    } finally {
      this._loading = false;
    }
  }

  async #refreshActiveTransfer(
    getConfig: () => Promise<OpenApiConfig>,
    data: DashboardSummaryDto,
    signal?: AbortSignal,
  ): Promise<void> {
    const activeSummary = data.deployments.recent.find((d) =>
      /pending|validating|running|cancelling/i.test(d.status),
    );
    if (!activeSummary && data.deployments.active <= 0) {
      this._activeDeployment = undefined;
      return;
    }

    try {
      if (activeSummary) {
        this._activeDeployment = await getDeployment(getConfig, activeSummary.id, signal);
        return;
      }
      const listed = await listDeployments(getConfig, { take: 5 }, signal);
      this._activeDeployment = listed.find((d) =>
        /pending|validating|running|cancelling/i.test(d.status),
      );
    } catch {
      // Keep prior durable state on transient poll failures.
    }
  }

  async #pollActiveTransfer(): Promise<void> {
    if (!this._data || !this.#getConfig) {
      return;
    }
    try {
      const fresh = await fetchDashboard(this.#getConfig);
      this._data = fresh;
      this._refreshedAt = formatLocalTimestamp(new Date().toISOString());
      await this.#refreshActiveTransfer(this.#getConfig, fresh);
      if (!this._activeDeployment && fresh.deployments.active <= 0) {
        // Idle — keep light polling for new transfers without hammering getDeployment.
      }
    } catch {
      // Ignore transient errors; next tick retries.
    }
  }

  async #registerLocal(): Promise<void> {
    this._ensuringLocal = true;
    this._localEnsureError = "";
    try {
      const getConfig = await this.#authConfig();
      await ensureLocalEnvironment(getConfig);
      await this.#load();
    } catch {
      this._localEnsureError = "Unable to register the local environment. Try again or use Setup.";
    } finally {
      this._ensuringLocal = false;
    }
  }

  #envName(id: string): string {
    return this._data?.environments.items.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #alerts(data: DashboardSummaryDto): Array<{ tone: string; text: string; href?: string }> {
    const alerts: Array<{ tone: string; text: string; href?: string }> = [];
    if (this._localEnsureError) {
      alerts.push({
        tone: "warning",
        text: this._localEnsureError,
        href: `${UMBFY_EM_SECTION_PATH}/view/setup`,
      });
    }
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
    const unauthorized = data.environments.items.filter((i) =>
      /unauthorized/i.test(i.connectionStatus),
    );
    for (const env of unauthorized.slice(0, 2)) {
      alerts.push({
        tone: "danger",
        text: `${env.name}: authentication failed — update credentials and re-test the connection.`,
        href: ADD_ENV_HREF,
      });
    }
    const unhealthy = data.environments.items.filter(
      (i) =>
        !/healthy|unauthorized/i.test(i.connectionStatus) &&
        /unhealthy|unreachable|unavailable|degraded/i.test(i.connectionStatus),
    );
    if (unhealthy.length > 0) {
      alerts.push({
        tone: "warning",
        text: `${unhealthy.length} environment(s) need attention (${unhealthy.map((e) => e.name).join(", ")})`,
        href: ADD_ENV_HREF,
      });
    }
    return alerts;
  }

  #templateAccent(template: TopologySlot["template"]): string {
    switch (template) {
      case "Local":
        return "accent-local";
      case "Staging":
        return "accent-staging";
      case "Production":
        return "accent-production";
      default:
        return "";
    }
  }

  #typeLabel(type: string): string {
    switch (type.toLowerCase()) {
      case "local":
        return "Development";
      case "staging":
        return "Pre-production";
      case "production":
        return "Live";
      default:
        return type;
    }
  }

  #renderTopologyCard(slot: TopologySlot) {
    if (slot.kind === "template") {
      return html`
        <article class="topo-card template ${this.#templateAccent(slot.template)}" data-testid=${`topo-${slot.template.toLowerCase()}`}>
          <div class="topo-top">
            <strong>${slot.label}</strong>
            <umbfy-em-status-badge
              status="NotConfigured"
              label=${this.localize.term("environmentManager_overviewTemplateNotConfigured")}
              tone="neutral"
            ></umbfy-em-status-badge>
          </div>
          <p class="em-meta">${slot.detail}</p>
          ${slot.template === "Local"
            ? html`
                <uui-button
                  look="primary"
                  compact
                  ?disabled=${this._ensuringLocal}
                  label=${this.localize.term("environmentManager_overviewRegisterLocal")}
                  @click=${() => this.#registerLocal()}
                ></uui-button>
              `
            : html`
                <uui-button
                  look="secondary"
                  compact
                  href=${ADD_ENV_HREF}
                  label=${this.localize.term("environmentManager_overviewConfigureRemote")}
                ></uui-button>
              `}
        </article>
      `;
    }

    const env = slot.environment;
    const statusLabel = humanizeConnectionStatus(env.connectionStatus);
    const umbraco = env.detectedUmbracoVersion ?? this._data?.umbracoVersion ?? "—";
    const pkg = env.detectedPackageVersion ?? this._data?.packageVersion ?? UMBFY_EM_PACKAGE_VERSION;
    return html`
      <article class="topo-card configured ${this.#templateAccent(slot.template)}" data-testid=${`topo-${slot.template.toLowerCase()}`}>
        <div class="topo-top">
          <div>
            <strong>${env.name}</strong>
            ${env.isLocalInstance || slot.template === "Local"
              ? html`<span class="chip">${this.localize.term("environmentManager_overviewThisInstance")}</span>`
              : nothing}
          </div>
          <umbfy-em-status-badge status=${env.connectionStatus} label=${statusLabel}></umbfy-em-status-badge>
        </div>
        <div class="topo-meta">
          <span class="chip subtle"
            >${env.isLocalInstance
              ? this.localize.term("environmentManager_overviewAutoDetected")
              : this.localize.term("environmentManager_overviewConfigured")}</span
          >
          <span class="chip subtle">${this.#typeLabel(env.environmentType)}</span>
        </div>
        <p class="em-meta">Umbraco ${umbraco}</p>
        <p class="em-meta">Environment Manager ${pkg}</p>
      </article>
    `;
  }

  #renderMetrics(data: DashboardSummaryDto) {
    const unhealthy = Math.max(0, data.environments.total - data.environments.healthy);
    const nodes = data.cluster;
    const nodeValue = nodes ? `${nodes.healthyNodes} / ${nodes.nodeCount}` : "—";
    const nodeMeta = !nodes
      ? "Unavailable"
      : nodes.unhealthyNodes > 0 || nodes.nodeCount === 0
        ? this.localize.term("environmentManager_overviewMetricPartialNodes")
        : this.localize.term("environmentManager_overviewMetricAllHealthy");
    const failed =
      data.deployments.failed + data.deployments.partiallyApplied + data.deployments.recoveryRequired;
    const verified = data.verifiedDeploymentsLast7Days ?? 0;

    return html`
      <div class="environment-manager-metrics" data-testid="overview-metrics">
        <umbfy-em-metric-card
          icon="icon-globe"
          label=${this.localize.term("environmentManager_overviewEnvSummary")}
          value=${String(data.environments.total)}
          meta=${`${data.environments.healthy} ${this.localize.term("environmentManager_overviewMetricHealthy")}, ${unhealthy} ${this.localize.term("environmentManager_overviewMetricUnhealthy")}`}
          href=${ADD_ENV_HREF}
          ?warn=${unhealthy > 0}
        ></umbfy-em-metric-card>
        <umbfy-em-metric-card
          icon="icon-truck"
          label=${this.localize.term("environmentManager_overviewMetricTransfers")}
          value=${String(data.deployments.active)}
          meta=${`${data.deployments.active} ${this.localize.term("environmentManager_overviewMetricInProgress")}`}
          href=${`${UMBFY_EM_SECTION_PATH}/view/deployments`}
        ></umbfy-em-metric-card>
        <umbfy-em-metric-card
          icon="icon-user"
          label=${this.localize.term("environmentManager_overviewApprovals")}
          value=${String(data.approvals.pending)}
          meta=${`${data.approvals.pending} ${this.localize.term("environmentManager_overviewMetricAwaiting")}`}
          href=${`${UMBFY_EM_SECTION_PATH}/view/compare`}
          ?warn=${data.approvals.highRisk > 0}
        ></umbfy-em-metric-card>
        <umbfy-em-metric-card
          icon="icon-alert"
          label=${this.localize.term("environmentManager_overviewMetricFailures")}
          value=${String(failed)}
          meta=${failed === 0
            ? this.localize.term("environmentManager_overviewMetricNoFailures")
            : `${data.deployments.failed} failed · ${data.deployments.recoveryRequired} recovery`}
          href=${`${UMBFY_EM_SECTION_PATH}/view/deployments`}
          ?warn=${failed > 0}
        ></umbfy-em-metric-card>
        <umbfy-em-metric-card
          icon="icon-check"
          label=${this.localize.term("environmentManager_overviewMetricVerified")}
          value=${String(verified)}
          meta=${this.localize.term("environmentManager_overviewMetricLast7Days")}
          href=${`${UMBFY_EM_SECTION_PATH}/view/verification`}
        ></umbfy-em-metric-card>
        <umbfy-em-metric-card
          icon="icon-server"
          label=${this.localize.term("environmentManager_overviewMetricNodes")}
          value=${nodeValue}
          meta=${nodeMeta}
          href=${`${UMBFY_EM_SECTION_PATH}/view/settings`}
          ?warn=${!!nodes && (nodes.unhealthyNodes > 0 || /blocked/i.test(nodes.promotionReadiness))}
        ></umbfy-em-metric-card>
      </div>
    `;
  }

  #renderEnvTable(items: DashboardEnvironmentItemDto[]) {
    const ordered = sortTopology(items);
    if (ordered.length === 0) {
      return html`
        <umbfy-em-empty-state
          heading=${this.localize.term("environmentManager_overviewEmptyTopology")}
          detail=${this.localize.term("environmentManager_environmentsEmptyDetail")}
        >
          <uui-button
            slot="actions"
            look="primary"
            href=${ADD_ENV_HREF}
            label=${this.localize.term("environmentManager_overviewAddEnvironment")}
          ></uui-button>
        </umbfy-em-empty-state>
      `;
    }

    return html`
      <div class="env-table-wrap">
        <table class="env-table" data-testid="overview-env-table">
          <thead>
            <tr>
              <th scope="col">Environment</th>
              <th scope="col">Type</th>
              <th scope="col">Status</th>
              <th scope="col">Umbraco</th>
              <th scope="col">Last checked</th>
              <th scope="col"><span class="sr-only">Actions</span></th>
            </tr>
          </thead>
          <tbody>
            ${repeat(
              ordered,
              (item) => item.id,
              (item) => html`
                <tr>
                  <td>
                    <strong>${item.name}</strong>
                    ${item.isLocalInstance
                      ? html`<span class="chip subtle">${this.localize.term("environmentManager_overviewThisInstance")}</span>`
                      : nothing}
                  </td>
                  <td>${item.environmentType}</td>
                  <td>
                    <umbfy-em-status-badge
                      status=${item.connectionStatus}
                      label=${humanizeConnectionStatus(item.connectionStatus)}
                    ></umbfy-em-status-badge>
                  </td>
                  <td>${item.detectedUmbracoVersion ?? this._data?.umbracoVersion ?? "—"}</td>
                  <td class="em-meta">
                    ${item.lastCheckedUtc ? formatRelativeTime(item.lastCheckedUtc) : "—"}
                  </td>
                  <td>
                    <uui-button
                      look="secondary"
                      compact
                      href=${ADD_ENV_HREF}
                      label="View"
                    ></uui-button>
                  </td>
                </tr>
              `,
            )}
          </tbody>
        </table>
        <ul class="env-cards" data-testid="overview-env-cards">
          ${repeat(
            ordered,
            (item) => `card-${item.id}`,
            (item) => html`
              <li class="env-card">
                <div class="topo-top">
                  <strong>${item.name}</strong>
                  <umbfy-em-status-badge
                    status=${item.connectionStatus}
                    label=${humanizeConnectionStatus(item.connectionStatus)}
                  ></umbfy-em-status-badge>
                </div>
                <p class="em-meta">${item.environmentType} · Umbraco ${item.detectedUmbracoVersion ?? "—"}</p>
                <p class="em-meta">
                  Last checked ${item.lastCheckedUtc ? formatRelativeTime(item.lastCheckedUtc) : "—"}
                </p>
                <uui-button look="secondary" compact href=${ADD_ENV_HREF} label="View"></uui-button>
              </li>
            `,
          )}
        </ul>
      </div>
    `;
  }

  override render() {
    const data = this._data;
    const readiness = data ? computeSystemReadiness(data) : null;
    const slots = data ? buildDefaultTopologySlots(data.environments.items) : [];
    const extras = data
      ? sortTopology(data.environments.items).filter(
          (i) =>
            !["local", "staging", "production"].includes(i.environmentType.toLowerCase()) &&
            !i.isLocalInstance,
        )
      : [];
    const alerts = data ? this.#alerts(data) : [];
    const packageVersion = data?.packageVersion || UMBFY_EM_PACKAGE_VERSION;

    return html`
      <section class="environment-manager-page" data-testid="em-dashboard">
        <umbfy-em-page-header
          show-brand
          package-version=${packageVersion}
          heading=${this.localize.term("environmentManager_overviewTitle")}
          subtitle=${this.localize.term("environmentManager_overviewSubtitle")}
          refreshed-at=${this._refreshedAt}
        >
          <div slot="actions">
            ${readiness
              ? html`<umbfy-em-status-badge
                  status=${readiness.label}
                  label=${readiness.label}
                  tone=${readiness.tone === "success"
                    ? "success"
                    : readiness.tone === "danger"
                      ? "danger"
                      : readiness.tone === "warning"
                        ? "warning"
                        : "neutral"}
                ></umbfy-em-status-badge>`
              : nothing}
            <uui-button
              look="secondary"
              label=${this.localize.term("environmentManager_deploymentsRefresh")}
              @click=${() => this.#load()}
            ></uui-button>
            <uui-button
              look="primary"
              href=${ADD_ENV_HREF}
              label=${`+ ${this.localize.term("environmentManager_overviewAddEnvironment")}`}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._loading
          ? html`<p class="em-muted" role="status">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="em-error" role="alert">${this.localize.term("environmentManager_overviewError")}</p>`
            : data
              ? html`
                  <div class="environment-manager-dashboard">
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

                    ${this.#renderMetrics(data)}

                    <div class="mid-grid">
                      <section class="em-panel topology-panel" aria-labelledby="topo-heading">
                        <div class="em-panel-head">
                          <h2 id="topo-heading">${this.localize.term("environmentManager_overviewTopologyTitle")}</h2>
                          <uui-button
                            look="secondary"
                            compact
                            href=${ADD_ENV_HREF}
                            label=${`+ ${this.localize.term("environmentManager_overviewAddEnvironment")}`}
                          ></uui-button>
                        </div>
                        <ol class="topology" data-testid="overview-topology">
                          ${repeat(
                            slots,
                            (s) => s.template,
                            (slot, index) => html`
                              <li>
                                ${this.#renderTopologyCard(slot)}
                                ${index < slots.length - 1
                                  ? html`<div class="arrow" aria-hidden="true">→</div>`
                                  : nothing}
                              </li>
                            `,
                          )}
                        </ol>
                        ${extras.length
                          ? html`
                              <div class="extra-envs" data-testid="overview-extra-envs">
                                <h3>Additional environments</h3>
                                <ul>
                                  ${repeat(
                                    extras,
                                    (e) => e.id,
                                    (e) => html`
                                      <li>
                                        <strong>${e.name}</strong>
                                        <span class="em-meta">${e.environmentType}</span>
                                        <umbfy-em-status-badge
                                          status=${e.connectionStatus}
                                          label=${humanizeConnectionStatus(e.connectionStatus)}
                                        ></umbfy-em-status-badge>
                                      </li>
                                    `,
                                  )}
                                </ul>
                              </div>
                            `
                          : nothing}
                      </section>

                      <section class="em-panel transfer-panel" aria-labelledby="transfer-heading">
                        <div class="em-panel-head">
                          <h2 id="transfer-heading">${this.localize.term("environmentManager_overviewActiveTransfer")}</h2>
                          <uui-button
                            look="secondary"
                            compact
                            href=${`${UMBFY_EM_SECTION_PATH}/view/deployments`}
                            label=${this.localize.term("environmentManager_overviewViewDetails")}
                          ></uui-button>
                        </div>
                        ${this._activeDeployment
                          ? html`
                              <umbfy-em-transfer-progress
                                .deployment=${this._activeDeployment}
                                source-name=${this.#envName(this._activeDeployment.sourceEnvironmentId)}
                                target-name=${this.#envName(this._activeDeployment.targetEnvironmentId)}
                              ></umbfy-em-transfer-progress>
                            `
                          : html`<p class="em-muted">${this.localize.term("environmentManager_overviewNoActiveTransfer")}</p>`}
                      </section>
                    </div>

                    <div class="lower-grid">
                      <section class="em-panel" aria-labelledby="env-table-heading">
                        <div class="em-panel-head">
                          <h2 id="env-table-heading">${this.localize.term("environmentManager_overviewEnvTable")}</h2>
                          <uui-button
                            look="secondary"
                            compact
                            href=${ADD_ENV_HREF}
                            label=${`+ ${this.localize.term("environmentManager_overviewAddEnvironment")}`}
                          ></uui-button>
                        </div>
                        ${this.#renderEnvTable(data.environments.items)}
                      </section>

                      <section class="em-panel" aria-labelledby="activity-heading">
                        <div class="em-panel-head">
                          <h2 id="activity-heading">${this.localize.term("environmentManager_overviewActivity")}</h2>
                          <uui-button
                            look="secondary"
                            compact
                            href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}
                            label=${this.localize.term("environmentManager_overviewViewAll")}
                          ></uui-button>
                        </div>
                        ${data.recentActivity.length === 0
                          ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewActivityEmpty")}</p>`
                          : html`
                              <ul class="activity" data-testid="overview-activity">
                                ${repeat(
                                  data.recentActivity.slice(0, 8),
                                  (a, i) => `${a.occurredUtc}-${i}`,
                                  (a) => html`
                                    <li>
                                      <span class="activity-kind">${humanizeActivityKind(a.kind)}</span>
                                      <span>${a.summary}</span>
                                      <span class="em-meta">
                                        ${formatRelativeTime(a.occurredUtc)}
                                        ${a.environmentId ? ` · ${this.#envName(a.environmentId)}` : ""}
                                      </span>
                                    </li>
                                  `,
                                )}
                              </ul>
                            `}
                      </section>

                      <div class="side-stack">
                        <section class="em-panel" aria-labelledby="health-heading">
                          <h2 id="health-heading">${this.localize.term("environmentManager_overviewHealth")}</h2>
                          ${data.environments.items.length === 0
                            ? html`<p class="em-muted">No environments to report.</p>`
                            : html`
                                <ul class="health-list" data-testid="overview-health">
                                  ${repeat(
                                    sortTopology(data.environments.items),
                                    (e) => `h-${e.id}`,
                                    (e) => html`
                                      <li>
                                        <div class="topo-top">
                                          <strong>${e.name}</strong>
                                          <umbfy-em-status-badge
                                            status=${e.connectionStatus}
                                            label=${humanizeConnectionStatus(e.connectionStatus)}
                                          ></umbfy-em-status-badge>
                                        </div>
                                        <p class="em-meta">
                                          ${e.lastCheckedUtc
                                            ? `Last check ${formatRelativeTime(e.lastCheckedUtc)}`
                                            : "Not checked yet"}
                                          ${e.detectedUmbracoVersion
                                            ? ` · Umbraco ${e.detectedUmbracoVersion}`
                                            : ""}
                                        </p>
                                      </li>
                                    `,
                                  )}
                                </ul>
                              `}
                        </section>

                        <section class="em-panel" data-testid="cluster-summary" aria-labelledby="cluster-heading">
                          <h2 id="cluster-heading">${this.localize.term("environmentManager_overviewCluster")}</h2>
                          ${data.cluster
                            ? html`
                                <div class="cluster-head">
                                  <umbfy-em-status-badge
                                    status=${data.cluster.promotionReadiness}
                                    label=${humanizeClusterReadiness(data.cluster.promotionReadiness)}
                                  ></umbfy-em-status-badge>
                                  <span class="em-meta"
                                    >${data.cluster.healthyNodes} / ${data.cluster.nodeCount} nodes ·
                                    ${data.cluster.convergence}</span
                                  >
                                </div>
                                <p class="em-meta">
                                  ${data.cluster.logicalEnvironmentIdentity} · ${data.cluster.clusterMode} ·
                                  ${data.cluster.hostingProvider}
                                </p>
                                ${data.cluster.nodes.length
                                  ? html`
                                      <ul class="nodes">
                                        ${repeat(
                                          data.cluster.nodes,
                                          (n) => n.nodeIdentity,
                                          (n) => html`
                                            <li>
                                              <strong title=${n.nodeIdentity}>${n.nodeIdentity.slice(0, 12)}</strong>
                                              <span class="em-meta">${n.role}</span>
                                              <umbfy-em-status-badge
                                                status=${n.healthStatus}
                                                label=${humanizeConnectionStatus(n.healthStatus)}
                                              ></umbfy-em-status-badge>
                                              <span class="em-meta">${n.umbracoVersion ?? n.packageVersion ?? "—"}</span>
                                              ${/stale|inactive|offline/i.test(n.observationKind)
                                                ? html`<span class="em-meta warn-text">Stale observation</span>`
                                                : nothing}
                                            </li>
                                          `,
                                        )}
                                      </ul>
                                    `
                                  : html`<p class="em-muted">No cluster nodes observed yet.</p>`}
                              `
                            : html`<p class="em-muted">Cluster topology unavailable.</p>`}
                        </section>
                      </div>
                    </div>
                  </div>
                `
              : nothing}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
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
        border-left-color: var(--uui-color-current, #3544b1);
      }

      .mid-grid {
        display: grid;
        gap: 20px;
        min-width: 0;
      }

      .lower-grid {
        display: grid;
        gap: 20px;
        min-width: 0;
      }

      .side-stack {
        display: grid;
        gap: 20px;
        min-width: 0;
      }

      .topology {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
        overflow-x: auto;
      }

      .topology > li {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        min-width: 0;
      }

      .topo-card {
        display: grid;
        gap: 0.4rem;
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: calc(var(--uui-border-radius) + 2px);
        background: var(--uui-color-surface, transparent);
        border-top-width: 3px;
        min-width: min(100%, 14rem);
        flex: 1;
      }

      .topo-card.accent-local {
        border-top-color: var(--uui-color-positive, #2e7d32);
      }

      .topo-card.accent-staging {
        border-top-color: var(--uui-color-current, #1565c0);
      }

      .topo-card.accent-production {
        border-top-color: #6b4fbb;
      }

      .topo-card.template {
        border-style: dashed;
      }

      .topo-top {
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
        gap: var(--uui-size-space-2);
        flex-wrap: wrap;
      }

      .topo-meta {
        display: flex;
        flex-wrap: wrap;
        gap: 0.35rem;
      }

      .chip {
        display: inline-flex;
        align-items: center;
        margin-left: 0.35rem;
        padding: 0.1rem 0.45rem;
        border-radius: var(--uui-border-radius);
        font-size: var(--uui-type-small-size);
        background: color-mix(in srgb, var(--uui-color-current, #3544b1) 12%, transparent);
      }

      .chip.subtle {
        margin-left: 0;
        background: var(--uui-color-surface-alt, transparent);
        border: 1px solid var(--uui-color-border);
        color: var(--uui-color-text-alt);
      }

      .arrow {
        text-align: center;
        color: var(--uui-color-text-alt);
        font-weight: 700;
        transform: rotate(90deg);
      }

      .extra-envs h3 {
        margin: 0 0 var(--uui-size-space-2);
        font-size: var(--uui-type-small-size);
        text-transform: uppercase;
        letter-spacing: 0.04em;
        color: var(--uui-color-text-alt);
      }

      .extra-envs ul,
      .health-list,
      .nodes,
      .activity {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-3);
      }

      .extra-envs li,
      .health-list li,
      .nodes li {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
        border-bottom: 1px solid var(--uui-color-border);
        padding-bottom: var(--uui-size-space-2);
      }

      .health-list li {
        display: grid;
        gap: 0.2rem;
      }

      .cluster-head {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
      }

      .warn-text {
        color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      }

      .activity li {
        display: grid;
        gap: 0.15rem;
        border-bottom: 1px solid var(--uui-color-border);
        padding-bottom: var(--uui-size-space-3);
      }

      .activity-kind {
        font-weight: 650;
        font-size: var(--uui-type-small-size);
      }

      .env-table-wrap {
        min-width: 0;
        overflow-x: auto;
      }

      .env-table {
        width: 100%;
        border-collapse: collapse;
        font-size: var(--uui-type-small-size);
      }

      .env-table th,
      .env-table td {
        text-align: left;
        padding: 0.65rem 0.5rem;
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: middle;
      }

      .env-table th {
        color: var(--uui-color-text-alt);
        font-weight: 600;
      }

      .env-cards {
        list-style: none;
        margin: 0;
        padding: 0;
        display: none;
        gap: var(--uui-size-space-3);
      }

      .env-card {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-3);
        display: grid;
        gap: 0.35rem;
      }

      .sr-only {
        position: absolute;
        width: 1px;
        height: 1px;
        padding: 0;
        margin: -1px;
        overflow: hidden;
        clip: rect(0, 0, 0, 0);
        border: 0;
      }

      .transfer-panel umbfy-em-transfer-progress {
        --em-transfer-nested: 1;
      }

      @media (max-width: 767px) {
        .env-table {
          display: none;
        }

        .env-cards {
          display: grid;
        }
      }

      @media (min-width: 768px) {
        .topology {
          flex-direction: row;
          flex-wrap: nowrap;
          align-items: stretch;
        }

        .topology > li {
          flex-direction: row;
          align-items: center;
          flex: 1 1 0;
        }

        .arrow {
          transform: none;
          padding: 0 0.25rem;
        }
      }

      @media (min-width: 1024px) {
        .mid-grid {
          grid-template-columns: minmax(0, 1.6fr) minmax(280px, 1fr);
          align-items: start;
        }

        .lower-grid {
          grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr) minmax(240px, 0.9fr);
          align-items: start;
        }
      }

      @media (min-width: 1440px) {
        .mid-grid {
          grid-template-columns: minmax(0, 1.75fr) minmax(320px, 1fr);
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
