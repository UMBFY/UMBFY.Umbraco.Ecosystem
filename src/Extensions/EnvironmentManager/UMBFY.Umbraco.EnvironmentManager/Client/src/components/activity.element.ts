import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchDashboard, type DashboardSummaryDto } from "../api/dashboard.api.js";
import { listDeployments, type DeploymentDto } from "../api/deployments.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import { formatRelativeTime, humanizeActivityKind } from "../ui/status-copy.js";
import { UMBFY_EM_ACTIVITY_DETAILS_MODAL } from "../modals/activity-details.modal.token.js";
import "../ui/page-header.element.js";
import "../ui/empty-state.element.js";
import "../ui/status-badge.element.js";

type UnifiedRow = {
  key: string;
  occurredUtc: string;
  kind: string;
  summary: string;
  status?: string;
  source?: string;
  target?: string;
  user?: string;
  deployment?: DeploymentDto;
};

@customElement("umbfy-environment-manager-activity")
export class UmbfyEnvironmentManagerActivityElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _data?: DashboardSummaryDto;
  @state() private _deployments: DeploymentDto[] = [];
  @state() private _kindFilter = "";
  @state() private _statusFilter = "";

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

  #envName(id: string): string {
    return this._data?.environments.items.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  #rows(): UnifiedRow[] {
    const rows: UnifiedRow[] = [];
    for (const d of this._deployments) {
      rows.push({
        key: `dep-${d.id}`,
        occurredUtc: d.startedUtc,
        kind: "Deployment",
        summary: `${this.#envName(d.sourceEnvironmentId)} → ${this.#envName(d.targetEnvironmentId)}`,
        status: d.status,
        source: this.#envName(d.sourceEnvironmentId),
        target: this.#envName(d.targetEnvironmentId),
        user: d.startedBy,
        deployment: d,
      });
    }
    for (const [i, a] of (this._data?.recentActivity ?? []).entries()) {
      rows.push({
        key: `evt-${a.occurredUtc}-${i}`,
        occurredUtc: a.occurredUtc,
        kind: a.kind,
        summary: a.summary,
        status: a.kind,
      });
    }
    rows.sort((a, b) => (a.occurredUtc < b.occurredUtc ? 1 : -1));
    return rows.filter((r) => {
      if (this._kindFilter && r.kind !== this._kindFilter && !(this._kindFilter === "Deployment" && r.deployment)) {
        return false;
      }
      if (this._statusFilter && r.status !== this._statusFilter) return false;
      return true;
    });
  }

  async #openDetails(row: UnifiedRow): Promise<void> {
    if (!row.deployment) return;
    try {
      await umbOpenModal(this, UMBFY_EM_ACTIVITY_DETAILS_MODAL, {
        data: {
          deployment: row.deployment,
          sourceName: row.source ?? "",
          targetName: row.target ?? "",
        },
      });
    } catch {
      /* cancelled */
    }
  }

  override render() {
    const rows = this.#rows();
    const kinds = [...new Set(rows.map((r) => r.kind))].sort();
    const statuses = [...new Set(rows.map((r) => r.status).filter(Boolean) as string[])].sort();

    return html`
      <section class="environment-manager-page" data-testid="em-activity">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_activityTitle")}
          subtitle="Operational history from deployments and the dashboard activity feed. This view is not an exhaustive audit log."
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
            <span class="em-meta">Type</span>
            <select .value=${this._kindFilter} @change=${(e: Event) => (this._kindFilter = (e.target as HTMLSelectElement).value)}>
              <option value="">All types</option>
              ${kinds.map((k) => html`<option value=${k}>${humanizeActivityKind(k)}</option>`)}
            </select>
          </label>
          <label>
            <span class="em-meta">Status</span>
            <select .value=${this._statusFilter} @change=${(e: Event) => (this._statusFilter = (e.target as HTMLSelectElement).value)}>
              <option value="">All statuses</option>
              ${statuses.map((s) => html`<option value=${s}>${s}</option>`)}
            </select>
          </label>
        </div>

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="em-error">${this.localize.term("environmentManager_overviewError")}</p>`
            : rows.length === 0
              ? html`
                  <umbfy-em-empty-state
                    heading="No activity yet"
                    detail="Deployments and operational events appear here after snapshots, plans, approvals, executions, verifications, or recovery runs."
                  >
                    <div slot="actions">
                      <uui-button
                        look="primary"
                        href=${`${UMBFY_EM_SECTION_PATH}/view/sync-deploy`}
                        label="Open Sync & Deploy"
                      ></uui-button>
                    </div>
                  </umbfy-em-empty-state>
                `
              : html`
                  <div class="table-wrap">
                    <table class="activity-table">
                      <thead>
                        <tr>
                          <th>When</th>
                          <th>Type</th>
                          <th>Summary</th>
                          <th>Status</th>
                          <th>User</th>
                          <th></th>
                        </tr>
                      </thead>
                      <tbody>
                        ${repeat(
                          rows,
                          (r) => r.key,
                          (r) => html`
                            <tr>
                              <td>${formatRelativeTime(r.occurredUtc)}</td>
                              <td>${humanizeActivityKind(r.kind)}</td>
                              <td>${r.summary}</td>
                              <td>
                                ${r.status
                                  ? html`<umbfy-em-status-badge status=${r.status} label=${r.status}></umbfy-em-status-badge>`
                                  : nothing}
                              </td>
                              <td>${r.user ?? "—"}</td>
                              <td>
                                ${r.deployment
                                  ? html`<uui-button
                                      look="secondary"
                                      compact
                                      label="Details"
                                      @click=${() => this.#openDetails(r)}
                                    ></uui-button>`
                                  : nothing}
                              </td>
                            </tr>
                          `,
                        )}
                      </tbody>
                    </table>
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
        gap: var(--uui-size-space-4);
        margin-bottom: var(--uui-size-space-4);
      }
      .filters label {
        display: grid;
        gap: 0.25rem;
      }
      .filters select {
        min-width: 12rem;
      }
      .table-wrap {
        overflow-x: auto;
      }
      .activity-table {
        width: 100%;
        border-collapse: collapse;
      }
      .activity-table th,
      .activity-table td {
        text-align: left;
        padding: var(--uui-size-space-3) var(--uui-size-space-2);
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: middle;
      }
      .activity-table th {
        color: var(--uui-color-text-alt);
        font-weight: 600;
        font-size: 0.85rem;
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
