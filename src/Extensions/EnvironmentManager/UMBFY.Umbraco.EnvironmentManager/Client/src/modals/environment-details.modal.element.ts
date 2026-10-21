import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import {
  abbreviateFingerprint,
  captureSnapshot,
  describeConnectionStatus,
  fetchLatestSnapshot,
  fetchSnapshotHistory,
  testConnection,
  type ConnectionProbeDto,
  type EnvironmentDto,
  type SnapshotDetailDto,
  type SnapshotSummaryDto,
} from "../api/environments.api.js";
import {
  DIAGNOSTIC_CHECK_KEYS,
  fetchDiagnostics,
  type EnvironmentDiagnosticsDto,
} from "../api/diagnostics.api.js";
import {
  checkDrift,
  fetchDriftSummary,
  setBaseline,
  type DriftSummaryDto,
} from "../api/drift.api.js";
import { UMBFY_EM_ENVIRONMENT_FORM_MODAL } from "./environment-form.modal.token.js";
import type {
  EnvironmentDetailsModalData,
  EnvironmentDetailsModalValue,
} from "./environment-details.modal.token.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import "../ui/status-badge.element.js";
import { formatLocalTimestamp, formatRelativeTime } from "../ui/status-copy.js";

type Tab = "overview" | "connection" | "snapshots" | "drift" | "diagnostics";

@customElement("umbfy-em-environment-details-modal")
export class UmbfyEmEnvironmentDetailsModalElement extends UmbModalBaseElement<
  EnvironmentDetailsModalData,
  EnvironmentDetailsModalValue
> {
  @state() private _tab: Tab = "overview";
  @state() private _env?: EnvironmentDto;
  @state() private _latest?: SnapshotDetailDto | null;
  @state() private _history: SnapshotSummaryDto[] = [];
  @state() private _drift?: DriftSummaryDto | null;
  @state() private _diagnostics?: EnvironmentDiagnosticsDto;
  @state() private _probe?: ConnectionProbeDto;
  @state() private _busy = "";
  @state() private _error = "";
  @state() private _message = "";

  override connectedCallback(): void {
    super.connectedCallback();
    this._env = this.data?.environment;
    this._tab = this.data?.initialTab ?? "overview";
    void this.#refresh();
  }

  async #withAuth<T>(
    run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>,
  ): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return run(async () => auth.getOpenApiConfiguration());
  }

  async #refresh(): Promise<void> {
    if (!this._env) return;
    this._error = "";
    try {
      const id = this._env.id;
      const [latest, drift] = await Promise.all([
        this.#withAuth((g) => fetchLatestSnapshot(g, id)).catch(() => null),
        this.#withAuth((g) => fetchDriftSummary(g, id)).catch(() => null),
      ]);
      this._latest = latest;
      this._drift = drift;
    } catch (e) {
      this._error = (e as Error).message;
    }
  }

  async #loadHistory(): Promise<void> {
    if (!this._env) return;
    this._busy = "history";
    try {
      const list = await this.#withAuth((g) => fetchSnapshotHistory(g, this._env!.id));
      this._history = list.items;
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = "";
    }
  }

  async #loadDiagnostics(): Promise<void> {
    if (!this._env) return;
    this._busy = "diagnostics";
    try {
      this._diagnostics = await this.#withAuth((g) => fetchDiagnostics(g, this._env!.id));
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = "";
    }
  }

  async #test(): Promise<void> {
    if (!this._env) return;
    this._busy = "test";
    this._message = "";
    try {
      this._probe = await this.#withAuth((g) => testConnection(g, this._env!.id));
      this._message = `Connection: ${describeConnectionStatus(this._probe.status)}`;
      this.modalContext?.setValue({ action: "refreshed" });
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = "";
    }
  }

  async #capture(): Promise<void> {
    if (!this._env) return;
    this._busy = "capture";
    try {
      await this.#withAuth((g) => captureSnapshot(g, this._env!.id));
      this._message = "Snapshot capture started.";
      await this.#refresh();
      this.modalContext?.setValue({ action: "refreshed" });
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = "";
    }
  }

  async #baseline(): Promise<void> {
    if (!this._env || !this._latest) return;
    this._busy = "baseline";
    try {
      await this.#withAuth((g) => setBaseline(g, this._env!.id, this._latest!.snapshotId, "Set from environment details"));
      this._message = "Drift baseline configured.";
      await this.#refresh();
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = "";
    }
  }

  async #driftCheck(): Promise<void> {
    if (!this._env) return;
    this._busy = "drift";
    try {
      await this.#withAuth((g) => checkDrift(g, this._env!.id));
      this._message = "Drift check completed.";
      await this.#refresh();
    } catch (e) {
      this._error = (e as Error).message;
    } finally {
      this._busy = "";
    }
  }

  async #edit(): Promise<void> {
    if (!this._env) return;
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_FORM_MODAL, {
        data: { mode: "edit", environment: this._env },
      });
      this.modalContext?.setValue({ action: "edit" });
      this._submitModal();
    } catch {
      /* cancelled */
    }
  }

  #selectTab(tab: Tab): void {
    this._tab = tab;
    if (tab === "snapshots" && this._history.length === 0) void this.#loadHistory();
    if (tab === "diagnostics" && !this._diagnostics) void this.#loadDiagnostics();
  }

  override render() {
    const env = this._env;
    if (!env) return nothing;
    return html`
      <umb-body-layout headline=${env.name}>
        <div slot="header">
          <p class="meta">
            ${env.type}${env.isProduction ? " · Production" : ""}
            ${env.type.toLowerCase() === "local" ? " · This instance" : ""}
          </p>
        </div>

        <div class="tabs" role="tablist">
          ${(["overview", "connection", "snapshots", "drift", "diagnostics"] as Tab[]).map(
            (t) => html`
              <uui-button
                look=${this._tab === t ? "primary" : "secondary"}
                compact
                label=${t}
                @click=${() => this.#selectTab(t)}
              ></uui-button>
            `,
          )}
        </div>

        ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
        ${this._message ? html`<p class="ok" role="status">${this._message}</p>` : nothing}

        ${this._tab === "overview" ? this.#renderOverview(env) : nothing}
        ${this._tab === "connection" ? this.#renderConnection(env) : nothing}
        ${this._tab === "snapshots" ? this.#renderSnapshots() : nothing}
        ${this._tab === "drift" ? this.#renderDrift() : nothing}
        ${this._tab === "diagnostics" ? this.#renderDiagnostics() : nothing}

        <div slot="actions">
          <uui-button look="secondary" label="Close" @click=${() => this._rejectModal()}></uui-button>
          <uui-button look="primary" label="Edit" @click=${() => this.#edit()}></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  #renderOverview(env: EnvironmentDto) {
    const latest = this._latest;
    const drift = this._drift;
    const warnBaseline = latest && !drift?.baselineSnapshotId;
    return html`
      <uui-box headline="Overview">
        <dl class="grid">
          <dt>Connection</dt>
          <dd>
            <umbfy-em-status-badge
              status=${env.connectionStatus}
              label=${describeConnectionStatus(env.connectionStatus)}
            ></umbfy-em-status-badge>
          </dd>
          <dt>Umbraco</dt>
          <dd>${env.detectedUmbracoVersion ?? "—"}</dd>
          <dt>Last checked</dt>
          <dd>${env.lastCheckedUtc ? formatRelativeTime(env.lastCheckedUtc) : "—"}</dd>
          <dt>Last success</dt>
          <dd>${env.lastSuccessfulConnectionUtc ? formatLocalTimestamp(env.lastSuccessfulConnectionUtc) : "—"}</dd>
          <dt>Latest snapshot</dt>
          <dd>
            ${latest
              ? html`${latest.status} · ${latest.itemCount} items · ${formatRelativeTime(latest.capturedUtc)}`
              : "None"}
          </dd>
          <dt>Drift baseline</dt>
          <dd>${drift?.baselineSnapshotId ? "Configured" : "Not configured"}</dd>
          <dt>Drift status</dt>
          <dd>
            ${drift
              ? html`${drift.status}${drift.active ? ` · ${drift.active} active` : ""}`
              : "—"}
          </dd>
        </dl>
        ${warnBaseline
          ? html`<p class="warn">Snapshot available — set a drift baseline to enable drift detection.</p>`
          : nothing}
        <div class="actions">
          <uui-button look="secondary" .disabled=${!!this._busy} label="Test connection" @click=${() => this.#test()}></uui-button>
          <uui-button look="primary" .disabled=${!!this._busy} label="Capture snapshot" @click=${() => this.#capture()}></uui-button>
          <uui-button look="secondary" .disabled=${!!this._busy || !latest} label="Set baseline" @click=${() => this.#baseline()}></uui-button>
          <uui-button look="secondary" .disabled=${!!this._busy || !drift?.baselineSnapshotId} label="Check drift" @click=${() => this.#driftCheck()}></uui-button>
        </div>
      </uui-box>
    `;
  }

  #renderConnection(env: EnvironmentDto) {
    return html`
      <uui-box headline="Connection">
        <dl class="grid">
          <dt>Endpoint</dt>
          <dd>${env.endpoint || "Local (no remote endpoint)"}</dd>
          <dt>Authentication</dt>
          <dd>${env.authenticationType}</dd>
          <dt>Expected identity</dt>
          <dd>${env.expectedRemoteIdentity ?? "—"}</dd>
          <dt>Verified identity</dt>
          <dd>${env.verifiedRemoteIdentity ?? "—"}</dd>
          <dt>Status detail</dt>
          <dd>${env.lastStatusDetail ?? "—"}</dd>
        </dl>
        ${this._probe
          ? html`<p class="ok">${describeConnectionStatus(this._probe.status)} — ${this._probe.detail}</p>`
          : nothing}
        <uui-button look="primary" .disabled=${!!this._busy} label="Test connection" @click=${() => this.#test()}></uui-button>
      </uui-box>
    `;
  }

  #snapshotsHref(snapshotId?: string): string {
    const id = this._env?.id ?? "";
    const params = new URLSearchParams({ environmentId: id });
    if (snapshotId) params.set("snapshotId", snapshotId);
    return `${UMBFY_EM_SECTION_PATH}/view/snapshots?${params.toString()}`;
  }

  #openSnapshotsPage(snapshotId?: string): void {
    this.modalContext?.reject();
    globalThis.location.href = this.#snapshotsHref(snapshotId);
  }

  #renderSnapshots() {
    return html`
      <uui-box headline="Snapshots">
        ${this._latest
          ? html`
              <p>
                Latest: ${this._latest.status} · ${this._latest.itemCount} items · fingerprint
                ${abbreviateFingerprint(this._latest.stateFingerprint)}
              </p>
            `
          : html`<p class="muted">No successful snapshot yet.</p>`}
        <div class="actions">
          <uui-button look="primary" .disabled=${!!this._busy} label="Capture snapshot" @click=${() => this.#capture()}></uui-button>
          <uui-button look="secondary" label="Open snapshots page" @click=${() => this.#openSnapshotsPage()}></uui-button>
          ${this._latest
            ? html`
                <uui-button
                  look="secondary"
                  label="View latest detail"
                  @click=${() => this.#openSnapshotsPage(this._latest!.snapshotId)}
                ></uui-button>
              `
            : nothing}
        </div>
        ${this._busy === "history"
          ? html`<p class="muted">Loading history…</p>`
          : this._history.length
            ? html`
                <ul class="list">
                  ${this._history.map(
                    (h) => html`
                      <li>
                        <button type="button" class="linkish" @click=${() => this.#openSnapshotsPage(h.snapshotId)}>
                          ${h.status} · ${h.itemCount} items · ${formatRelativeTime(h.capturedUtc)}
                        </button>
                      </li>
                    `,
                  )}
                </ul>
              `
            : nothing}
      </uui-box>
    `;
  }

  #renderDrift() {
    const drift = this._drift;
    return html`
      <uui-box headline="Drift">
        ${drift?.baselineSnapshotId
          ? html`<p>Baseline configured. Status: ${drift.status}. Active findings: ${drift.active}.</p>`
          : html`<p class="warn">No drift baseline. Capture a snapshot, then set baseline.</p>`}
        <div class="actions">
          <uui-button look="secondary" .disabled=${!!this._busy || !this._latest} label="Set baseline" @click=${() => this.#baseline()}></uui-button>
          <uui-button look="primary" .disabled=${!!this._busy || !drift?.baselineSnapshotId} label="Check drift" @click=${() => this.#driftCheck()}></uui-button>
        </div>
      </uui-box>
    `;
  }

  #renderDiagnostics() {
    const d = this._diagnostics;
    return html`
      <uui-box headline="Diagnostics">
        ${this._busy === "diagnostics"
          ? html`<p class="muted">Loading…</p>`
          : d
            ? html`
                <ul class="list">
                  ${DIAGNOSTIC_CHECK_KEYS.map((key) => {
                    const check = d[key as keyof EnvironmentDiagnosticsDto];
                    if (!check || typeof check !== "object" || !("status" in check)) return nothing;
                    return html`<li><strong>${key}</strong> — ${check.status}${check.message ? `: ${check.message}` : ""}</li>`;
                  })}
                </ul>
              `
            : html`<uui-button look="secondary" label="Load diagnostics" @click=${() => this.#loadDiagnostics()}></uui-button>`}
      </uui-box>
    `;
  }

  static override styles = css`
    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-bottom: var(--uui-size-space-4);
    }
    .grid {
      display: grid;
      grid-template-columns: 9rem 1fr;
      gap: var(--uui-size-space-2);
      margin: 0 0 var(--uui-size-space-4);
    }
    dt {
      color: var(--uui-color-text-alt);
    }
    dd {
      margin: 0;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    .meta,
    .muted {
      color: var(--uui-color-text-alt);
      margin: 0;
    }
    .warn {
      color: var(--uui-color-warning-contrast, inherit);
      border-left: 3px solid var(--uui-color-warning);
      padding-left: var(--uui-size-space-3);
    }
    .error {
      color: var(--uui-color-danger);
    }
    .ok {
      color: var(--uui-color-positive, inherit);
    }
    .list {
      margin: var(--uui-size-space-3) 0 0;
      padding-left: 1.2rem;
      display: grid;
      gap: 0.35rem;
    }
    .linkish {
      appearance: none;
      border: 0;
      background: transparent;
      color: var(--uui-color-interactive);
      cursor: pointer;
      font: inherit;
      padding: 0;
      text-align: left;
      text-decoration: underline;
    }
  `;
}

export default UmbfyEmEnvironmentDetailsModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-environment-details-modal": UmbfyEmEnvironmentDetailsModalElement;
  }
}
