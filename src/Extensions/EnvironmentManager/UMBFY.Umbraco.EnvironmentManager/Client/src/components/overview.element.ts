import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import {
  computeSystemReadiness,
  fetchDashboard,
  sortTopology,
  type DashboardSummaryDto,
} from "../api/dashboard.api.js";
import { ensureLocalEnvironment } from "../api/environments.api.js";
import { getDeployment, listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import { UMBFY_EM_PACKAGE_VERSION, UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import {
  formatLocalTimestamp,
  formatRelativeTime,
  humanizeActivityKind,
  humanizeConnectionStatus,
} from "../ui/status-copy.js";
import { UMBFY_EM_ENVIRONMENT_FORM_MODAL } from "../modals/environment-form.modal.token.js";
import { UMBFY_EM_SETUP_WIZARD_MODAL } from "../modals/setup-wizard.modal.token.js";
import { fetchReadiness, type ReadinessReportDto } from "../api/readiness.api.js";
import "../ui/readiness-panel.element.js";
import { UMBFY_EM_ENVIRONMENT_DETAILS_MODAL } from "../modals/environment-details.modal.token.js";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import "../ui/page-header.element.js";
import "../ui/metric-card.element.js";
import "../ui/status-badge.element.js";
import "../ui/empty-state.element.js";
import "../ui/transfer-progress.element.js";

const POLL_MS = 4000;

type OpenApiConfig = { base?: string; token: () => Promise<string | undefined> };

@customElement("umbfy-environment-manager-overview")
export class UmbfyEnvironmentManagerOverviewElement extends UmbLitElement {
  @state() private _data?: DashboardSummaryDto;
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _refreshedAt = "";
  @state() private _activeDeployment?: DeploymentDto;
  @state() private _localEnsureError = "";
  @state() private _readiness?: ReadinessReportDto;
  @state() private _showReadiness = false;
  @state() private _envById: Record<string, EnvironmentDto> = {};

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

  async #authConfig(): Promise<() => Promise<OpenApiConfig>> {
    if (this.#getConfig) return this.#getConfig;
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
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
        try {
          await ensureLocalEnvironment(getConfig, this.#abort.signal);
          data = await fetchDashboard(getConfig, this.#abort.signal);
        } catch (ensureError) {
          if ((ensureError as Error).name !== "AbortError") {
            this._localEnsureError = "Local instance is not registered yet.";
          }
        }
      }
      this._data = data;
      this._refreshedAt = formatLocalTimestamp(new Date().toISOString());
      try {
        const listed = await fetchEnvironments(getConfig, this.#abort.signal);
        const map: Record<string, EnvironmentDto> = {};
        for (const item of listed.items) map[item.id] = item;
        this._envById = map;
      } catch {
        this._envById = {};
      }
      await this.#loadReadiness(getConfig, this.#abort.signal);
      await this.#refreshActiveTransfer(getConfig, data, this.#abort.signal);
      this.#stopPoll();
      this.#pollTimer = setInterval(() => void this.#pollActiveTransfer(), POLL_MS);
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
      this._data = undefined;
      this._activeDeployment = undefined;
      this.#stopPoll();
    } finally {
      this._loading = false;
    }
  }

  /** Readiness is advisory: a failure here never breaks the dashboard. */
  async #loadReadiness(getConfig: () => Promise<OpenApiConfig>, signal?: AbortSignal): Promise<void> {
    try {
      this._readiness = await fetchReadiness(getConfig, signal);
    } catch {
      this._readiness = undefined;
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
      /* keep prior durable state */
    }
  }

  async #pollActiveTransfer(): Promise<void> {
    if (!this._data || !this.#getConfig) return;
    try {
      const fresh = await fetchDashboard(this.#getConfig);
      this._data = fresh;
      this._refreshedAt = formatLocalTimestamp(new Date().toISOString());
      await this.#refreshActiveTransfer(this.#getConfig, fresh);
    } catch {
      /* retry next tick */
    }
  }

  async #openAddEnvironment(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_FORM_MODAL, {
        data: { mode: "create" },
      });
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  async #openSetup(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_SETUP_WIZARD_MODAL, { data: {} });
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  async #openEnvDetails(id: string): Promise<void> {
    const env = this._envById[id];
    if (!env) {
      window.location.href = `${UMBFY_EM_SECTION_PATH}/view/environments`;
      return;
    }
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_DETAILS_MODAL, {
        data: { environment: env },
      });
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  #envName(id: string): string {
    return this._data?.environments.items.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  /**
   * Things an operator would actually act on.
   *
   * `setupIncomplete` used to count here, but it only records that nobody clicked through the
   * setup guide to the end — not that anything is wrong. On a fresh install that put a warning
   * "1" on the dashboard, linking to an Activity list with nothing in it, while the readiness
   * check right beside it reported Ready. Whether the guide was finished belongs next to the
   * guide, not in a count of problems.
   */
  #needsAttention(data: DashboardSummaryDto): number {
    const unhealthy = Math.max(0, data.environments.total - data.environments.healthy);
    return (
      unhealthy +
      data.approvals.pending +
      data.deployments.failed +
      data.deployments.recoveryRequired +
      data.deployments.verificationMismatch
    );
  }

  /**
   * One readiness verdict per screen. The header pill used a dashboard-local heuristic while the
   * banner below it used the server's readiness report, so the two could disagree in the same
   * glance. Prefer the server's report and keep the heuristic only as a fallback.
   */
  #readinessBadge(fallback: { label: string } | null) {
    if (this._readiness) {
      const label = this._readiness.isReady
        ? "Ready"
        : this._readiness.failCount > 0
          ? "Action needed"
          : "Review";
      return html`<umbfy-em-status-badge status=${label} label=${label}></umbfy-em-status-badge>`;
    }

    return fallback
      ? html`<umbfy-em-status-badge status=${fallback.label} label=${fallback.label}></umbfy-em-status-badge>`
      : nothing;
  }

  override render() {
    const data = this._data;
    const readiness = data ? computeSystemReadiness(data) : null;
    const freshInstall = data && data.environments.total === 0 && !this._loading;

    return html`
      <section class="environment-manager-page" data-testid="em-overview">
        <umbfy-em-page-header
          show-brand
          package-version=${data?.packageVersion || UMBFY_EM_PACKAGE_VERSION}
          heading=${this.localize.term("environmentManager_overviewTitle")}
          subtitle=${this.localize.term("environmentManager_overviewSubtitle")}
          refreshed-at=${this._refreshedAt}
        >
          <div slot="actions">
            ${this.#readinessBadge(readiness)}
            <uui-button
              look="secondary"
              label=${this.localize.term("environmentManager_deploymentsRefresh")}
              @click=${() => this.#load()}
            ></uui-button>
            <uui-button
              look="primary"
              label=${`+ ${this.localize.term("environmentManager_overviewAddEnvironment")}`}
              @click=${() => this.#openAddEnvironment()}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._loading
          ? html`<p class="em-muted" role="status">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="em-error" role="alert">${this.localize.term("environmentManager_overviewError")}</p>`
            : data
              ? html`
                  ${freshInstall
                    ? html`
                        <umbfy-em-empty-state
                          heading="Welcome to Environment Manager"
                          detail=${this.localize.term("environmentManager_overviewWelcomeDetail")}
                        >
                          <div slot="actions" class="welcome-actions">
                            <uui-button
                              look="primary"
                              label=${this.localize.term("environmentManager_overviewAddEnvironment")}
                              @click=${() => this.#openAddEnvironment()}
                            ></uui-button>
                            <uui-button
                              look="secondary"
                              label="Setup guide"
                              @click=${() => this.#openSetup()}
                            ></uui-button>
                          </div>
                        </umbfy-em-empty-state>
                      `
                    : nothing}

                  ${this._localEnsureError
                    ? html`<p class="em-warn" role="status">${this._localEnsureError}</p>`
                    : nothing}

                  ${this._readiness && !this._readiness.isReady
                    ? html`
                        <div class="alert" data-testid="overview-readiness-alert">
                          <span>${this._readiness.headline}</span>
                          <uui-button
                            look="secondary"
                            compact
                            label="Fix setup"
                            @click=${() => this.#openSetup()}
                          ></uui-button>
                          <uui-button
                            look="secondary"
                            compact
                            label=${this._showReadiness ? "Hide details" : "Show details"}
                            @click=${() => (this._showReadiness = !this._showReadiness)}
                          ></uui-button>
                        </div>
                        ${this._showReadiness
                          ? html`<umbfy-em-readiness-panel
                              .report=${this._readiness}
                              actionable-only
                            ></umbfy-em-readiness-panel>`
                          : nothing}
                      `
                    : data.setupIncomplete
                      ? html`
                          <div class="alert alert--quiet">
                            <span>${this.localize.term("environmentManager_overviewSetupHint")}</span>
                            <uui-button
                              look="secondary"
                              compact
                              label=${this.localize.term("environmentManager_overviewOpenSetup")}
                              @click=${() => this.#openSetup()}
                            ></uui-button>
                          </div>
                        `
                      : nothing}

                  <div class="metrics" data-testid="overview-metrics">
                    <umbfy-em-metric-card
                      icon="icon-globe"
                      label=${this.localize.term("environmentManager_overviewEnvSummary")}
                      value=${String(data.environments.total)}
                      meta=${`${data.environments.healthy} healthy`}
                      href=${`${UMBFY_EM_SECTION_PATH}/view/environments`}
                    ></umbfy-em-metric-card>
                    <umbfy-em-metric-card
                      icon="icon-truck"
                      label=${this.localize.term("environmentManager_overviewMetricActiveOps")}
                      value=${String(data.deployments.active)}
                      meta=${this.localize.term("environmentManager_overviewMetricActiveOpsMeta")}
                      href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}
                    ></umbfy-em-metric-card>
                    <umbfy-em-metric-card
                      icon="icon-alert"
                      label=${this.localize.term("environmentManager_overviewMetricAttention")}
                      value=${String(this.#needsAttention(data))}
                      meta=${data.approvals.pending
                        ? `${data.approvals.pending} ${this.localize.term("environmentManager_overviewMetricPendingApprovals")}`
                        : this.localize.term("environmentManager_overviewMetricAttentionMeta")}
                      href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}
                      ?warn=${this.#needsAttention(data) > 0}
                    ></umbfy-em-metric-card>
                  </div>

                  ${this._activeDeployment
                    ? html`
                        <section class="em-panel" aria-labelledby="active-op">
                          <div class="em-panel-head">
                            <h2 id="active-op">${this.localize.term("environmentManager_overviewActiveTransfer")}</h2>
                            <uui-button
                              look="secondary"
                              compact
                              href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}
                              label=${this.localize.term("environmentManager_overviewViewDetails")}
                            ></uui-button>
                          </div>
                          <umbfy-em-transfer-progress
                            .deployment=${this._activeDeployment}
                            source-name=${this.#envName(this._activeDeployment.sourceEnvironmentId)}
                            target-name=${this.#envName(this._activeDeployment.targetEnvironmentId)}
                          ></umbfy-em-transfer-progress>
                        </section>
                      `
                    : nothing}

                  <section class="em-panel" aria-labelledby="env-sum">
                    <div class="em-panel-head">
                      <h2 id="env-sum">Configured environments</h2>
                      <uui-button
                        look="secondary"
                        compact
                        href=${`${UMBFY_EM_SECTION_PATH}/view/environments`}
                        label=${this.localize.term("environmentManager_overviewViewAll")}
                      ></uui-button>
                    </div>
                    ${data.environments.items.length === 0
                      ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewEmptyTopology")}</p>`
                      : html`
                          <div class="env-grid" data-testid="overview-env-list">
                            ${repeat(
                              sortTopology(data.environments.items),
                              (e) => e.id,
                              (e) => {
                                const typeKey = (e.environmentType || "custom").toLowerCase();
                                const snapshotText = e.snapshotStatus
                                  ? `${e.snapshotStatus}${e.snapshotItemCount != null ? ` · ${e.snapshotItemCount}` : ""}`
                                  : e.lastSnapshotUtc
                                    ? formatRelativeTime(e.lastSnapshotUtc)
                                    : "None";
                                const driftText = e.driftBaselineConfigured
                                  ? `${e.driftStatus ?? "Ready"}${e.driftActiveFindings ? ` · ${e.driftActiveFindings}` : ""}`
                                  : "No baseline";
                                return html`
                                  <article class="env-card type-${typeKey}" data-env-type=${e.environmentType}>
                                    <header class="env-card__head">
                                      <div class="env-card__title">
                                        <span class="type-chip">${e.environmentType}</span>
                                        ${e.isLocalInstance
                                          ? html`<span class="local-chip">This instance</span>`
                                          : nothing}
                                      </div>
                                      <umbfy-em-status-badge
                                        status=${e.connectionStatus}
                                        label=${humanizeConnectionStatus(e.connectionStatus)}
                                      ></umbfy-em-status-badge>
                                    </header>
                                    <h3 class="env-card__name">${e.name}</h3>
                                    <ul class="env-card__stats">
                                      <li>
                                        <span class="stat-label">Umbraco</span>
                                        <span class="stat-value">${e.detectedUmbracoVersion ?? "—"}</span>
                                      </li>
                                      <li>
                                        <span class="stat-label">Checked</span>
                                        <span class="stat-value"
                                          >${e.lastCheckedUtc ? formatRelativeTime(e.lastCheckedUtc) : "—"}</span
                                        >
                                      </li>
                                      <li>
                                        <span class="stat-label">Snapshot</span>
                                        <span class="stat-value">${snapshotText}</span>
                                      </li>
                                      <li>
                                        <span class="stat-label">Drift</span>
                                        <span class="stat-value ${e.driftBaselineConfigured ? "" : "muted"}"
                                          >${driftText}</span
                                        >
                                      </li>
                                    </ul>
                                    ${(e.readinessWarnings?.length ?? 0) > 0
                                      ? html`<p class="env-card__warn">${e.readinessWarnings![0]}</p>`
                                      : nothing}
                                    <footer class="env-card__foot">
                                      <uui-button
                                        look="primary"
                                        compact
                                        label="Details"
                                        @click=${() => this.#openEnvDetails(e.id)}
                                      ></uui-button>
                                      <uui-button
                                        look="outline"
                                        compact
                                        href=${`${UMBFY_EM_SECTION_PATH}/view/sync-deploy`}
                                        label="Compare"
                                      ></uui-button>
                                    </footer>
                                  </article>
                                `;
                              },
                            )}
                          </div>
                        `}
                  </section>

                  <section class="em-panel" aria-labelledby="act-sum">
                    <div class="em-panel-head">
                      <h2 id="act-sum">${this.localize.term("environmentManager_overviewActivity")}</h2>
                      <uui-button
                        look="secondary"
                        compact
                        href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}
                        label=${this.localize.term("environmentManager_overviewViewAll")}
                      ></uui-button>
                    </div>
                    ${data.recentActivity.length === 0
                      ? html`<umbfy-em-empty-state
                          heading=${this.localize.term("environmentManager_overviewActivityEmpty")}
                          detail="Snapshots, comparisons, promotions and verifications appear here as they run."
                        >
                          <div slot="actions">
                            <uui-button
                              look="secondary"
                              href=${`${UMBFY_EM_SECTION_PATH}/view/sync-deploy`}
                              label=${this.localize.term("environmentManager_navSyncDeploy")}
                            ></uui-button>
                          </div>
                        </umbfy-em-empty-state>`
                      : html`
                          <ul class="activity">
                            ${repeat(
                              data.recentActivity.slice(0, 8),
                              (a, i) => `${a.occurredUtc}-${i}`,
                              (a) => html`
                                <li>
                                  <strong>${humanizeActivityKind(a.kind)}</strong>
                                  <span>${a.summary}</span>
                                  <span class="em-meta">${formatRelativeTime(a.occurredUtc)}</span>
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
      .metrics {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 200px), 1fr));
        gap: 16px;
      }

      .alert {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border-radius: var(--uui-border-radius);
        border-left: 3px solid var(--uui-color-warning);
        background: var(--uui-color-surface-alt, transparent);
      }

      .alert span {
        margin-right: auto;
        font-weight: 600;
      }

      /* An unfinished setup guide is a suggestion, not a warning. In the warning colour, beside
         a "Ready" badge, it read as a contradiction. */
      .alert--quiet {
        border-left-color: var(--uui-color-border-emphasis, var(--uui-color-border));
      }

      .alert--quiet span {
        font-weight: 500;
        color: var(--uui-color-text-alt);
      }

      /* auto-fit with a 340px cap left a single environment stranded beside a screen of
         white. Let the cards share the row instead. */
      .env-grid {
        display: grid;
        gap: var(--uui-size-space-4);
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 280px), 1fr));
      }

      .env-card {
        display: grid;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: calc(var(--uui-border-radius) + 2px);
        background: var(--uui-color-surface);
        box-shadow: 0 1px 0 color-mix(in srgb, var(--uui-color-border) 55%, transparent);
        border-top: 3px solid var(--em-env-accent, var(--uui-color-border-emphasis));
        min-height: 100%;
        width: 100%;
        max-width: 340px;
      }

      .env-card.type-local {
        --em-env-accent: #145da0;
      }
      .env-card.type-development,
      .env-card.type-testing,
      .env-card.type-qa {
        --em-env-accent: #2e7d32;
      }
      .env-card.type-staging,
      .env-card.type-uat,
      .env-card.type-preproduction {
        --em-env-accent: #ed6c02;
      }
      .env-card.type-production {
        --em-env-accent: #c62828;
      }

      .env-card__head {
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
        gap: var(--uui-size-space-2);
      }

      .env-card__title {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-1);
      }

      .type-chip,
      .local-chip {
        display: inline-flex;
        align-items: center;
        padding: 0.1rem 0.5rem;
        border-radius: 999px;
        font-size: 0.72rem;
        font-weight: 650;
        letter-spacing: 0.02em;
        text-transform: uppercase;
        line-height: 1.4;
      }

      .type-chip {
        color: var(--em-env-accent, var(--uui-color-text));
        background: color-mix(in srgb, var(--em-env-accent, var(--uui-color-border)) 14%, transparent);
        border: 1px solid color-mix(in srgb, var(--em-env-accent, var(--uui-color-border)) 35%, transparent);
      }

      .local-chip {
        color: var(--uui-color-text-alt);
        background: var(--uui-color-surface-alt, transparent);
        border: 1px solid var(--uui-color-border);
      }

      .env-card__name {
        margin: 0;
        font-size: 1.05rem;
        font-weight: 700;
        line-height: 1.25;
      }

      .env-card__stats {
        list-style: none;
        margin: 0;
        padding: var(--uui-size-space-3) 0 0;
        display: grid;
        grid-template-columns: 1fr 1fr;
        gap: var(--uui-size-space-3) var(--uui-size-space-2);
        border-top: 1px solid var(--uui-color-border);
      }

      .env-card__stats li {
        display: grid;
        gap: 0.15rem;
        min-width: 0;
      }

      .stat-label {
        color: var(--uui-color-text-alt);
        font-size: 0.72rem;
        text-transform: uppercase;
        letter-spacing: 0.03em;
        font-weight: 600;
      }

      .stat-value {
        font-size: 0.9rem;
        font-weight: 600;
        overflow-wrap: anywhere;
      }

      .stat-value.muted {
        color: var(--uui-color-text-alt);
        font-weight: 500;
      }

      .env-card__warn {
        margin: 0;
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border-radius: var(--uui-border-radius);
        border-left: 3px solid var(--uui-color-warning);
        background: color-mix(in srgb, var(--uui-color-warning) 10%, transparent);
        font-size: 0.82rem;
        line-height: 1.35;
      }

      .env-card__foot {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        margin-top: auto;
        padding-top: var(--uui-size-space-1);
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
        gap: 0.2rem;
        border-bottom: 1px solid var(--uui-color-border);
        padding-bottom: var(--uui-size-space-3);
      }

      .row {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-2);
        flex-wrap: wrap;
        align-items: center;
      }

      .welcome-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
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
