import { css, html, nothing, customElement, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchEnvironments, type EnvironmentDto } from "../api/environments.api.js";
import {
  createPromotionRoute,
  deletePromotionRoute,
  listPromotionRoutes,
  type PromotionRouteDto,
} from "../api/routes.api.js";
import { generateLocalCredential, type CredentialRotationDto } from "../api/credentials.api.js";
import {
  fetchLocalSettings,
  saveLocalSettings,
  settingFor,
  type LocalSettingsDto,
  type SaveLocalSettingsDto,
} from "../api/settings.api.js";
import type { DeploymentRule } from "../api/deploy.api.js";
import { fetchReadiness, type ReadinessReportDto } from "../api/readiness.api.js";
import type { GetConfig } from "../api/request.js";
import { UMBFY_EM_CONNECT_ENVIRONMENT_MODAL } from "../modals/connect-environment.modal.token.js";
import { UMBFY_EM_SECTION_PATH } from "../constants.js";
import { emShellStyles } from "../ui/shared-styles.js";
import "../ui/page-header.element.js";
import "../ui/readiness-panel.element.js";

/**
 * Settings is the single place an implementor configures this installation.
 * Identity, transport policy, inbound access, and promotion routes are all editable here;
 * anything pinned in appsettings renders read-only with its source named.
 */
@customElement("umbfy-environment-manager-settings")
export class UmbfyEnvironmentManagerSettingsElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error = "";
  @state() private _message = "";
  @state() private _busy = false;

  @state() private _settings?: LocalSettingsDto;
  @state() private _readiness?: ReadinessReportDto;
  @state() private _envs: EnvironmentDto[] = [];
  @state() private _routes: PromotionRouteDto[] = [];
  @state() private _localSecret?: CredentialRotationDto;

  // Draft identity fields, so typing never fights a background refresh.
  @state() private _draftDisplayName = "";
  @state() private _draftIdentity = "";
  @state() private _draftType = "";
  @state() private _draftNodeIdentity = "";
  @state() private _draftTimeout = 15;
  @state() private _draftRetention = 20;
  @state() private _draftAllowHttp = true;
  @state() private _draftAllowPrivate = false;
  @state() private _draftRequireTopology = true;

  @state() private _draftAcceptDeployments = false;
  @state() private _draftOwnApproval = false;
  @state() private _draftRules: Record<string, DeploymentRule> = {};

  @state() private _routeSource = "";
  @state() private _routeTarget = "";

  #abort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  async #withAuth<T>(run: (getConfig: GetConfig) => Promise<T>): Promise<T> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) {
      throw new Error("Missing auth context");
    }

    return run(async () => auth.getOpenApiConfiguration());
  }

  async #load(): Promise<void> {
    this.#abort?.abort();
    this.#abort = new AbortController();
    const signal = this.#abort.signal;
    this._loading = true;
    this._error = "";

    try {
      const [settings, envs, routes, readiness] = await this.#withAuth(async (getConfig) =>
        Promise.all([
          fetchLocalSettings(getConfig, signal),
          fetchEnvironments(getConfig, signal).catch(() => ({ items: [], total: 0 })),
          listPromotionRoutes(getConfig, signal).catch(() => [] as PromotionRouteDto[]),
          fetchReadiness(getConfig, signal).catch(() => undefined),
        ]),
      );

      this._settings = settings;
      this._envs = envs.items;
      this._routes = routes;
      this._readiness = readiness;
      this.#resetDrafts(settings);

      if (envs.items.length >= 2) {
        this._routeSource = envs.items[0].id;
        this._routeTarget = envs.items[1].id;
      }
    } catch (error) {
      if ((error as Error).name === "AbortError") {
        return;
      }

      this._error = error instanceof Error ? error.message : "Unable to load settings.";
    } finally {
      this._loading = false;
    }
  }

  #resetDrafts(settings: LocalSettingsDto): void {
    this._draftDisplayName = settings.displayName ?? "";
    this._draftIdentity = settings.localIdentity;
    this._draftType = settings.localEnvironmentType;
    this._draftNodeIdentity = settings.nodeInstanceIdentity ?? "";
    this._draftTimeout = settings.connectionTimeoutSeconds;
    this._draftRetention = settings.snapshotRetentionCount;
    this._draftAllowHttp = settings.allowHttpForLocalhost;
    this._draftAllowPrivate = settings.allowPrivateNetworkEndpoints;
    this._draftRequireTopology = settings.requireConfirmedClusterTopologyForMutation;
    this._draftAcceptDeployments = settings.allowInboundDeployments;
    this._draftOwnApproval = settings.requesterCanApproveOwnPlan;
    this._draftRules = { ...settings.deploymentRules };
  }

  #editable(key: string): boolean {
    return settingFor(this._settings, key)?.isEditable ?? true;
  }

  #sourceLabel(key: string): string {
    return settingFor(this._settings, key)?.sourceLabel ?? "package default";
  }

  /** Only sends members the backoffice owns and the user actually changed. */
  #buildPatch(): SaveLocalSettingsDto {
    const settings = this._settings;
    const patch: SaveLocalSettingsDto = {};
    if (!settings) {
      return patch;
    }

    const displayName = this._draftDisplayName.trim();
    if (displayName !== (settings.displayName ?? "")) {
      patch.displayName = displayName;
    }

    if (this.#editable("LocalIdentity") && this._draftIdentity.trim() !== settings.localIdentity) {
      patch.localIdentity = this._draftIdentity.trim();
    }

    if (this.#editable("LocalEnvironmentType") && this._draftType !== settings.localEnvironmentType) {
      patch.localEnvironmentType = this._draftType;
    }

    if (
      this.#editable("NodeInstanceIdentity") &&
      this._draftNodeIdentity.trim() !== (settings.nodeInstanceIdentity ?? "")
    ) {
      patch.nodeInstanceIdentity = this._draftNodeIdentity.trim();
    }

    if (this.#editable("ConnectionTimeoutSeconds") && this._draftTimeout !== settings.connectionTimeoutSeconds) {
      patch.connectionTimeoutSeconds = this._draftTimeout;
    }

    if (this.#editable("SnapshotRetentionCount") && this._draftRetention !== settings.snapshotRetentionCount) {
      patch.snapshotRetentionCount = this._draftRetention;
    }

    if (this.#editable("AllowHttpForLocalhost") && this._draftAllowHttp !== settings.allowHttpForLocalhost) {
      patch.allowHttpForLocalhost = this._draftAllowHttp;
    }

    if (
      this.#editable("AllowPrivateNetworkEndpoints") &&
      this._draftAllowPrivate !== settings.allowPrivateNetworkEndpoints
    ) {
      patch.allowPrivateNetworkEndpoints = this._draftAllowPrivate;
    }

    if (
      this.#editable("RequireConfirmedClusterTopologyForMutation") &&
      this._draftRequireTopology !== settings.requireConfirmedClusterTopologyForMutation
    ) {
      patch.requireConfirmedClusterTopologyForMutation = this._draftRequireTopology;
    }

    if (this._draftAcceptDeployments !== settings.allowInboundDeployments) {
      patch.allowInboundDeployments = this._draftAcceptDeployments;
    }

    if (this._draftOwnApproval !== settings.requesterCanApproveOwnPlan) {
      patch.requesterCanApproveOwnPlan = this._draftOwnApproval;
    }

    const rules = Object.entries(this._draftRules).filter(([type, rule]) => rule !== settings.deploymentRules[type]);
    if (rules.length > 0) {
      patch.deploymentRules = Object.fromEntries(rules);
    }

    return patch;
  }

  get #hasChanges(): boolean {
    return Object.keys(this.#buildPatch()).length > 0;
  }

  async #save(): Promise<void> {
    const patch = this.#buildPatch();
    if (Object.keys(patch).length === 0) {
      this._message = "Nothing to save.";
      return;
    }

    this._busy = true;
    this._message = "";
    this._error = "";
    try {
      const saved = await this.#withAuth((getConfig) => saveLocalSettings(getConfig, patch));
      this._settings = saved;
      this.#resetDrafts(saved);
      this._message = "Saved. Changes apply immediately — no restart needed.";
      await this.#refreshReadiness();
    } catch (error) {
      this._error = error instanceof Error ? error.message : "Settings could not be saved.";
    } finally {
      this._busy = false;
    }
  }

  async #refreshReadiness(): Promise<void> {
    try {
      this._readiness = await this.#withAuth((getConfig) => fetchReadiness(getConfig));
    } catch {
      /* readiness is advisory; never block the screen on it */
    }
  }

  async #generateInboundKey(allowDeployments: boolean): Promise<void> {
    this._busy = true;
    this._message = "";
    this._error = "";
    try {
      this._localSecret = await this.#withAuth((getConfig) => generateLocalCredential(getConfig, allowDeployments));
      await this.#load();
    } catch (error) {
      this._error = error instanceof Error ? error.message : "The inbound key could not be generated.";
    } finally {
      this._busy = false;
    }
  }

  async #openPairing(mode: "paste" | "share"): Promise<void> {
    try {
      await umbOpenModal(this, UMBFY_EM_CONNECT_ENVIRONMENT_MODAL, { data: { mode } });
    } catch {
      /* cancelled */
    }

    await this.#load();
  }

  async #addRoute(): Promise<void> {
    if (!this._routeSource || !this._routeTarget || this._routeSource === this._routeTarget) {
      this._message = "Choose two different environments.";
      return;
    }

    this._busy = true;
    this._message = "";
    try {
      const route = await this.#withAuth((getConfig) =>
        createPromotionRoute(getConfig, {
          sourceEnvironmentId: this._routeSource,
          targetEnvironmentId: this._routeTarget,
        }),
      );
      this._routes = [...this._routes, route];
      await this.#refreshReadiness();
    } catch (error) {
      this._error = error instanceof Error ? error.message : "The route could not be created.";
    } finally {
      this._busy = false;
    }
  }

  async #deleteRoute(id: string): Promise<void> {
    if (!globalThis.confirm(this.localize.term("environmentManager_settingsRoutesDeleteConfirm"))) {
      return;
    }

    this._busy = true;
    try {
      await this.#withAuth((getConfig) => deletePromotionRoute(getConfig, id));
      this._routes = this._routes.filter((r) => r.id !== id);
      await this.#refreshReadiness();
    } catch (error) {
      this._error = error instanceof Error ? error.message : "The route could not be deleted.";
    } finally {
      this._busy = false;
    }
  }

  #envName(id: string): string {
    return this._envs.find((e) => e.id === id)?.name ?? id.slice(0, 8);
  }

  override render() {
    return html`
      <section class="environment-manager-page" data-testid="em-settings">
        <umbfy-em-page-header
          heading=${this.localize.term("environmentManager_settingsTitle")}
          subtitle=${this.localize.term("environmentManager_settingsSubtitle")}
        ></umbfy-em-page-header>

        ${this._loading
          ? html`<p class="em-muted">${this.localize.term("environmentManager_settingsLoading")}</p>`
          : html`
              ${this._error ? html`<p class="em-error" role="alert">${this._error}</p>` : nothing}
              ${this._message ? html`<p class="em-success" role="status">${this._message}</p>` : nothing}
              ${this.#renderIdentity()} ${this.#renderAccess()} ${this.#renderRules()} ${this.#renderRoutes()}
              ${this.#renderAdvanced()} ${this.#renderReadiness()} ${this.#renderShortcuts()}
              ${this.#hasChanges ? this.#renderSaveBar() : nothing}
            `}
      </section>
    `;
  }

  /**
   * A field configuration pins renders as the value plus a "Managed in appsettings" chip.
   * A disabled input showed the value as greyed placeholder text, which read as "empty and
   * broken" rather than "set elsewhere, on purpose".
   */
  #renderPinned(label: string, value: string | null | undefined, key: string) {
    return html`
      <div class="field field--pinned">
        <span class="field-label">${label}</span>
        <div class="pinned-value">
          <code>${value || "—"}</code>
          <span class="chip" title=${`Set in ${this.#sourceLabel(key)}`}>Managed in appsettings</span>
        </div>
      </div>
    `;
  }

  #renderIdentity() {
    const settings = this._settings;
    const placeholder = settings?.suggestedIdentity ?? "";
    const usingPlaceholder = settings?.localIdentity === "ENV-LOCAL";

    return html`
      <uui-box headline="This environment">
        <p class="lead">
          Identity and type are how peers recognise this installation — they are never guessed from the URL.
          Licensing counts logical environments by identity, so keep it stable per environment.
        </p>

        <div class="grid grid--pairs">
          ${this.#editable("LocalIdentity")
            ? html`
                <label class="field">
                  <span class="field-label">Identity</span>
                  <uui-input
                    .value=${this._draftIdentity}
                    label="Identity"
                    placeholder=${placeholder}
                    @input=${(e: Event) => (this._draftIdentity = (e.target as HTMLInputElement).value)}
                  ></uui-input>
                  <span class="hint">
                    How peers recognise this installation.
                    ${usingPlaceholder && placeholder
                      ? html`<button type="button" class="link" @click=${() => (this._draftIdentity = placeholder)}>
                          Use ${placeholder}
                        </button>`
                      : nothing}
                  </span>
                </label>
              `
            : this.#renderPinned("Identity", settings?.localIdentity, "LocalIdentity")}
          ${this.#editable("LocalEnvironmentType")
            ? html`
                <label class="field">
                  <span class="field-label">Environment type</span>
                  <select
                    .value=${this._draftType}
                    @change=${(e: Event) => (this._draftType = (e.target as HTMLSelectElement).value)}
                  >
                    ${(settings?.environmentTypes ?? []).map(
                      (type) => html`<option value=${type} ?selected=${type === this._draftType}>${type}</option>`,
                    )}
                  </select>
                  <span class="hint">Production gets stronger acknowledgements and approval gates.</span>
                </label>
              `
            : this.#renderPinned("Environment type", settings?.localEnvironmentType, "LocalEnvironmentType")}

          <label class="field">
            <span class="field-label">Display name <em>optional</em></span>
            <uui-input
              .value=${this._draftDisplayName}
              label="Display name"
              placeholder="Acme — Production"
              @input=${(e: Event) => (this._draftDisplayName = (e.target as HTMLInputElement).value)}
            ></uui-input>
            <span class="hint">Shown in this backoffice only.</span>
          </label>
          ${this.#editable("NodeInstanceIdentity")
            ? html`
                <label class="field">
                  <span class="field-label">Node identity <em>load balanced sites</em></span>
                  <uui-input
                    .value=${this._draftNodeIdentity}
                    label="Node identity"
                    placeholder="Auto-detected"
                    @input=${(e: Event) => (this._draftNodeIdentity = (e.target as HTMLInputElement).value)}
                  ></uui-input>
                  <span class="hint">Leave empty to use the hosting platform's instance id.</span>
                </label>
              `
            : this.#renderPinned("Node identity", settings?.nodeInstanceIdentity, "NodeInstanceIdentity")}
        </div>
      </uui-box>
    `;
  }

  #renderAccess() {
    const settings = this._settings;
    return html`
      <uui-box headline="Connecting environments">
        <p class="lead">
          Create a code on one site and paste it on the other. The code carries the address and the key.
        </p>

        <div class="actions">
          <uui-button
            look="primary"
            label="Paste a pairing code"
            ?disabled=${this._busy}
            @click=${() => this.#openPairing("paste")}
          ></uui-button>
          <uui-button
            look="secondary"
            label="Share this environment"
            ?disabled=${this._busy}
            @click=${() => this.#openPairing("share")}
          ></uui-button>
        </div>

        <label class="check">
          <input
            type="checkbox"
            data-testid="em-accept-deployments"
            .checked=${this._draftAcceptDeployments}
            ?disabled=${!this.#editable("AllowInboundDeployments")}
            @change=${(e: Event) => (this._draftAcceptDeployments = (e.target as HTMLInputElement).checked)}
          />
          <span>
            Accept deployments
            <em class="hint">
              Sites with a deploy key can change this one. Off means every connected site can only compare.
              ${this.#editable("AllowInboundDeployments") ? "" : `Set in ${this.#sourceLabel("AllowInboundDeployments")}.`}
            </em>
          </span>
        </label>

        <div class="inbound">
          <strong>Keys to this site</strong>
          <p class="hint">
            A connection code creates the key it needs. Replacing a key disconnects every site that uses the old one.
          </p>
          <div class="actions">
            <uui-button
              look="secondary"
              label=${settings?.hasInboundReadKey ? "Replace compare key" : "Create compare key"}
              ?disabled=${this._busy}
              @click=${() => this.#generateInboundKey(false)}
            ></uui-button>
            <uui-button
              look="secondary"
              label=${settings?.hasInboundKey ? "Replace deploy key" : "Create deploy key"}
              ?disabled=${this._busy}
              @click=${() => this.#generateInboundKey(true)}
            ></uui-button>
          </div>
          ${this._localSecret
            ? html`
                <div class="secret-once">
                  <strong>${this.localize.term("environmentManager_credentialsSecretOnce")}</strong>
                  <code>${this._localSecret.plaintextSecret}</code>
                  <p class="hint">Reference: ${this._localSecret.credentialReference}</p>
                </div>
              `
            : nothing}
        </div>
      </uui-box>
    `;
  }

  #renderRules() {
    const rules: Array<{ value: DeploymentRule; label: string }> = [
      { value: "Direct", label: "Deploy directly" },
      { value: "Confirm", label: "Ask to confirm" },
      { value: "Approval", label: "Needs approval" },
    ];
    return html`
      <uui-box headline="Before deploying">
        <p class="lead">
          What happens when someone deploys from this site, per type of target. Deletes and critical changes always
          have to be confirmed.
        </p>
        <div class="grid">
          ${Object.entries(this._draftRules).map(([type, current]) =>
            this.#editable(`DeploymentRules:${type}`)
              ? html`
                  <label>
                    <span>To ${type}</span>
                    <select
                      @change=${(e: Event) =>
                        (this._draftRules = {
                          ...this._draftRules,
                          [type]: (e.target as HTMLSelectElement).value as DeploymentRule,
                        })}
                    >
                      ${rules.map(
                        (rule) =>
                          html`<option value=${rule.value} ?selected=${rule.value === current}>${rule.label}</option>`,
                      )}
                    </select>
                  </label>
                `
              : this.#renderPinned(
                  `To ${type}`,
                  rules.find((rule) => rule.value === current)?.label,
                  `DeploymentRules:${type}`,
                ),
          )}
        </div>
        <label class="check">
          <input
            type="checkbox"
            .checked=${this._draftOwnApproval}
            ?disabled=${!this.#editable("Approval:RequesterCanApproveOwnPlan")}
            @change=${(e: Event) => (this._draftOwnApproval = (e.target as HTMLInputElement).checked)}
          />
          <span>
            People with the approve permission may approve their own deployment
            <em class="hint">For a team of one. Leave off when a second person has to look.</em>
          </span>
        </label>
      </uui-box>
    `;
  }

  #renderRoutes() {
    return html`
      <uui-box headline="Promotion routes">
        <p class="lead">
          The directions you normally deploy in. Setup and bootstrap warn when you go another way; who may deploy
          is decided by permissions and by the rules above.
        </p>

        ${this._routes.length === 0
          ? html`<p class="em-muted">${this.localize.term("environmentManager_settingsRoutesEmpty")}</p>`
          : html`
              <ul class="routes">
                ${this._routes.map(
                  (route) => html`
                    <li>
                      <span
                        >${this.#envName(route.sourceEnvironmentId)} →
                        ${this.#envName(route.targetEnvironmentId)}
                        ${route.isEnabled
                          ? nothing
                          : html`<em>(${this.localize.term("environmentManager_disabled")})</em>`}</span
                      >
                      <uui-button
                        look="secondary"
                        color="danger"
                        .disabled=${this._busy}
                        label=${this.localize.term("environmentManager_settingsRoutesDelete")}
                        @click=${() => this.#deleteRoute(route.id)}
                      ></uui-button>
                    </li>
                  `,
                )}
              </ul>
            `}

        <div class="grid">
          <label>
            <span>Source</span>
            <select
              .value=${this._routeSource}
              @change=${(e: Event) => (this._routeSource = (e.target as HTMLSelectElement).value)}
            >
              ${this._envs.map((e) => html`<option value=${e.id}>${e.name}</option>`)}
            </select>
          </label>
          <label>
            <span>Target</span>
            <select
              .value=${this._routeTarget}
              @change=${(e: Event) => (this._routeTarget = (e.target as HTMLSelectElement).value)}
            >
              ${this._envs.map((e) => html`<option value=${e.id}>${e.name}</option>`)}
            </select>
          </label>
        </div>
        <uui-button
          look="primary"
          .disabled=${this._busy || this._envs.length < 2}
          label=${this.localize.term("environmentManager_settingsRoutesAdd")}
          @click=${() => this.#addRoute()}
        ></uui-button>
        ${this._envs.length < 2
          ? html`<p class="hint">Connect another environment first — a route needs two.</p>`
          : nothing}
      </uui-box>
    `;
  }

  #renderAdvanced() {
    return html`
      <uui-box headline="Transport and safety">
        <div class="grid">
          <label>
            <span>Connection timeout (seconds)</span>
            <uui-input
              type="number"
              min="1"
              max="60"
              .value=${String(this._draftTimeout)}
              label="Connection timeout"
              ?disabled=${!this.#editable("ConnectionTimeoutSeconds")}
              @input=${(e: Event) => (this._draftTimeout = Number((e.target as HTMLInputElement).value) || 15)}
            ></uui-input>
            <span class="hint">From ${this.#sourceLabel("ConnectionTimeoutSeconds")}.</span>
          </label>

          <label>
            <span>Snapshots kept per environment</span>
            <uui-input
              type="number"
              min="0"
              max="1000"
              .value=${String(this._draftRetention)}
              label="Snapshot retention"
              ?disabled=${!this.#editable("SnapshotRetentionCount")}
              @input=${(e: Event) => (this._draftRetention = Number((e.target as HTMLInputElement).value) || 0)}
            ></uui-input>
            <span class="hint">0 disables pruning. The latest successful snapshot is always kept.</span>
          </label>
        </div>

        <label class="check">
          <input
            type="checkbox"
            .checked=${this._draftAllowHttp}
            ?disabled=${!this.#editable("AllowHttpForLocalhost")}
            @change=${(e: Event) => (this._draftAllowHttp = (e.target as HTMLInputElement).checked)}
          />
          <span>
            Allow plain HTTP for localhost
            <em class="hint">Local development only. Never allows HTTP to another machine.</em>
          </span>
        </label>

        <label class="check">
          <input
            type="checkbox"
            .checked=${this._draftAllowPrivate}
            ?disabled=${!this.#editable("AllowPrivateNetworkEndpoints")}
            @change=${(e: Event) => (this._draftAllowPrivate = (e.target as HTMLInputElement).checked)}
          />
          <span>
            Allow private-network endpoints (10/8, 172.16/12, 192.168/16, ULA)
            <em class="hint">
              Needed for peers inside a VNet or a Docker network. Off by default to fail closed against SSRF.
            </em>
          </span>
        </label>

        <label class="check">
          <input
            type="checkbox"
            .checked=${this._draftRequireTopology}
            ?disabled=${!this.#editable("RequireConfirmedClusterTopologyForMutation")}
            @change=${(e: Event) => (this._draftRequireTopology = (e.target as HTMLInputElement).checked)}
          />
          <span>
            Require confirmed cluster topology before promoting
            <em class="hint">Keep on for load-balanced production. Turning it off allows promotion on partial topology.</em>
          </span>
        </label>

      </uui-box>
    `;
  }

  #renderSaveBar() {
    const count = Object.keys(this.#buildPatch()).length;
    return html`
      <div class="save-bar" role="region" aria-label="Unsaved changes">
        <span class="save-bar-summary">
          ${count} unsaved change${count === 1 ? "" : "s"} on this page
        </span>
        <uui-button
          look="primary"
          label=${this._busy ? "Saving…" : "Save changes"}
          ?disabled=${this._busy || !this.#hasChanges}
          @click=${() => this.#save()}
        ></uui-button>
        ${this.#hasChanges
          ? html`<uui-button
              look="secondary"
              label="Discard"
              ?disabled=${this._busy}
              @click=${() => this._settings && this.#resetDrafts(this._settings)}
            ></uui-button>`
          : nothing}
        ${this._settings?.updatedUtc
          ? html`<span class="hint"
              >Last changed ${new Date(this._settings.updatedUtc).toLocaleString()}
              ${this._settings.updatedBy ? `by ${this._settings.updatedBy}` : ""}</span
            >`
          : nothing}
      </div>
    `;
  }

  #renderReadiness() {
    return html`
      <uui-box headline="Readiness">
        <umbfy-em-readiness-panel .report=${this._readiness}></umbfy-em-readiness-panel>
        <uui-button
          look="secondary"
          label="Re-run checks"
          ?disabled=${this._busy}
          @click=${() => this.#refreshReadiness()}
        ></uui-button>
      </uui-box>
    `;
  }

  #renderShortcuts() {
    return html`
      <nav class="settings-nav" aria-label="Settings shortcuts">
        <uui-button
          look="secondary"
          href=${`${UMBFY_EM_SECTION_PATH}/view/bootstrap`}
          label=${this.localize.term("environmentManager_navBootstrap")}
        ></uui-button>
        <uui-button
          look="secondary"
          href=${`${UMBFY_EM_SECTION_PATH}/view/licensing`}
          label=${this.localize.term("environmentManager_navLicensing")}
        ></uui-button>
      </nav>
    `;
  }

  static override styles = [
    emShellStyles,
    css`
      uui-box {
        display: block;
      }

      .lead {
        margin: 0 0 var(--uui-size-space-4);
        color: var(--uui-color-text-alt);
        line-height: 1.5;
      }

      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 280px), 1fr));
        gap: var(--uui-size-space-4);
      }

      /* Two columns maximum: four fields across a wide monitor put a label and its
         field a screen apart and read as one undifferentiated row. */
      .grid--pairs {
        grid-template-columns: repeat(auto-fit, minmax(min(100%, 320px), 1fr));
        max-width: 760px;
        column-gap: var(--uui-size-space-6, 24px);
        row-gap: var(--uui-size-space-5, 18px);
      }

      .field {
        display: grid;
        gap: var(--uui-size-space-1);
        align-content: start;
        min-width: 0;
      }

      .field-label {
        font-weight: 600;
      }

      .field-label em {
        font-style: normal;
        font-weight: 400;
        color: var(--uui-color-text-alt);
      }

      .pinned-value {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        flex-wrap: wrap;
        min-height: 2.5rem;
      }

      .pinned-value code {
        font-family: var(--uui-font-family-monospace, monospace);
        background: var(--uui-color-surface-alt, transparent);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: 0.3rem 0.5rem;
        word-break: break-all;
      }

      .chip {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        border: 1px solid var(--uui-color-border);
        border-radius: 999px;
        padding: 0.1rem 0.6rem;
        white-space: nowrap;
      }

      label {
        display: grid;
        gap: var(--uui-size-space-1);
        align-content: start;
      }

      label.check {
        grid-template-columns: auto 1fr;
        align-items: start;
        margin-top: var(--uui-size-space-4);
        gap: var(--uui-size-space-2);
      }

      label.check span {
        display: grid;
        gap: 2px;
      }

      uui-input,
      select {
        width: 100%;
      }

      select {
        min-height: 2.5rem;
        padding: 0.4rem 0.6rem;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        color: inherit;
      }

      .hint {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        font-style: normal;
      }

      .link {
        border: none;
        background: none;
        padding: 0;
        font: inherit;
        color: var(--uui-color-interactive);
        cursor: pointer;
        text-decoration: underline;
      }

      .actions,
      .settings-nav {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .inbound {
        display: grid;
        gap: var(--uui-size-space-2);
        margin-top: var(--uui-size-space-4);
        padding-top: var(--uui-size-space-4);
        border-top: 1px solid var(--uui-color-divider-standalone, var(--uui-color-border));
        justify-items: start;
      }

      .secret-once {
        display: grid;
        gap: var(--uui-size-space-2);
        border: 1px solid var(--uui-color-border-emphasis);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-3);
        width: 100%;
      }

      .secret-once code {
        font-family: var(--uui-font-family-monospace, monospace);
        word-break: break-all;
        user-select: all;
      }

      .routes {
        list-style: none;
        margin: 0 0 var(--uui-size-space-4);
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
      }

      .routes li {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        flex-wrap: wrap;
      }

      /* One bar for the whole page, pinned so it is reachable from any section. */
      .save-bar {
        position: sticky;
        bottom: 0;
        z-index: 2;
        display: flex;
        align-items: center;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-2);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        background: var(--uui-color-surface);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        box-shadow: 0 -2px 10px rgba(0, 0, 0, 0.08);
      }

      .save-bar-summary {
        font-weight: 600;
        margin-right: auto;
      }

      umbfy-em-readiness-panel {
        margin-bottom: var(--uui-size-space-4);
      }
    `,
  ];
}

export default UmbfyEnvironmentManagerSettingsElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-environment-manager-settings": UmbfyEnvironmentManagerSettingsElement;
  }
}
