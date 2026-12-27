import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import {
  abbreviateFingerprint,
  captureSnapshot,
  createEnvironment,
  deleteEnvironment,
  describeConnectionStatus,
  fetchEnvironments,
  fetchLatestSnapshot,
  fetchSnapshotDetail,
  fetchSnapshotHistory,
  testConnection,
  updateEnvironment,
  type ConnectionProbeDto,
  type EnvironmentDto,
  type EnvironmentUpsertDto,
  type SnapshotDetailDto,
  type SnapshotSummaryDto,
} from "../api/environments.api.js";
import { UMBFY_EM_ENVIRONMENT_FORM_MODAL } from "../modals/environment-form.modal.token.js";
import { UMBFY_EM_CONNECT_ENVIRONMENT_MODAL } from "../modals/connect-environment.modal.token.js";
import { UMBFY_EM_ENVIRONMENT_DETAILS_MODAL } from "../modals/environment-details.modal.token.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/status-badge.element.js";
import {
  acknowledgeFinding,
  checkDrift,
  fetchDriftEvents,
  fetchDriftFindings,
  fetchDriftSummary,
  setBaseline,
  type DriftEventDto,
  type DriftFindingDto,
  type DriftSummaryDto,
} from "../api/drift.api.js";
import {
  fetchDiagnostics,
  DIAGNOSTIC_CHECK_KEYS,
  type EnvironmentDiagnosticsDto,
} from "../api/diagnostics.api.js";
import {
  listCredentials,
  rotateCredential,
  revokeCredential,
  type CredentialMetadataDto,
  type CredentialRotationDto,
} from "../api/credentials.api.js";

@customElement("umbfy-environment-manager-environments")
export class UmbfyEnvironmentManagerEnvironmentsElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = false;
  @state() private _items: EnvironmentDto[] = [];
  @state() private _showForm = false;
  @state() private _editing: EnvironmentDto | null = null;
  @state() private _saving = false;
  @state() private _probe: ConnectionProbeDto | null = null;
  @state() private _formError = "";
  @state() private _name = "";
  @state() private _type = "Development";
  @state() private _endpoint = "";
  @state() private _authenticationType = "ApiKey";
  @state() private _expectedRemoteIdentity = "";
  @state() private _apiKey = "";
  @state() private _isEnabled = true;
  @state() private _latestByEnv: Record<string, SnapshotDetailDto | null> = {};
  @state() private _capturingId: string | null = null;
  @state() private _historyEnvId: string | null = null;
  @state() private _history: SnapshotSummaryDto[] = [];
  @state() private _detail: SnapshotDetailDto | null = null;
  @state() private _kindFilter = "";
  @state() private _snapshotError = "";
  @state() private _driftByEnv: Record<string, DriftSummaryDto | null> = {};
  @state() private _driftEnvId: string | null = null;
  @state() private _driftFindings: DriftFindingDto[] = [];
  @state() private _driftEvents: DriftEventDto[] = [];
  @state() private _driftBusyId: string | null = null;
  @state() private _selectedFinding: DriftFindingDto | null = null;
  @state() private _findingStatusFilter = "Active";
  @state() private _diagnosticsEnvId: string | null = null;
  @state() private _diagnostics?: EnvironmentDiagnosticsDto;
  @state() private _diagnosticsLoading = false;
  @state() private _diagnosticsError = "";
  @state() private _credentialsEnvId: string | null = null;
  @state() private _credentials: CredentialMetadataDto[] = [];
  @state() private _credentialsLoading = false;
  @state() private _credentialsError = "";
  @state() private _rotatedSecret?: CredentialRotationDto;
  @state() private _credBusy = false;

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(run: (getConfig: () => Promise<{ base?: string; token: () => Promise<string | undefined> }>) => Promise<T>): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }
    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    this._loading = true;
    this._error = false;
    try {
      const result = await this.#withAuth((getConfig) => fetchEnvironments(getConfig, this.#abort?.signal));
      this._items = result.items;
      const latest: Record<string, SnapshotDetailDto | null> = {};
      const drift: Record<string, DriftSummaryDto | null> = {};
      await Promise.all(
        result.items.map(async (item) => {
          try {
            latest[item.id] = await this.#withAuth((getConfig) => fetchLatestSnapshot(getConfig, item.id, this.#abort?.signal));
          } catch {
            latest[item.id] = null;
          }
          try {
            drift[item.id] = await this.#withAuth((getConfig) => fetchDriftSummary(getConfig, item.id, this.#abort?.signal));
          } catch {
            drift[item.id] = null;
          }
        }),
      );
      this._latestByEnv = latest;
      this._driftByEnv = drift;
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }
      this._error = true;
      this._items = [];
    } finally {
      this._loading = false;
    }
  }

  /** Primary path: one pasted pairing code registers and tests a peer. */
  async #openConnect(mode: "paste" | "share" = "paste"): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_CONNECT_ENVIRONMENT_MODAL, { data: { mode } });
    } catch {
      /* cancelled */
    }

    await this.#load();
  }

  async #openCreate(): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_FORM_MODAL, {
        data: { mode: "create" },
      });
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  async #openEdit(item: EnvironmentDto): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_FORM_MODAL, {
        data: { mode: "edit", environment: item },
      });
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  async #openDetails(item: EnvironmentDto, tab?: "overview" | "connection" | "snapshots" | "drift" | "diagnostics"): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_ENVIRONMENT_DETAILS_MODAL, {
        data: { environment: item, initialTab: tab },
      });
      await this.#load();
    } catch {
      /* cancelled */
    }
  }

  async #runMenuAction(item: EnvironmentDto, action: string): Promise<void> {
    switch (action) {
      case "details":
        await this.#openDetails(item);
        break;
      case "edit":
        await this.#openEdit(item);
        break;
      case "test":
        await this.#test(item);
        break;
      case "capture":
        if (!this.#canCapture(item)) {
          this._snapshotError = this.localize.term("environmentManager_snapshotNone");
          return;
        }
        await this.#capture(item);
        break;
      case "baseline":
        await this.#setBaseline(item);
        break;
      case "drift":
        await this.#checkDrift(item);
        break;
      case "view-drift":
        await this.#openDrift(item);
        break;
      case "history":
        await this.#openHistory(item);
        break;
      case "diagnostics":
        await this.#openDiagnostics(item);
        break;
      case "credentials":
        await this.#openCredentials(item);
        break;
      case "compare":
        window.location.href = `${UMBFY_EM_SECTION_PATH}/view/sync-deploy`;
        break;
      case "activity":
        window.location.href = `${UMBFY_EM_SECTION_PATH}/view/activity`;
        break;
      case "remove":
        await this.#remove(item);
        break;
      default:
        break;
    }
  }

  #closeForm(): void {
    this._showForm = false;
    this._editing = null;
    this._formError = "";
  }

  #body(): EnvironmentUpsertDto {
    const body: EnvironmentUpsertDto = {
      name: this._name.trim(),
      type: this._type,
      endpoint: this._endpoint.trim() || undefined,
      isEnabled: this._isEnabled,
      authenticationType: this._authenticationType,
      expectedRemoteIdentity: this._expectedRemoteIdentity.trim() || undefined,
    };
    if (this._apiKey.trim()) {
      body.apiKey = this._apiKey.trim();
    }
    return body;
  }

  async #save(): Promise<void> {
    this._saving = true;
    this._formError = "";
    try {
      if (this._editing) {
        await this.#withAuth((getConfig) => updateEnvironment(getConfig, this._editing!.id, this.#body()));
      } else {
        await this.#withAuth((getConfig) => createEnvironment(getConfig, this.#body()));
      }
      this.#closeForm();
      await this.#load();
    } catch {
      this._formError = this.localize.term("environmentManager_formError");
    } finally {
      this._saving = false;
    }
  }

  async #remove(item: EnvironmentDto): Promise<void> {
    if (!globalThis.confirm(this.localize.term("environmentManager_confirmDelete"))) {
      return;
    }
    try {
      await this.#withAuth((getConfig) => deleteEnvironment(getConfig, item.id));
      await this.#load();
    } catch {
      this._error = true;
    }
  }

  async #test(item: EnvironmentDto): Promise<void> {
    this._probe = null;
    try {
      this._probe = await this.#withAuth((getConfig) => testConnection(getConfig, item.id));
      await this.#load();
    } catch {
      this._probe = {
        status: "Unavailable",
        detail: this.localize.term("environmentManager_probeFailed"),
        healthChecks: [],
        capabilities: [],
        checkedUtc: new Date().toISOString(),
      };
    }
  }

  #canCapture(item: EnvironmentDto): boolean {
    const caps = item.discoveredCapabilities ?? [];
    const healthy = item.connectionStatus === "Healthy" || item.connectionStatus === "Degraded" || item.type === "Local";
    return healthy && (caps.length === 0 || caps.includes("Snapshot") || item.type === "Local" || !item.endpoint);
  }

  async #capture(item: EnvironmentDto): Promise<void> {
    this._capturingId = item.id;
    this._snapshotError = "";
    try {
      const snapshot = await this.#withAuth((getConfig) => captureSnapshot(getConfig, item.id));
      this._latestByEnv = { ...this._latestByEnv, [item.id]: snapshot };
      this._detail = snapshot;
      this._kindFilter = "";
    } catch {
      this._snapshotError = this.localize.term("environmentManager_snapshotCaptureFailed");
    } finally {
      this._capturingId = null;
    }
  }

  async #openHistory(item: EnvironmentDto): Promise<void> {
    this._historyEnvId = item.id;
    this._detail = null;
    this._kindFilter = "";
    try {
      const history = await this.#withAuth((getConfig) => fetchSnapshotHistory(getConfig, item.id));
      this._history = history.items;
    } catch {
      this._history = [];
    }
  }

  async #openDetail(environmentId: string, snapshotId: string): Promise<void> {
    try {
      this._detail = await this.#withAuth((getConfig) => fetchSnapshotDetail(getConfig, environmentId, snapshotId, false));
      this._kindFilter = "";
    } catch {
      this._detail = null;
    }
  }

  #closeHistory(): void {
    this._historyEnvId = null;
    this._history = [];
  }

  #closeDetail(): void {
    this._detail = null;
    this._kindFilter = "";
  }

  async #setBaseline(item: EnvironmentDto): Promise<void> {
    const latest = this._latestByEnv[item.id];
    if (!latest || latest.status !== "Completed") {
      this._snapshotError = this.localize.term("environmentManager_snapshotNone");
      return;
    }
    if (this._driftByEnv[item.id]?.baselineSnapshotId && !confirm(this.localize.term("environmentManager_driftBaselineConfirm"))) {
      return;
    }
    this._driftBusyId = item.id;
    try {
      await this.#withAuth((getConfig) => setBaseline(getConfig, item.id, latest.snapshotId, "Set from Environments UI"));
      this._driftByEnv = {
        ...this._driftByEnv,
        [item.id]: await this.#withAuth((getConfig) => fetchDriftSummary(getConfig, item.id)),
      };
    } catch (err) {
      this._snapshotError = err instanceof Error ? err.message : this.localize.term("environmentManager_driftFailed");
    } finally {
      this._driftBusyId = null;
    }
  }

  async #checkDrift(item: EnvironmentDto): Promise<void> {
    this._driftBusyId = item.id;
    this._snapshotError = "";
    try {
      await this.#withAuth((getConfig) => checkDrift(getConfig, item.id));
      this._driftByEnv = {
        ...this._driftByEnv,
        [item.id]: await this.#withAuth((getConfig) => fetchDriftSummary(getConfig, item.id)),
      };
      if (this._driftEnvId === item.id) {
        await this.#openDrift(item);
      }
    } catch (err) {
      this._snapshotError = err instanceof Error ? err.message : this.localize.term("environmentManager_driftFailed");
    } finally {
      this._driftBusyId = null;
    }
  }

  async #openDrift(item: EnvironmentDto): Promise<void> {
    this._driftEnvId = item.id;
    this._selectedFinding = null;
    try {
      const [findings, events] = await Promise.all([
        this.#withAuth((getConfig) =>
          fetchDriftFindings(getConfig, item.id, { status: this._findingStatusFilter === "All" ? undefined : this._findingStatusFilter }),
        ),
        this.#withAuth((getConfig) => fetchDriftEvents(getConfig, item.id)),
      ]);
      this._driftFindings = findings.items;
      this._driftEvents = events.items;
    } catch {
      this._driftFindings = [];
      this._driftEvents = [];
    }
  }

  #closeDrift(): void {
    this._driftEnvId = null;
    this._driftFindings = [];
    this._driftEvents = [];
    this._selectedFinding = null;
  }

  async #openDiagnostics(item: EnvironmentDto): Promise<void> {
    this._diagnosticsEnvId = item.id;
    this._diagnostics = undefined;
    this._diagnosticsError = "";
    this._diagnosticsLoading = true;
    try {
      this._diagnostics = await this.#withAuth((getConfig) => fetchDiagnostics(getConfig, item.id));
    } catch {
      this._diagnosticsError = this.localize.term("environmentManager_diagnosticsError");
    } finally {
      this._diagnosticsLoading = false;
    }
  }

  #closeDiagnostics(): void {
    this._diagnosticsEnvId = null;
    this._diagnostics = undefined;
    this._diagnosticsError = "";
  }

  async #openCredentials(item: EnvironmentDto): Promise<void> {
    this._credentialsEnvId = item.id;
    this._rotatedSecret = undefined;
    this._credentialsError = "";
    this._credentialsLoading = true;
    try {
      this._credentials = await this.#withAuth((getConfig) => listCredentials(getConfig, item.id));
    } catch {
      this._credentials = [];
      this._credentialsError = this.localize.term("environmentManager_credentialsError");
    } finally {
      this._credentialsLoading = false;
    }
  }

  #closeCredentials(): void {
    this._credentialsEnvId = null;
    this._credentials = [];
    this._rotatedSecret = undefined;
    this._credentialsError = "";
  }

  async #rotate(envId: string): Promise<void> {
    this._credBusy = true;
    this._credentialsError = "";
    try {
      this._rotatedSecret = await this.#withAuth((getConfig) => rotateCredential(getConfig, envId));
      this._credentials = await this.#withAuth((getConfig) => listCredentials(getConfig, envId));
    } catch (err) {
      this._credentialsError = err instanceof Error ? err.message : this.localize.term("environmentManager_credentialsError");
    } finally {
      this._credBusy = false;
    }
  }

  async #revoke(envId: string): Promise<void> {
    if (!globalThis.confirm(this.localize.term("environmentManager_credentialsRevokeConfirm"))) {
      return;
    }
    this._credBusy = true;
    this._credentialsError = "";
    try {
      await this.#withAuth((getConfig) => revokeCredential(getConfig, envId));
      this._rotatedSecret = undefined;
      this._credentials = await this.#withAuth((getConfig) => listCredentials(getConfig, envId));
    } catch (err) {
      this._credentialsError = err instanceof Error ? err.message : this.localize.term("environmentManager_credentialsError");
    } finally {
      this._credBusy = false;
    }
  }

  async #acknowledge(finding: DriftFindingDto): Promise<void> {
    try {
      await this.#withAuth((getConfig) => acknowledgeFinding(getConfig, finding.id));
      if (this._driftEnvId) {
        const env = this._items.find((i) => i.id === this._driftEnvId);
        if (env) await this.#openDrift(env);
      }
    } catch (err) {
      this._snapshotError = err instanceof Error ? err.message : this.localize.term("environmentManager_driftFailed");
    }
  }

  #filteredItems(): SnapshotDetailDto["items"] {
    if (!this._detail) {
      return [];
    }
    if (!this._kindFilter) {
      return this._detail.items;
    }
    return this._detail.items.filter((i) => i.kind === this._kindFilter);
  }

  #kinds(): string[] {
    if (!this._detail) {
      return [];
    }
    return [...new Set(this._detail.items.map((i) => i.kind))].sort();
  }

  override render() {
    return html`
      <section class="environment-manager-page">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_environmentsTitle")}
          subtitle=${this.localize.term("environmentManager_environmentsSubtitle")}
        >
          <div slot="actions">
            <uui-button
              look="outline"
              label=${this.localize.term("environmentManager_shareThisEnvironment")}
              @click=${() => void this.#openConnect("share")}
            ></uui-button>
            <uui-button
              look="primary"
              label=${this.localize.term("environmentManager_connectEnvironment")}
              @click=${() => this.#openConnect("paste")}
            ></uui-button>
          </div>
        </umbfy-em-page-header>

        ${this._probe
          ? html`
              <div class="probe" data-status=${this._probe.status}>
                <strong>${describeConnectionStatus(this._probe.status)}</strong>
                <p>${this._probe.detail}</p>
                ${this._probe.remoteIdentity
                  ? html`<p>${this.localize.term("environmentManager_remoteIdentity")}: ${this._probe.remoteIdentity}</p>`
                  : nothing}
                ${this._probe.umbracoVersion
                  ? html`<p>Umbraco ${this._probe.umbracoVersion}${this._probe.packageVersion ? ` · Environment Manager ${this._probe.packageVersion}` : ""}</p>`
                  : nothing}
                ${this._probe.capabilities?.length
                  ? html`<p>${this.localize.term("environmentManager_capabilities")}: ${this._probe.capabilities.join(", ")}</p>`
                  : nothing}
              </div>
            `
          : nothing}

        ${this._snapshotError ? html`<p class="error">${this._snapshotError}</p>` : nothing}
        ${this._showForm ? this.#renderForm() : nothing}
        ${this._historyEnvId ? this.#renderHistory() : nothing}
        ${this._detail ? this.#renderDetail() : nothing}
        ${this._driftEnvId ? this.#renderDrift() : nothing}
        ${this._diagnosticsEnvId ? this.#renderDiagnostics() : nothing}
        ${this._credentialsEnvId ? this.#renderCredentials() : nothing}

        ${this._loading
          ? html`<p class="muted">${this.localize.term("environmentManager_environmentsLoading")}</p>`
          : this._error
            ? html`<p class="muted">${this.localize.term("environmentManager_environmentsError")}</p>`
            : this._items.length === 0
              ? html`
                  <div class="empty">
                    <strong>${this.localize.term("environmentManager_environmentsEmpty")}</strong>
                    <p>${this.localize.term("environmentManager_environmentsEmptyDetail")}</p>
                  </div>
                `
              : html`
                  <div class="table-wrap desktop-only">
                    <table class="env-table">
                      <thead>
                        <tr>
                          <th>Environment</th>
                          <th>Type</th>
                          <th>Connection</th>
                          <th>Umbraco</th>
                          <th>Snapshot</th>
                          <th>Drift</th>
                          <th>Actions</th>
                        </tr>
                      </thead>
                      <tbody>
                        ${repeat(
                          this._items,
                          (item) => item.id,
                          (item) => this.#renderEnvironmentRow(item),
                        )}
                      </tbody>
                    </table>
                  </div>
                  <ul class="mobile-cards">
                    ${repeat(
                      this._items,
                      (item) => item.id,
                      (item) => this.#renderEnvironmentCard(item),
                    )}
                  </ul>
                  ${this._items.length === 1
                    ? html`
                        <div class="next-step" data-testid="environments-next-step">
                          <strong>${this.localize.term("environmentManager_environmentsOnlyLocalTitle")}</strong>
                          <p>${this.localize.term("environmentManager_environmentsOnlyLocalDetail")}</p>
                          <uui-button
                            look="primary"
                            label=${this.localize.term("environmentManager_connectEnvironment")}
                            @click=${() => this.#openConnect("paste")}
                          ></uui-button>
                          <p class="next-step-alt">
                            ${this.localize.term("environmentManager_environmentsPairingHint")}
                            <button type="button" class="linklike" @click=${() => void this.#openCreate()}>
                              ${this.localize.term("environmentManager_addEnvironment")}
                            </button>
                          </p>
                        </div>
                      `
                    : nothing}
                `}
      </section>
    `;
  }

  #snapshotLabel(item: EnvironmentDto): string {
    const latest = this._latestByEnv[item.id];
    if (!latest) return "None";
    return `${latest.status} · ${latest.itemCount}`;
  }

  #driftLabel(item: EnvironmentDto): string {
    const drift = this._driftByEnv[item.id];
    if (!drift?.baselineSnapshotId) return "No baseline";
    return `${drift.status}${drift.active ? ` · ${drift.active}` : ""}`;
  }

  #menu(item: EnvironmentDto) {
    return html`
      <select
        class="action-menu"
        aria-label=${`Actions for ${item.name}`}
        @change=${(e: Event) => {
          const el = e.target as HTMLSelectElement;
          const value = el.value;
          el.value = "";
          if (value) void this.#runMenuAction(item, value);
        }}
      >
        <option value="">Actions…</option>
        <optgroup label="Inspect">
          <option value="details">View details</option>
          <option value="history">Snapshots</option>
          <option value="activity">View activity</option>
          <option value="diagnostics">Diagnostics</option>
        </optgroup>
        <optgroup label="Check">
          <option value="test">Test connection</option>
          <option value="drift">Check drift</option>
          <option value="view-drift">View drift</option>
          <option value="compare">Compare</option>
        </optgroup>
        <optgroup label="Capture">
          <option value="capture">Capture snapshot</option>
          <option value="baseline">Set baseline</option>
        </optgroup>
        <optgroup label="Manage">
          <option value="edit">Edit</option>
          <option value="credentials">Credentials</option>
          <option value="remove">Remove</option>
        </optgroup>
      </select>
    `;
  }

  #renderEnvironmentRow(item: EnvironmentDto) {
    const latest = this._latestByEnv[item.id];
    const warnBaseline = latest && !this._driftByEnv[item.id]?.baselineSnapshotId;
    const busy =
      this._capturingId === item.id
        ? "Capturing…"
        : this._driftBusyId === item.id
          ? "Checking drift…"
          : "";
    return html`
      <tr>
        <td>
          <strong>${item.name}</strong>
          ${item.type.toLowerCase() === "local" ? html`<div class="meta">Local instance</div>` : nothing}
          ${warnBaseline ? html`<div class="meta warn">Set drift baseline</div>` : nothing}
          ${busy ? html`<div class="meta">${busy}</div>` : nothing}
        </td>
        <td>${item.type}</td>
        <td>
          <umbfy-em-status-badge
            status=${item.connectionStatus}
            label=${describeConnectionStatus(item.connectionStatus)}
          ></umbfy-em-status-badge>
        </td>
        <td>${item.detectedUmbracoVersion ?? "—"}</td>
        <td>${this.#snapshotLabel(item)}</td>
        <td>${this.#driftLabel(item)}</td>
        <td>
          <div class="row-actions">
            <uui-button look="secondary" compact label="Details" @click=${() => this.#openDetails(item)}></uui-button>
            ${this.#menu(item)}
          </div>
        </td>
      </tr>
    `;
  }

  #renderEnvironmentCard(item: EnvironmentDto) {
    return html`
      <li class="env-card">
        <div class="row">
          <div>
            <strong>${item.name}</strong>
            <div class="meta">
              <span>${item.type}</span>
              <span>${describeConnectionStatus(item.connectionStatus)}</span>
              <span>Umbraco ${item.detectedUmbracoVersion ?? "—"}</span>
              <span>Snapshot: ${this.#snapshotLabel(item)}</span>
              <span>Drift: ${this.#driftLabel(item)}</span>
            </div>
          </div>
          <div class="row-actions">
            <uui-button look="primary" compact label="Details" @click=${() => this.#openDetails(item)}></uui-button>
            ${this.#menu(item)}
          </div>
        </div>
      </li>
    `;
  }

  #renderDiagnostics() {
    const d = this._diagnostics;
    return html`
      <section class="panel">
        <header class="header">
          <h2>${this.localize.term("environmentManager_diagnosticsTitle")}</h2>
          <uui-button look="secondary" label=${this.localize.term("environmentManager_diagnosticsClose")} @click=${this.#closeDiagnostics}></uui-button>
        </header>
        ${this._diagnosticsLoading
          ? html`<p class="muted">${this.localize.term("environmentManager_diagnosticsLoading")}</p>`
          : this._diagnosticsError
            ? html`<p class="error">${this._diagnosticsError}</p>`
            : d
              ? html`
                  <ul class="diag-matrix">
                    ${DIAGNOSTIC_CHECK_KEYS.map((key) => {
                      const check = d[key];
                      return html`
                        <li>
                          <strong>${key}</strong>
                          <span>${check.available ? this.localize.term("environmentManager_diagnosticsAvailable") : this.localize.term("environmentManager_diagnosticsUnavailable")}</span>
                          <span>${check.status}</span>
                          ${check.message ? html`<span class="muted">${check.message}</span>` : nothing}
                        </li>
                      `;
                    })}
                  </ul>
                  ${d.discoveredCapabilities.length
                    ? html`<p>${this.localize.term("environmentManager_diagnosticsCapabilities")}: ${d.discoveredCapabilities.join(", ")}</p>`
                    : nothing}
                  ${d.localCapabilities.length
                    ? html`<p>${this.localize.term("environmentManager_diagnosticsLocalCapabilities")}: ${d.localCapabilities.join(", ")}</p>`
                    : nothing}
                `
              : nothing}
      </section>
    `;
  }

  #renderCredentials() {
    const envId = this._credentialsEnvId!;
    return html`
      <section class="panel">
        <header class="header">
          <h2>${this.localize.term("environmentManager_credentialsTitle")}</h2>
          <uui-button look="secondary" label=${this.localize.term("environmentManager_credentialsClose")} @click=${this.#closeCredentials}></uui-button>
        </header>
        ${this._rotatedSecret
          ? html`
              <div class="secret-once" role="dialog" aria-label=${this.localize.term("environmentManager_credentialsSecretOnce")}>
                <strong>${this.localize.term("environmentManager_credentialsSecretOnce")}</strong>
                <code>${this._rotatedSecret.plaintextSecret}</code>
                <p class="muted">${this.localize.term("environmentManager_credentialsReference")}: ${this._rotatedSecret.credentialReference}</p>
                <uui-button look="secondary" label=${this.localize.term("environmentManager_cancel")} @click=${() => (this._rotatedSecret = undefined)}></uui-button>
              </div>
            `
          : nothing}
        ${this._credentialsLoading
          ? html`<p class="muted">${this.localize.term("environmentManager_environmentsLoading")}</p>`
          : this._credentials.length === 0
            ? html`<p class="muted">${this.localize.term("environmentManager_credentialsEmpty")}</p>`
            : html`
                <ul>
                  ${this._credentials.map(
                    (c) => html`
                      <li>
                        <div class="meta">
                          <span>${this.localize.term("environmentManager_credentialsReference")}: ${c.credentialReference}</span>
                          <span>${c.authenticationType}</span>
                          <span>${this.localize.term("environmentManager_credentialsCreated")}: ${c.createdUtc}</span>
                          ${c.lastUsedUtc
                            ? html`<span>${this.localize.term("environmentManager_credentialsLastUsed")}: ${c.lastUsedUtc}</span>`
                            : nothing}
                          <span>${this.localize.term("environmentManager_credentialsScopes")}: ${c.scopes.join(", ")}</span>
                          ${c.revoked ? html`<span class="error">${this.localize.term("environmentManager_credentialsRevoked")}</span>` : nothing}
                        </div>
                      </li>
                    `,
                  )}
                </ul>
              `}
        ${this._credentialsError ? html`<p class="error">${this._credentialsError}</p>` : nothing}
        <div class="form-actions">
          <uui-button
            look="primary"
            .disabled=${this._credBusy}
            label=${this._credBusy ? this.localize.term("environmentManager_credentialsBusy") : this.localize.term("environmentManager_credentialsRotate")}
            @click=${() => this.#rotate(envId)}
          ></uui-button>
          <uui-button
            look="danger"
            .disabled=${this._credBusy}
            label=${this.localize.term("environmentManager_credentialsRevoke")}
            @click=${() => this.#revoke(envId)}
          ></uui-button>
        </div>
      </section>
    `;
  }

  #renderDrift() {
    return html`
      <section class="panel">
        <header class="header">
          <div>
            <h2>${this.localize.term("environmentManager_driftTitle")}</h2>
            <p class="muted">${this.localize.term("environmentManager_driftReadOnly")}</p>
          </div>
          <uui-button look="secondary" label=${this.localize.term("environmentManager_cancel")} @click=${this.#closeDrift}></uui-button>
        </header>
        <label>
          <span>Status filter</span>
          <select
            .value=${this._findingStatusFilter}
            @change=${(e: Event) => {
              this._findingStatusFilter = (e.target as HTMLSelectElement).value;
              const env = this._items.find((i) => i.id === this._driftEnvId);
              if (env) void this.#openDrift(env);
            }}
          >
            <option value="Active">Active</option>
            <option value="Acknowledged">Acknowledged</option>
            <option value="Resolved">Resolved</option>
            <option value="All">All</option>
          </select>
        </label>
        <div class="split">
          <ul class="items">
            ${repeat(
              this._driftFindings,
              (f) => f.id,
              (f) => html`
                <li>
                  <button type="button" @click=${() => (this._selectedFinding = f)}>
                    <strong>${f.severity} · ${f.status}</strong>
                    <span>${f.kind} · ${f.name} · ${f.differenceState}</span>
                  </button>
                  ${f.status === "Active"
                    ? html`<uui-button look="secondary" label=${this.localize.term("environmentManager_driftAcknowledge")} @click=${() => this.#acknowledge(f)}></uui-button>`
                    : nothing}
                </li>
              `,
            )}
          </ul>
          <aside>
            ${this._selectedFinding
              ? html`
                  <h3>${this._selectedFinding.name}</h3>
                  <p>${this._selectedFinding.kind} · ${this._selectedFinding.differenceState} · ${this._selectedFinding.severity}</p>
                  <p>First: ${this._selectedFinding.firstDetectedUtc}</p>
                  <p>Last: ${this._selectedFinding.lastDetectedUtc}</p>
                  ${this._selectedFinding.resolvedUtc ? html`<p>Resolved: ${this._selectedFinding.resolvedUtc}</p>` : nothing}
                  ${this._selectedFinding.fieldDifferences.map(
                    (field) => html`
                      <p>
                        <code>${field.path}</code><br />
                        ${this.localize.term("environmentManager_driftExpected")}: <code>${field.sourceValue ?? "null"}</code><br />
                        ${this.localize.term("environmentManager_driftCurrent")}: <code>${field.targetValue ?? "null"}</code>
                      </p>
                    `,
                  )}
                `
              : html`<p class="muted">Select a finding</p>`}
            <h3>${this.localize.term("environmentManager_driftTimeline")}</h3>
            <ul>
              ${repeat(
                this._driftEvents,
                (e) => e.id,
                (e) => html`<li><strong>${e.kind}</strong> · ${e.occurredUtc}<br /><span class="muted">${e.detail ?? ""}</span></li>`,
              )}
            </ul>
          </aside>
        </div>
      </section>
    `;
  }

  #renderHistory() {
    return html`
      <section class="panel">
        <header class="header">
          <h2>${this.localize.term("environmentManager_snapshotHistory")}</h2>
          <uui-button look="secondary" label=${this.localize.term("environmentManager_cancel")} @click=${this.#closeHistory}></uui-button>
        </header>
        ${this._history.length === 0
          ? html`<p class="muted">${this.localize.term("environmentManager_snapshotNone")}</p>`
          : html`
              <ul>
                ${repeat(
                  this._history,
                  (s) => s.snapshotId,
                  (s) => html`
                    <li>
                      <div class="row">
                        <div class="meta">
                          <span>${s.status} · ${s.capturedUtc}</span>
                          <span>${s.itemCount} items · schema v${s.schemaVersion}</span>
                          <span>${abbreviateFingerprint(s.stateFingerprint, 12)}</span>
                        </div>
                        <uui-button
                          look="secondary"
                          label=${this.localize.term("environmentManager_viewSnapshot")}
                          @click=${() => this.#openDetail(s.environmentId, s.snapshotId)}
                        ></uui-button>
                      </div>
                    </li>
                  `,
                )}
              </ul>
            `}
      </section>
    `;
  }

  #renderDetail() {
    const detail = this._detail!;
    const items = this.#filteredItems();
    return html`
      <section class="panel">
        <header class="header">
          <div>
            <h2>${this.localize.term("environmentManager_snapshotDetail")}</h2>
            <p class="muted">${detail.status} · ${detail.capturedUtc} · ${abbreviateFingerprint(detail.stateFingerprint, 16)}</p>
          </div>
          <uui-button look="secondary" label=${this.localize.term("environmentManager_cancel")} @click=${this.#closeDetail}></uui-button>
        </header>
        <label>
          <span>${this.localize.term("environmentManager_snapshotFilterAll")}</span>
          <select .value=${this._kindFilter} @change=${(e: Event) => (this._kindFilter = (e.target as HTMLSelectElement).value)}>
            <option value="">${this.localize.term("environmentManager_snapshotFilterAll")}</option>
            ${this.#kinds().map((kind) => html`<option value=${kind}>${kind}</option>`)}
          </select>
        </label>
        <ul class="items">
          ${repeat(
            items,
            (i) => `${i.kind}:${i.stableKey}`,
            (i) => html`
              <li>
                <strong>${i.displayName}</strong>
                <div class="meta">
                  <span>${i.kind}</span>
                  <span>${i.stableKey}</span>
                  <span>${abbreviateFingerprint(i.fingerprint, 12)}</span>
                </div>
              </li>
            `,
          )}
        </ul>
      </section>
    `;
  }

  #renderForm() {
    return html`
      <form class="form" @submit=${(e: Event) => { e.preventDefault(); void this.#save(); }}>
        <h2>${this._editing ? this.localize.term("environmentManager_editEnvironment") : this.localize.term("environmentManager_addEnvironment")}</h2>
        <label>
          <span>${this.localize.term("environmentManager_name")}</span>
          <uui-input .value=${this._name} @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)} required></uui-input>
        </label>
        <label>
          <span>${this.localize.term("environmentManager_type")}</span>
          <select .value=${this._type} @change=${(e: Event) => (this._type = (e.target as HTMLSelectElement).value)}>
            <option>Local</option>
            <option>Development</option>
            <option>Testing</option>
            <option>Staging</option>
            <option>Production</option>
            <option>Custom</option>
          </select>
        </label>
        <label>
          <span>${this.localize.term("environmentManager_endpoint")}</span>
          <uui-input .value=${this._endpoint} @input=${(e: Event) => (this._endpoint = (e.target as HTMLInputElement).value)} placeholder="https://cms.example.com"></uui-input>
        </label>
        <label>
          <span>${this.localize.term("environmentManager_authentication")}</span>
          <select .value=${this._authenticationType} @change=${(e: Event) => (this._authenticationType = (e.target as HTMLSelectElement).value)}>
            <option value="None">None</option>
            <option value="ApiKey">ApiKey</option>
          </select>
        </label>
        <label>
          <span>${this.localize.term("environmentManager_expectedIdentity")}</span>
          <uui-input .value=${this._expectedRemoteIdentity} @input=${(e: Event) => (this._expectedRemoteIdentity = (e.target as HTMLInputElement).value)} placeholder="ENV-STAGING-001"></uui-input>
        </label>
        <label>
          <span>${this.localize.term("environmentManager_apiKey")}</span>
          <uui-input
            type="password"
            .value=${this._apiKey}
            @input=${(e: Event) => (this._apiKey = (e.target as HTMLInputElement).value)}
            placeholder=${this._editing?.hasCredential ? this.localize.term("environmentManager_apiKeyKeep") : ""}
          ></uui-input>
        </label>
        <label class="check">
          <input type="checkbox" .checked=${this._isEnabled} @change=${(e: Event) => (this._isEnabled = (e.target as HTMLInputElement).checked)} />
          <span>${this.localize.term("environmentManager_enabled")}</span>
        </label>
        ${this._formError ? html`<p class="error">${this._formError}</p>` : nothing}
        <div class="form-actions">
          <uui-button type="submit" look="primary" .disabled=${this._saving} label=${this.localize.term("environmentManager_save")}></uui-button>
          <uui-button type="button" look="secondary" label=${this.localize.term("environmentManager_cancel")} @click=${this.#closeForm}></uui-button>
        </div>
      </form>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
    :host {
      display: block;
    }
    .shell {
      max-width: 60rem;
      display: grid;
      gap: var(--uui-size-space-5);
    }
    .header {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }
    h1, h2 {
      margin: 0 0 var(--uui-size-space-2);
      font-size: var(--uui-type-h3-size);
    }
    p {
      margin: 0;
      line-height: 1.5;
      color: var(--uui-color-text-alt);
    }
    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    li {
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-4);
    }
    .row {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-4);
      align-items: flex-start;
    }
    .meta {
      margin-top: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      display: grid;
      gap: 0.15rem;
    }
    .actions {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    .table-wrap {
      overflow-x: auto;
      padding: var(--uui-size-space-3) var(--uui-size-space-5);
      border: 1px solid var(--uui-color-divider-standalone);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .env-table tbody tr:last-child td {
      border-bottom: 0;
    }
    .env-table {
      width: 100%;
      border-collapse: collapse;
    }
    .env-table th,
    .env-table td {
      text-align: left;
      padding: var(--uui-size-space-3) var(--uui-size-space-2);
      border-bottom: 1px solid var(--uui-color-border);
      vertical-align: top;
    }
    .env-table th {
      color: var(--uui-color-text-alt);
      font-size: 0.85rem;
    }
    .row-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      align-items: center;
    }
    .action-menu {
      min-height: 2rem;
      max-width: 10rem;
    }
    .meta.warn {
      color: var(--uui-color-warning-contrast, inherit);
    }
    .mobile-cards {
      display: none;
    }
    @media (max-width: 900px) {
      .desktop-only {
        display: none;
      }
      .mobile-cards {
        display: grid;
      }
      .env-card {
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-3);
      }
    }
    .snapshot-panel {
      margin-top: var(--uui-size-space-3);
      padding-top: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-border);
      display: grid;
      gap: var(--uui-size-space-1);
    }
    .panel {
      display: grid;
      gap: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-border);
      border-bottom: 1px solid var(--uui-color-border);
      padding: var(--uui-size-space-4) 0;
    }
    .items li {
      padding-bottom: var(--uui-size-space-2);
    }
    .split {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: var(--uui-size-space-4);
    }
    @media (max-width: 900px) {
      .split {
        grid-template-columns: 1fr;
      }
    }
    .form {
      display: grid;
      gap: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-border);
      border-bottom: 1px solid var(--uui-color-border);
      padding: var(--uui-size-space-4) 0;
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    label.check {
      grid-auto-flow: column;
      justify-content: start;
      align-items: center;
    }
    select {
      min-height: 2.5rem;
      padding: 0.4rem 0.6rem;
    }
    .form-actions {
      display: flex;
      gap: var(--uui-size-space-2);
    }
    .probe {
      padding: var(--uui-size-space-3) 0;
      border-top: 1px solid var(--uui-color-border);
      border-bottom: 1px solid var(--uui-color-border);
      display: grid;
      gap: var(--uui-size-space-1);
    }
    .error {
      color: var(--uui-color-danger);
    }
    .empty {
      display: grid;
      gap: var(--uui-size-space-2);
    }

    /* The list is never empty — the local instance registers itself — so the only state a new
       install ever sees is one row and no hint that connecting a second site is the next move. */
    .next-step {
      display: grid;
      justify-items: start;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-5);
      padding: var(--uui-size-space-5);
      border: 1px solid var(--uui-color-divider-standalone);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }

    .next-step p {
      margin: 0;
      color: var(--uui-color-text-alt);
      max-width: 70ch;
    }

    .next-step-alt {
      font-size: var(--uui-type-small-size);
    }

    .linklike {
      all: unset;
      cursor: pointer;
      color: var(--uui-color-interactive, inherit);
      text-decoration: underline;
    }

    .linklike:focus-visible {
      outline: 2px solid var(--uui-color-focus, currentColor);
      outline-offset: 2px;
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .diag-matrix {
      display: grid;
      gap: var(--uui-size-space-2);
    }
    .diag-matrix li {
      display: grid;
      gap: 0.1rem;
      grid-template-columns: 8rem 1fr;
      border-bottom: 1px solid var(--uui-color-border);
      padding-bottom: var(--uui-size-space-2);
    }
    .secret-once {
      display: grid;
      gap: var(--uui-size-space-2);
      border-left: 3px solid var(--uui-color-warning, var(--uui-color-border-emphasis));
      padding-left: var(--uui-size-space-4);
      margin-bottom: var(--uui-size-space-3);
    }
    .secret-once code {
      word-break: break-all;
      font-family: var(--uui-font-family-monospace);
    }
  `,
  ];
}

export default UmbfyEnvironmentManagerEnvironmentsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-environments": UmbfyEnvironmentManagerEnvironmentsElement;
  }
}
