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
import { UMBFY_EM_SETTINGS_MODAL } from "../modals/settings.modal.token.js";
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

  async #openSettings(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_SETTINGS_MODAL, {
        data: { initialTab: "help" },
      });
    } catch {
      /* cancelled */
    }
  }

  #envName(id: string): string {
    return this._data?.environments.items.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #needsAttention(data: DashboardSummaryDto): number {
    const unhealthy = Math.max(0, data.environments.total - data.environments.healthy);
    return (
      unhealthy +
      data.approvals.pending +
      data.deployments.failed +
      data.deployments.recoveryRequired +
      data.deployments.verificationMismatch +
      (data.setupIncomplete ? 1 : 0)
    );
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
            ${readiness
              ? html`<umbfy-em-status-badge status=${readiness.label} label=${readiness.label}></umbfy-em-status-badge>`
              : nothing}
            <uui-button
              look="secondary"
              compact
              label=${this.localize.term("environmentManager_navSettings")}
              @click=${() => this.#openSettings()}
            >
              <umb-icon name="icon-settings"></umb-icon>
            </uui-button>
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
                              @click=${() => this.#openSettings()}
                            ></uui-button>
                          </div>
                        </umbfy-em-empty-state>
                      `
                    : nothing}

                  ${this._localEnsureError
                    ? html`<p class="em-warn" role="status">${this._localEnsureError}</p>`
                    : nothing}

                  ${data.setupIncomplete
                    ? html`
                        <div class="alert">
                          <span>${this.localize.term("environmentManager_overviewSetupHint")}</span>
                          <uui-button
                            look="secondary"
                            compact
                            href=${`${UMBFY_EM_SECTION_PATH}/view/setup`}
                            label="Open"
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
                      meta=${`${data.deployments.active} in progress`}
                      href=${`${UMBFY_EM_SECTION_PATH}/view/activity`}
                    ></umbfy-em-metric-card>
                    <umbfy-em-metric-card
                      icon="icon-alert"
                      label=${this.localize.term("environmentManager_overviewMetricAttention")}
                      value=${String(this.#needsAttention(data))}
                      meta=${data.approvals.pending ? `${data.approvals.pending} pending approvals` : "Issues & approvals"}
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

                  <div class="lower">
                    <section class="em-panel" aria-labelledby="env-sum">
                      <div class="em-panel-head">
                        <h2 id="env-sum">${this.localize.term("environmentManager_overviewEnvTable")}</h2>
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
                            <ul class="env-list" data-testid="overview-env-list">
                              ${repeat(
                                sortTopology(data.environments.items),
                                (e) => e.id,
                                (e) => html`
                                  <li>
                                    <div class="row">
                                      <strong>${e.name}</strong>
                                      <umbfy-em-status-badge
                                        status=${e.connectionStatus}
                                        label=${humanizeConnectionStatus(e.connectionStatus)}
                                      ></umbfy-em-status-badge>
                                    </div>
                                    <p class="em-meta">
                                      ${e.environmentType}
                                      ${e.isLocalInstance ? " · This instance" : ""}
                                      ${e.detectedUmbracoVersion ? ` · Umbraco ${e.detectedUmbracoVersion}` : ""}
                                    </p>
                                  </li>
                                `,
                              )}
                            </ul>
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
                        ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewActivityEmpty")}</p>`
                        : html`
                            <ul class="activity">
                              ${repeat(
                                data.recentActivity.slice(0, 6),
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
                  </div>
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
        justify-content: space-between;
        align-items: center;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border-radius: var(--uui-border-radius);
        border-left: 3px solid var(--uui-color-warning);
        background: var(--uui-color-surface-alt, transparent);
      }

      .lower {
        display: grid;
        gap: 20px;
      }

      .env-list,
      .activity {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-3);
      }

      .env-list li,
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

      @media (min-width: 1024px) {
        .lower {
          grid-template-columns: 1fr 1fr;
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
