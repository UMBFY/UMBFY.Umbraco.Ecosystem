import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchDashboard, type DashboardSummaryDto } from "../api/dashboard.api.js";
import { listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import {
  formatRelativeTime,
  humanizeActivityKind,
} from "../ui/status-copy.js";
import "../ui/page-header.element.js";
import "../ui/empty-state.element.js";
import "../ui/status-badge.element.js";
import "../ui/transfer-progress.element.js";

@customElement("umbfy-environment-manager-activity")
export class UmbfyEnvironmentManagerActivityElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _data?: DashboardSummaryDto;
  @state() private _deployments: DeploymentDto[] = [];
  @state() private _kindFilter = "";
  @state() private _statusFilter = "";
  @state() private _selected?: DeploymentDto;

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
      if (!auth) throw new Error("Missing auth context");
      const getConfig = async () => auth.getOpenApiConfiguration();
      const [data, deployments] = await Promise.all([
        fetchDashboard(getConfig, this.#abort.signal),
        listDeployments(getConfig, { take: 50 }, this.#abort.signal).catch(() => [] as DeploymentDto[]),
      ]);
      this._data = data;
      this._deployments = deployments;
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  #filteredActivity() {
    const items = this._data?.recentActivity ?? [];
    if (!this._kindFilter) return items;
    return items.filter((a) => a.kind === this._kindFilter);
  }

  #filteredDeployments() {
    if (!this._statusFilter) return this._deployments;
    return this._deployments.filter((d) => d.status === this._statusFilter);
  }

  #envName(id: string): string {
    return this._data?.environments.items.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  override render() {
    const kinds = [...new Set((this._data?.recentActivity ?? []).map((a) => a.kind))].sort();
    const statuses = [...new Set(this._deployments.map((d) => d.status))].sort();
    const activity = this.#filteredActivity();
    const deployments = this.#filteredDeployments();

    return html`
      <section class="environment-manager-page" data-testid="em-activity">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_activityTitle")}
          subtitle=${this.localize.term("environmentManager_activitySubtitle")}
        >
          <div slot="actions">
            <uui-button
              look="secondary"
              label=${this.localize.term("environmentManager_deploymentsRefresh")}
              @click=${() => this.#load()}
            ></uui-button>
            <uui-button
              look="secondary"
              href=${`${UMBFY_EM_SECTION_PATH}/view/sync-deploy`}
              label=${this.localize.term("environmentManager_navSyncDeploy")}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        <div class="filters">
          <label>
            <span class="em-meta">Event kind</span>
            <select .value=${this._kindFilter} @change=${(e: Event) => (this._kindFilter = (e.target as HTMLSelectElement).value)}>
              <option value="">All events</option>
              ${kinds.map((k) => html`<option value=${k}>${k}</option>`)}
            </select>
          </label>
          <label>
            <span class="em-meta">Deployment status</span>
            <select .value=${this._statusFilter} @change=${(e: Event) => (this._statusFilter = (e.target as HTMLSelectElement).value)}>
              <option value="">All deployments</option>
              ${statuses.map((s) => html`<option value=${s}>${s}</option>`)}
            </select>
          </label>
        </div>

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="em-error">${this.localize.term("environmentManager_overviewError")}</p>`
            : html`
                <div class="grid">
                  <section class="em-panel" aria-labelledby="dep-h">
                    <h2 id="dep-h">Deployments</h2>
                    ${deployments.length === 0
                      ? html`<p class="em-muted">No deployments in the current result set.</p>`
                      : html`
                          <ul class="feed">
                            ${repeat(
                              deployments,
                              (d) => d.id,
                              (d) => html`
                                <li>
                                  <button type="button" class="row-btn" @click=${() => (this._selected = d)}>
                                    <umbfy-em-status-badge status=${d.status}></umbfy-em-status-badge>
                                    <span
                                      >${this.#envName(d.sourceEnvironmentId)} → ${this.#envName(d.targetEnvironmentId)}</span
                                    >
                                    <span class="em-meta">${formatRelativeTime(d.startedUtc)}</span>
                                  </button>
                                </li>
                              `,
                            )}
                          </ul>
                        `}
                    ${this._selected
                      ? html`
                          <div class="detail">
                            <umbfy-em-transfer-progress
                              .deployment=${this._selected}
                              source-name=${this.#envName(this._selected.sourceEnvironmentId)}
                              target-name=${this.#envName(this._selected.targetEnvironmentId)}
                            ></umbfy-em-transfer-progress>
                            <p class="em-meta">
                              Closing this view does not cancel a running transfer. Recovery (when eligible) is assessed
                              server-side — it is not a full database rollback.
                            </p>
                            <div class="detail-actions">
                              <uui-button
                                look="secondary"
                                compact
                                href=${`${UMBFY_EM_SECTION_PATH}/view/sync-deploy`}
                                label="Open Sync & Deploy"
                              ></uui-button>
                              <uui-button
                                look="secondary"
                                compact
                                label="Close details"
                                @click=${() => (this._selected = undefined)}
                              ></uui-button>
                            </div>
                          </div>
                        `
                      : nothing}
                  </section>

                  <section class="em-panel" aria-labelledby="evt-h">
                    <h2 id="evt-h">Operational events</h2>
                    ${activity.length === 0
                      ? html`
                          <umbfy-em-empty-state
                            heading=${this.localize.term("environmentManager_overviewActivityEmpty")}
                            detail="Operational events appear here as snapshots, plans, approvals, executions, verifications, and recovery run."
                          ></umbfy-em-empty-state>
                        `
                      : html`
                          <ul class="feed" aria-live="polite">
                            ${repeat(
                              activity,
                              (a, i) => `${a.occurredUtc}-${i}`,
                              (a) => html`
                                <li>
                                  <div class="row">
                                    <umbfy-em-status-badge
                                      status=${a.kind}
                                      label=${humanizeActivityKind(a.kind)}
                                    ></umbfy-em-status-badge>
                                    <span class="em-meta">${formatRelativeTime(a.occurredUtc)}</span>
                                  </div>
                                  <span>${a.summary}</span>
                                </li>
                              `,
                            )}
                          </ul>
                        `}
                  </section>
                </div>
              `}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .filters {
        display: flex;
        flex-wrap: wrap;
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
      .grid {
        display: grid;
        gap: 20px;
      }
      h2 {
        margin: 0;
        font-size: var(--uui-type-h5-size);
      }
      .feed {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-3);
      }
      .feed li {
        border-bottom: 1px solid var(--uui-color-border);
        padding-bottom: var(--uui-size-space-3);
        display: grid;
        gap: 0.25rem;
      }
      .row {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-2);
        flex-wrap: wrap;
        align-items: center;
      }
      .row-btn {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
        align-items: center;
        width: 100%;
        text-align: left;
        border: 0;
        background: transparent;
        color: inherit;
        font: inherit;
        cursor: pointer;
        padding: 0;
      }
      .row-btn:focus-visible {
        outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
        outline-offset: 2px;
      }
      .detail {
        display: grid;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }
      .detail-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }
      @media (min-width: 1024px) {
        .grid {
          grid-template-columns: 1.2fr 1fr;
          align-items: start;
        }
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerActivityElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-activity": UmbfyEnvironmentManagerActivityElement;
  }
}
