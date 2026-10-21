import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  abbreviateFingerprint,
  fetchEnvironments,
  fetchSnapshotDetail,
  fetchSnapshotHistory,
  type EnvironmentDto,
  type SnapshotDetailDto,
  type SnapshotSummaryDto,
} from "../api/environments.api.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import { formatLocalTimestamp } from "../ui/status-copy.js";
import "../ui/page-header.element.js";
import "../ui/empty-state.element.js";
import "../ui/status-badge.element.js";

const HISTORY_PAGE_SIZE = 10;
const DETAIL_PAGE_SIZE = 25;

function readQuery(): { environmentId: string; snapshotId: string } {
  try {
    const params = new URLSearchParams(globalThis.location.search);
    return {
      environmentId: params.get("environmentId") ?? "",
      snapshotId: params.get("snapshotId") ?? "",
    };
  } catch {
    return { environmentId: "", snapshotId: "" };
  }
}

function snapshotsHref(environmentId: string, snapshotId?: string): string {
  const params = new URLSearchParams({ environmentId });
  if (snapshotId) params.set("snapshotId", snapshotId);
  return `${UMBFY_EM_SECTION_PATH}/view/snapshots?${params.toString()}`;
}

@customElement("umbfy-environment-manager-snapshots")
export class UmbfyEnvironmentManagerSnapshotsElement extends UmbLitElement {
  @state() private _environmentId = "";
  @state() private _snapshotId = "";
  @state() private _env?: EnvironmentDto;
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _history: SnapshotSummaryDto[] = [];
  @state() private _historyTotal = 0;
  @state() private _historyPage = 0;
  @state() private _detail?: SnapshotDetailDto;
  @state() private _kindFilter = "";
  @state() private _detailPage = 0;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    this.#syncFromUrl();
    void this.#load();
    globalThis.addEventListener("popstate", this.#onPopState);
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    globalThis.removeEventListener("popstate", this.#onPopState);
    super.disconnectedCallback();
  }

  #onPopState = (): void => {
    this.#syncFromUrl();
    void this.#load();
  };

  #syncFromUrl(): void {
    const q = readQuery();
    this._environmentId = q.environmentId;
    this._snapshotId = q.snapshotId;
    this._historyPage = 0;
    this._detailPage = 0;
    this._kindFilter = "";
  }

  async #withAuth<T>(
    run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>,
  ): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = "";
    this._detail = undefined;

    if (!this._environmentId) {
      this._loading = false;
      this._error = "Missing environment. Return to Environments and open Snapshots again.";
      return;
    }

    try {
      const envs = await this.#withAuth((g) => fetchEnvironments(g, this.#abort?.signal));
      this._env = envs.items.find((e) => e.id === this._environmentId);

      if (this._snapshotId) {
        this._detail = await this.#withAuth((g) =>
          fetchSnapshotDetail(g, this._environmentId, this._snapshotId, false, this.#abort?.signal),
        );
      } else {
        await this.#loadHistoryPage(this._historyPage);
      }
    } catch (e) {
      if ((e as Error).name === "AbortError") return;
      this._error = (e as Error).message || "Unable to load snapshots.";
    } finally {
      this._loading = false;
    }
  }

  async #loadHistoryPage(page: number): Promise<void> {
    const skip = page * HISTORY_PAGE_SIZE;
    const list = await this.#withAuth((g) =>
      fetchSnapshotHistory(g, this._environmentId, skip, HISTORY_PAGE_SIZE, this.#abort?.signal),
    );
    this._history = list.items;
    this._historyTotal = list.total;
    this._historyPage = page;
  }

  #goBack(): void {
    if (this._snapshotId) {
      // Back to history for this environment
      globalThis.location.href = snapshotsHref(this._environmentId);
      return;
    }
    globalThis.location.href = `${UMBFY_EM_SECTION_PATH}/view/environments`;
  }

  #openDetail(snapshotId: string): void {
    globalThis.location.href = snapshotsHref(this._environmentId, snapshotId);
  }

  #filteredItems() {
    const items = this._detail?.items ?? [];
    if (!this._kindFilter) return items;
    return items.filter((i) => i.kind === this._kindFilter);
  }

  #kinds(): string[] {
    return [...new Set((this._detail?.items ?? []).map((i) => i.kind))].sort();
  }

  #pagedItems() {
    const filtered = this.#filteredItems();
    const start = this._detailPage * DETAIL_PAGE_SIZE;
    return {
      total: filtered.length,
      items: filtered.slice(start, start + DETAIL_PAGE_SIZE),
      pageCount: Math.max(1, Math.ceil(filtered.length / DETAIL_PAGE_SIZE)),
    };
  }

  override render() {
    const isDetail = Boolean(this._snapshotId);
    const envName = this._env?.name ?? this._environmentId.slice(0, 8);

    return html`
      <section class="environment-manager-page" data-testid="em-snapshots">
        <umbfy-em-page-header
          heading=${isDetail ? "Snapshot detail" : "Snapshot history"}
          subtitle=${isDetail
            ? `${envName} · ${this._detail?.itemCount ?? "…"} items`
            : `${envName} · schema snapshots for this environment`}
        >
          <div slot="actions">
            <uui-button look="secondary" label="← Back" @click=${() => this.#goBack()}></uui-button>
            <uui-button
              look="secondary"
              href=${`${UMBFY_EM_SECTION_PATH}/view/environments`}
              label="Environments"
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._loading
          ? html`<p class="em-muted" role="status">Loading snapshots…</p>`
          : this._error
            ? html`
                <p class="em-error" role="alert">${this._error}</p>
                <uui-button look="primary" label="← Back to Environments" @click=${() => this.#goBack()}></uui-button>
              `
            : isDetail
              ? this.#renderDetail()
              : this.#renderHistory()}
      </section>
    `;
  }

  #renderHistory() {
    const pageCount = Math.max(1, Math.ceil(this._historyTotal / HISTORY_PAGE_SIZE));
    return html`
      ${this._history.length === 0
        ? html`
            <umbfy-em-empty-state
              heading="No snapshots yet"
              detail="Capture a snapshot from Environments to see history here."
            >
              <div slot="actions">
                <uui-button
                  look="primary"
                  href=${`${UMBFY_EM_SECTION_PATH}/view/environments`}
                  label="← Back to Environments"
                ></uui-button>
              </div>
            </umbfy-em-empty-state>
          `
        : html`
            <div class="table-wrap">
              <table class="shot-table">
                <thead>
                  <tr>
                    <th>Status</th>
                    <th>Captured</th>
                    <th>Items</th>
                    <th>Schema</th>
                    <th>Fingerprint</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  ${repeat(
                    this._history,
                    (s) => s.snapshotId,
                    (s) => html`
                      <tr>
                        <td>
                          <umbfy-em-status-badge status=${s.status} label=${s.status}></umbfy-em-status-badge>
                        </td>
                        <td>${formatLocalTimestamp(s.capturedUtc)}</td>
                        <td>${s.itemCount}</td>
                        <td>v${s.schemaVersion}</td>
                        <td><code>${abbreviateFingerprint(s.stateFingerprint, 12)}</code></td>
                        <td>
                          <uui-button
                            look="secondary"
                            compact
                            label="View snapshot"
                            @click=${() => this.#openDetail(s.snapshotId)}
                          ></uui-button>
                        </td>
                      </tr>
                    `,
                  )}
                </tbody>
              </table>
            </div>
            <div class="pager">
              <span class="em-meta"
                >Page ${this._historyPage + 1} of ${pageCount} · ${this._historyTotal} snapshots</span
              >
              <div class="pager-actions">
                <uui-button
                  look="secondary"
                  compact
                  .disabled=${this._historyPage <= 0}
                  label="Previous"
                  @click=${() => void this.#loadHistoryPage(this._historyPage - 1)}
                ></uui-button>
                <uui-button
                  look="secondary"
                  compact
                  .disabled=${this._historyPage + 1 >= pageCount}
                  label="Next"
                  @click=${() => void this.#loadHistoryPage(this._historyPage + 1)}
                ></uui-button>
              </div>
            </div>
          `}
    `;
  }

  #renderDetail() {
    const detail = this._detail;
    if (!detail) return nothing;
    const page = this.#pagedItems();
    return html`
      <uui-box>
        <div class="detail-meta">
          <umbfy-em-status-badge status=${detail.status} label=${detail.status}></umbfy-em-status-badge>
          <span>${formatLocalTimestamp(detail.capturedUtc)}</span>
          <span>${detail.itemCount} items</span>
          <span>schema v${detail.schemaVersion}</span>
          <code>${abbreviateFingerprint(detail.stateFingerprint, 16)}</code>
        </div>

        <label class="filter">
          <span class="em-meta">Kind</span>
          <select
            .value=${this._kindFilter}
            @change=${(e: Event) => {
              this._kindFilter = (e.target as HTMLSelectElement).value;
              this._detailPage = 0;
            }}
          >
            <option value="">All kinds</option>
            ${this.#kinds().map((kind) => html`<option value=${kind}>${kind}</option>`)}
          </select>
        </label>

        ${page.total === 0
          ? html`<p class="em-muted">No items match this filter.</p>`
          : html`
              <ul class="items">
                ${repeat(
                  page.items,
                  (i) => `${i.kind}:${i.stableKey}`,
                  (i) => html`
                    <li>
                      <strong>${i.displayName}</strong>
                      <div class="item-meta">
                        <span>${i.kind}</span>
                        <code>${i.stableKey}</code>
                        <span>${abbreviateFingerprint(i.fingerprint, 12)}</span>
                      </div>
                    </li>
                  `,
                )}
              </ul>
              <div class="pager">
                <span class="em-meta"
                  >Page ${this._detailPage + 1} of ${page.pageCount} · ${page.total} items</span
                >
                <div class="pager-actions">
                  <uui-button
                    look="secondary"
                    compact
                    .disabled=${this._detailPage <= 0}
                    label="Previous"
                    @click=${() => (this._detailPage = Math.max(0, this._detailPage - 1))}
                  ></uui-button>
                  <uui-button
                    look="secondary"
                    compact
                    .disabled=${this._detailPage + 1 >= page.pageCount}
                    label="Next"
                    @click=${() => (this._detailPage = Math.min(page.pageCount - 1, this._detailPage + 1))}
                  ></uui-button>
                </div>
              </div>
            `}
      </uui-box>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      .table-wrap {
        overflow-x: auto;
      }
      .shot-table {
        width: 100%;
        border-collapse: collapse;
      }
      .shot-table th,
      .shot-table td {
        text-align: left;
        padding: var(--uui-size-space-3) var(--uui-size-space-2);
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: middle;
      }
      .shot-table th {
        color: var(--uui-color-text-alt);
        font-size: 0.85rem;
      }
      .detail-meta {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: center;
        margin-bottom: var(--uui-size-space-4);
        color: var(--uui-color-text-alt);
        font-size: 0.9rem;
      }
      .filter {
        display: grid;
        gap: 0.25rem;
        max-width: 16rem;
        margin-bottom: var(--uui-size-space-4);
      }
      .items {
        list-style: none;
        margin: 0;
        padding: 0;
        display: grid;
        gap: 0;
      }
      .items li {
        padding: var(--uui-size-space-3) 0;
        border-bottom: 1px solid var(--uui-color-border);
      }
      .item-meta {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin-top: 0.2rem;
        color: var(--uui-color-text-alt);
        font-size: 0.85rem;
      }
      .pager {
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }
      .pager-actions {
        display: flex;
        gap: var(--uui-size-space-2);
      }
      code {
        font-size: 0.85em;
        word-break: break-all;
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerSnapshotsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-snapshots": UmbfyEnvironmentManagerSnapshotsElement;
  }
}
