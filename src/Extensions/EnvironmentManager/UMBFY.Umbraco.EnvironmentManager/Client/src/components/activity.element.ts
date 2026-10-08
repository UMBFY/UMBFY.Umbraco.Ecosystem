import { css, html, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchDashboard, type DashboardSummaryDto } from "../api/dashboard.api.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/empty-state.element.js";
import "../ui/status-badge.element.js";

@customElement("umbfy-environment-manager-activity")
export class UmbfyEnvironmentManagerActivityElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _data?: DashboardSummaryDto;
  @state() private _kindFilter = "";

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
      this._data = await fetchDashboard(getConfig, this.#abort.signal);
    } catch (error) {
      if ((error as Error).name === "AbortError") return;
      this._error = true;
    } finally {
      this._loading = false;
    }
  }

  #filtered() {
    const items = this._data?.recentActivity ?? [];
    if (!this._kindFilter) return items;
    return items.filter((a) => a.kind === this._kindFilter);
  }

  override render() {
    const kinds = [...new Set((this._data?.recentActivity ?? []).map((a) => a.kind))].sort();
    const items = this.#filtered();

    return html`
      <section class="em-shell">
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
          </div>
        </umbfy-em-page-header>

        <label class="filter">
          <span class="em-meta">Event kind</span>
          <select .value=${this._kindFilter} @change=${(e: Event) => (this._kindFilter = (e.target as HTMLSelectElement).value)}>
            <option value="">All</option>
            ${kinds.map((k) => html`<option value=${k}>${k}</option>`)}
          </select>
        </label>

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_overviewLoading")}</p>`
          : this._error
            ? html`<p class="em-error">${this.localize.term("environmentManager_overviewError")}</p>`
            : items.length === 0
              ? html`
                  <umbfy-em-empty-state
                    heading=${this.localize.term("environmentManager_overviewActivityEmpty")}
                    detail="Operational events appear here as snapshots, plans, approvals, executions, verifications, and recovery run."
                  ></umbfy-em-empty-state>
                `
              : html`
                  <ul class="feed" aria-live="polite">
                    ${repeat(
                      items,
                      (a, i) => `${a.occurredUtc}-${i}`,
                      (a) => html`
                        <li>
                          <div class="row">
                            <umbfy-em-status-badge status=${a.kind} label=${a.kind}></umbfy-em-status-badge>
                            <span class="em-meta">${a.occurredUtc}</span>
                          </div>
                          <p>${a.summary}</p>
                          ${a.relatedId
                            ? html`<span class="em-meta mono">${a.relatedId}</span>`
                            : html``}
                        </li>
                      `,
                    )}
                  </ul>
                `}
      </section>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .filter {
        display: grid;
        gap: 0.25rem;
        max-width: 16rem;
      }

      .filter select {
        padding: 0.35rem 0.5rem;
        border-radius: var(--uui-border-radius);
        border: 1px solid var(--uui-color-border);
        background: var(--uui-color-surface, transparent);
        color: var(--uui-color-text);
      }

      .feed {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-3);
      }

      .feed li {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-3);
        display: grid;
        gap: 0.35rem;
      }

      .row {
        display: flex;
        justify-content: space-between;
        gap: var(--uui-size-space-2);
        flex-wrap: wrap;
        align-items: center;
      }

      p {
        margin: 0;
        line-height: 1.45;
      }

      .mono {
        font-family: var(--uui-font-family-monospace, monospace);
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
