import { css, html, nothing, customElement, state, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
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
      await Promise.all(
        result.items.map(async (item) => {
          try {
            latest[item.id] = await this.#withAuth((getConfig) => fetchLatestSnapshot(getConfig, item.id, this.#abort?.signal));
          } catch {
            latest[item.id] = null;
          }
        }),
      );
      this._latestByEnv = latest;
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

  #openCreate(): void {
    this._editing = null;
    this._name = "";
    this._type = "Development";
    this._endpoint = "";
    this._authenticationType = "ApiKey";
    this._expectedRemoteIdentity = "";
    this._apiKey = "";
    this._isEnabled = true;
    this._formError = "";
    this._probe = null;
    this._showForm = true;
  }

  #openEdit(item: EnvironmentDto): void {
    this._editing = item;
    this._name = item.name;
    this._type = item.type;
    this._endpoint = item.endpoint ?? "";
    this._authenticationType = item.authenticationType || "None";
    this._expectedRemoteIdentity = item.expectedRemoteIdentity ?? "";
    this._apiKey = "";
    this._isEnabled = item.isEnabled;
    this._formError = "";
    this._probe = null;
    this._showForm = true;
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
      <section class="shell">
        <header class="header">
          <div>
            <h1>${this.localize.term("environmentManager_environmentsTitle")}</h1>
            <p>${this.localize.term("environmentManager_environmentsSubtitle")}</p>
          </div>
          <uui-button look="primary" label=${this.localize.term("environmentManager_addEnvironment")} @click=${this.#openCreate}></uui-button>
        </header>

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
                  <ul>
                    ${repeat(
                      this._items,
                      (item) => item.id,
                      (item) => this.#renderEnvironment(item),
                    )}
                  </ul>
                `}
      </section>
    `;
  }

  #renderEnvironment(item: EnvironmentDto) {
    const latest = this._latestByEnv[item.id];
    const capturing = this._capturingId === item.id;
    return html`
      <li>
        <div class="row">
          <div>
            <strong>${item.name}</strong>
            <div class="meta">
              <span>${item.type}${item.isProduction ? ` · ${this.localize.term("environmentManager_production")}` : ""}</span>
              ${item.endpoint ? html`<span>${item.endpoint}</span>` : nothing}
              <span>${describeConnectionStatus(item.connectionStatus)}</span>
              ${item.detectedUmbracoVersion
                ? html`<span>Umbraco ${item.detectedUmbracoVersion}${item.detectedPackageVersion ? ` · EM ${item.detectedPackageVersion}` : ""}</span>`
                : nothing}
              ${item.verifiedRemoteIdentity
                ? html`<span>${this.localize.term("environmentManager_remoteIdentity")}: ${item.verifiedRemoteIdentity}</span>`
                : nothing}
              ${item.discoveredCapabilities?.length
                ? html`<span>${this.localize.term("environmentManager_capabilities")}: ${item.discoveredCapabilities.join(", ")}</span>`
                : nothing}
            </div>
            <div class="snapshot-panel">
              <strong>${this.localize.term("environmentManager_latestSnapshot")}</strong>
              ${latest
                ? html`
                    <div class="meta">
                      <span>${this.localize.term("environmentManager_snapshotStatus")}: ${latest.status}</span>
                      <span>${this.localize.term("environmentManager_snapshotCaptured")}: ${latest.capturedUtc}</span>
                      <span>${this.localize.term("environmentManager_snapshotItems")}: ${latest.itemCount}</span>
                      <span>${this.localize.term("environmentManager_snapshotSchema")}: v${latest.schemaVersion}</span>
                      <span>${this.localize.term("environmentManager_snapshotFingerprint")}: ${abbreviateFingerprint(latest.stateFingerprint)}</span>
                      ${latest.umbracoVersion ? html`<span>Umbraco ${latest.umbracoVersion}</span>` : nothing}
                    </div>
                  `
                : html`<p class="muted">${this.localize.term("environmentManager_snapshotNone")}</p>`}
            </div>
          </div>
          <div class="actions">
            <uui-button look="secondary" label=${this.localize.term("environmentManager_testConnection")} @click=${() => this.#test(item)}></uui-button>
            ${this.#canCapture(item)
              ? html`
                  <uui-button
                    look="primary"
                    .disabled=${capturing}
                    label=${capturing
                      ? this.localize.term("environmentManager_snapshotCapturing")
                      : this.localize.term("environmentManager_captureSnapshot")}
                    @click=${() => this.#capture(item)}
                  ></uui-button>
                `
              : nothing}
            <uui-button look="secondary" label=${this.localize.term("environmentManager_viewHistory")} @click=${() => this.#openHistory(item)}></uui-button>
            <uui-button look="secondary" label=${this.localize.term("environmentManager_edit")} @click=${() => this.#openEdit(item)}></uui-button>
            <uui-button look="danger" label=${this.localize.term("environmentManager_remove")} @click=${() => this.#remove(item)}></uui-button>
          </div>
        </div>
      </li>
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

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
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
    .muted {
      color: var(--uui-color-text-alt);
    }
  `;
}

export default UmbfyEnvironmentManagerEnvironmentsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-environments": UmbfyEnvironmentManagerEnvironmentsElement;
  }
}
