import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import {
  deleteAiConnection,
  deleteAiCredential,
  fetchAiConnections,
  fetchAiConsents,
  fetchAiKeyRingHealth,
  setAiConnectionEnabled,
  testAiConnection,
  type AiConnectionTestResult,
  type AiConnectionView,
  type AiConsentView,
  type AiKeyRingHealth,
} from "../api/content-studio-ai-connections.api.js";
import { fetchAiConnectors, setAiConnectorEnabled, type AiConnector } from "../api/content-studio-ai-models.api.js";
import {
  fetchAiProviders,
  type ContentStudioAiProviderDto,
  type ContentStudioAiProvidersResponse,
} from "../api/content-studio-ai-providers.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../context/content-studio-studio.context.js";
import { CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL } from "../modals/ai-connection-form.modal.token.js";
import { CONTENT_STUDIO_AI_CONSENT_MODAL } from "../modals/ai-consent.modal.token.js";
import { CONTENT_STUDIO_AI_MODELS_MODAL } from "../modals/ai-models.modal.token.js";
import { IMAGE_MODEL_FIELD } from "./studio/model-picker.helpers.js";
import { INSTALLATION_WIDE_SCOPE } from "./studio/ai-connection-wizard.js";
import "./studio/content-studio-data-protection-readiness.element.js";
import "./plan/content-studio-plan.element.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_aiConnectionsForbidden",
  failed: "contentStudio_statusFailed",
};

/**
 * Installed AI connectors and the connections made with them: on or off, their models and consent.
 * Fires `umbfy-ai-changed` when something changed that decides which models people can choose.
 */
@customElement("umbfy-content-studio-ai-providers")
export class ContentStudioAiProvidersElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _providers?: ContentStudioAiProvidersResponse;
  @state() private _connectors: AiConnector[] = [];
  @state() private _connections: AiConnectionView[] = [];
  @state() private _consents: AiConsentView[] = [];
  @state() private _keyRing?: AiKeyRingHealth;
  @state() private _busyId?: string;
  /** Connection whose less common actions are shown. */
  @state() private _moreId?: string;
  @state() private _message?: string;
  @state() private _testResult?: AiConnectionTestResult;
  @state() private _snapshot?: StudioSnapshot;

  #studio?: ContentStudioStudioContext;

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.#studio = ctx;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
      });
    });
  }

  override connectedCallback() {
    super.connectedCallback();
    void this.#load();
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  }

  async #load() {
    this._loading = true;
    this._error = undefined;
    try {
      const [providers, connectors, connections, keyRing, consents] = await Promise.all([
        fetchAiProviders(() => this.#authConfig()),
        fetchAiConnectors(() => this.#authConfig()),
        fetchAiConnections(() => this.#authConfig()),
        fetchAiKeyRingHealth(() => this.#authConfig()),
        fetchAiConsents(() => this.#authConfig()),
      ]);
      this._providers = providers;
      this._connectors = connectors;
      // What is in use comes first.
      this._connections = connections.sort((a, b) => Number(b.enabled) - Number(a.enabled));
      this._keyRing = keyRing;
      this._consents = consents;
    } catch (e) {
      this._error = requestErrorKind(e);
      this._providers = undefined;
      this._connections = [];
    } finally {
      this._loading = false;
    }
  }

  async #reload() {
    await this.#load();
    this.dispatchEvent(new CustomEvent("umbfy-ai-changed"));
    await this.#studio?.refresh();
  }

  #activeConsent(connectionId: string): AiConsentView | undefined {
    return this._consents.find((c) => c.connectionId === connectionId && c.active);
  }

  #scopeLabel(siteScopeKey: string): string {
    const key = (siteScopeKey ?? "").trim().toLowerCase();
    if (!key || key === INSTALLATION_WIDE_SCOPE) {
      return this.localize.term("contentStudio_aiWizardScopeInstallation");
    }
    const website = this._snapshot?.websites.find((w) => w.key.toLowerCase() === key);
    return website?.name || siteScopeKey;
  }

  async #confirm(headline: string, content: string, confirmLabel: string, color: "danger" | "warning" = "danger") {
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: { headline, content, confirmLabel, color },
      });
      return true;
    } catch {
      return false;
    }
  }

  #modalData(mode: "create" | "edit", connection?: AiConnectionView) {
    return {
      mode,
      providers: this._providers?.providers ?? [],
      connection,
      connectionNames: this._connections.map((c) => c.displayName),
      keyRingAllowed: this._keyRing?.credentialOperationsAllowed === true,
      websites: (this._snapshot?.websites ?? []).map((w) => ({ key: w.key, name: w.name })),
      selectedSiteRootKey: this._snapshot?.selectedSiteRootKey,
      generation: this.#studio?.getGeneration() ?? 0,
      getLiveStudioScope: () => ({
        selectedSiteRootKey:
          this.#studio?.getSnapshot()?.selectedSiteRootKey ?? this._snapshot?.selectedSiteRootKey,
        generation: this.#studio?.getGeneration() ?? 0,
      }),
      allowInstallationWide: true,
    };
  }

  async #addConnection() {
    if (!this._providers?.providers.length) return;
    try {
      const result = await umbOpenModal(this, CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL, {
        data: this.#modalData("create"),
      });
      if (result?.saved) {
        this._message = this.localize.term("contentStudio_aiConnectionSaved");
        await this.#reload();
      }
    } catch {
      /* cancelled */
    }
  }

  async #editConnection(connection: AiConnectionView) {
    if (!this._providers?.providers.length) return;
    try {
      const result = await umbOpenModal(this, CONTENT_STUDIO_AI_CONNECTION_FORM_MODAL, {
        data: this.#modalData("edit", connection),
      });
      if (result?.saved) {
        this._message = this.localize.term("contentStudio_aiConnectionSaved");
        await this.#reload();
      }
    } catch {
      /* cancelled */
    }
  }

  async #manageConsent(connection: AiConnectionView) {
    try {
      const result = await umbOpenModal(this, CONTENT_STUDIO_AI_CONSENT_MODAL, {
        data: { connection },
      });
      if (result?.saved) {
        this._message = this.localize.term("contentStudio_aiConsentSaved");
        await this.#reload();
      }
    } catch {
      /* cancelled */
    }
  }

  /** A switch shows its new state before anything is saved, so it goes back when the person changes their mind. */
  async #switch(event: Event, headline: string, warning: string, save: (on: boolean) => Promise<string>) {
    const control = event.target as HTMLInputElement;
    const on = control.checked;
    if (!on && !(await this.#confirm(headline, warning, this.localize.term("contentStudio_aiConnectionDisable")))) {
      control.checked = true;
      return;
    }
    this._busyId = "switch";
    this._message = undefined;
    try {
      this._message = await save(on);
      await this.#reload();
    } catch (e) {
      control.checked = !on;
      this._error = requestErrorKind(e);
    } finally {
      this._busyId = undefined;
    }
  }

  #toggleConnection = (event: Event, connection: AiConnectionView) =>
    this.#switch(
      event,
      this.localize.term("contentStudio_aiConnectionDisableConfirmTitle"),
      this.localize.term("contentStudio_aiConnectionDisableConfirm"),
      async (on) => {
        await setAiConnectionEnabled(() => this.#authConfig(), connection.id, on, connection.revision);
        return this.localize.term(on ? "contentStudio_aiConnectionEnabled" : "contentStudio_aiConnectionDisabled");
      },
    );

  #toggleConnector = (event: Event, connector: AiConnector) =>
    this.#switch(
      event,
      this.localize.term("contentStudio_aiConnectorOffTitle", connector.displayName),
      this.localize.term("contentStudio_aiConnectorOffConfirm"),
      async (on) => {
        await setAiConnectorEnabled(connector.providerId, on, () => this.#authConfig());
        return this.localize.term(
          on ? "contentStudio_aiConnectorTurnedOn" : "contentStudio_aiConnectorTurnedOff",
          connector.displayName,
        );
      },
    );

  async #deleteConnection(connection: AiConnectionView) {
    const ok = await this.#confirm(
      this.localize.term("contentStudio_aiConnectionDeleteConfirmTitle"),
      this.localize.term("contentStudio_aiConnectionDeleteConfirm"),
      this.localize.term("contentStudio_aiConnectionDelete"),
    );
    if (!ok) return;
    this._busyId = connection.id;
    try {
      await deleteAiConnection(() => this.#authConfig(), connection.id, connection.revision);
      this._message = this.localize.term("contentStudio_aiConnectionDeleted");
      await this.#reload();
    } catch (e) {
      this._error = requestErrorKind(e);
    } finally {
      this._busyId = undefined;
    }
  }

  async #deleteCredential(connection: AiConnectionView) {
    const ok = await this.#confirm(
      this.localize.term("contentStudio_aiCredentialDeleteConfirmTitle"),
      this.localize.term("contentStudio_aiCredentialDeleteConfirm"),
      this.localize.term("contentStudio_aiCredentialDelete"),
    );
    if (!ok) return;
    this._busyId = connection.id;
    try {
      await deleteAiCredential(() => this.#authConfig(), connection.id, connection.revision);
      this._message = this.localize.term("contentStudio_aiCredentialDeleted");
      await this.#reload();
    } catch (e) {
      this._error = requestErrorKind(e);
    } finally {
      this._busyId = undefined;
    }
  }

  async #test(connection: AiConnectionView) {
    this._busyId = connection.id;
    this._testResult = undefined;
    this._message = undefined;
    try {
      this._testResult = await testAiConnection(() => this.#authConfig(), connection.id);
    } catch (e) {
      this._error = requestErrorKind(e);
    } finally {
      this._busyId = undefined;
    }
  }

  async #changeModels(connection: AiConnectionView, provider: ContentStudioAiProviderDto | undefined) {
    try {
      const result = await umbOpenModal(this, CONTENT_STUDIO_AI_MODELS_MODAL, {
        data: {
          connection,
          canListModels: provider?.capabilities.modelListing === true,
          canMakePictures: provider?.configurationFields.some((f) => f.fieldId === IMAGE_MODEL_FIELD) === true,
        },
      });
      if (result?.saved) {
        this._message = this.localize.term("contentStudio_modelsSaved");
        await this.#reload();
      }
    } catch {
      /* cancelled */
    }
  }

  override render() {
    return html`
      <div class="page" data-testid="cs-ai-connections-dashboard">
        ${this._error
          ? html`<uui-box
              ><p class="error" role="alert">${this.localize.term(ERROR_TERMS[this._error])}</p>
              <uui-button look="secondary" @click=${() => void this.#load()}
                >${this.localize.term("contentStudio_statusRetry")}</uui-button
              ></uui-box
            >`
          : nothing}
        ${this._message ? html`<p class="ok" role="status">${this._message}</p>` : nothing}
        ${this._providers
          ? html`${this.#renderConnectors(this._providers)} ${this.#renderConnections(this._providers)}`
          : this._loading
            ? html`<uui-loader></uui-loader>`
            : nothing}
        ${this._providers && this._keyRing && !this._keyRing.credentialOperationsAllowed
          ? html`<umbfy-content-studio-data-protection-readiness
              .health=${this._keyRing}></umbfy-content-studio-data-protection-readiness>`
          : nothing}
      </div>
    `;
  }

  #renderConnectors(data: ContentStudioAiProvidersResponse) {
    return html`<uui-box headline=${this.localize.term("contentStudio_aiConnectorsInstalled")}>
      ${this._connectors.length
        ? html`<ul class="connectors">
            ${this._connectors.map(
              (c) => html`<li data-testid="cs-ai-connector" data-provider=${c.providerId}>
                <div>
                  <strong>${c.displayName}</strong>
                  <span class="meta">${this.localize.term("contentStudio_aiConnectorCount", c.connections)}</span>
                </div>
                ${this.#renderSwitch(
                  `cs-ai-connector-switch-${c.providerId}`,
                  this.localize.term("contentStudio_aiConnectorSwitch", c.displayName),
                  c.enabled,
                  (e) => void this.#toggleConnector(e, c),
                )}
              </li>`,
            )}
          </ul>`
        : html`<div role="status" data-testid="cs-ai-providers-empty">
            <p>${this.localize.term("contentStudio_aiProvidersEmpty")}</p>
            <p class="meta">${data.installHint ?? this.localize.term("contentStudio_aiProvidersInstallHint")}</p>
          </div>`}
      ${data.rejected.length
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_aiProvidersRejected", String(data.rejected.length))}
          </p>`
        : nothing}
    </uui-box>`;
  }

  #renderSwitch(testId: string, label: string, on: boolean, change: (event: Event) => void) {
    return html`<uui-toggle
      data-testid=${testId}
      label=${label}
      .checked=${on}
      ?disabled=${this._busyId !== undefined}
      @change=${change}
      >${this.localize.term(on ? "contentStudio_aiConnectionStateOn" : "contentStudio_aiConnectionStateOff")}</uui-toggle
    >`;
  }

  #renderConnections(data: ContentStudioAiProvidersResponse) {
    if (!data.providers.length) return nothing;
    return html`<uui-box headline=${this.localize.term("contentStudio_aiConnectionsTitle")}>
      <umbfy-content-studio-plan topic="connections"></umbfy-content-studio-plan>
      <uui-button
        slot="header-actions"
        look=${this._connections.length ? "secondary" : "primary"}
        color=${this._connections.length ? "default" : "positive"}
        data-testid="cs-ai-connection-add"
        label=${this.localize.term("contentStudio_aiConnectionAdd")}
        @click=${() => void this.#addConnection()}
      ></uui-button>
      ${this._connections.length === 0
        ? html`<p role="status">${this.localize.term("contentStudio_aiConnectionsEmpty")}</p>`
        : html`<ul class="list">
            ${this._connections.map((c) => this.#renderConnection(c, data))}
          </ul>`}
    </uui-box>`;
  }

  #connectorOf = (connection: AiConnectionView) => this._connectors.find((c) => c.providerId === connection.providerId);

  /** The one thing that still keeps this connection from working, if any. */
  #problem(connection: AiConnectionView, consent: AiConsentView | undefined): string {
    if (!connection.providerInstalled) return this.localize.term("contentStudio_aiConnectionProviderMissing");
    const connector = this.#connectorOf(connection);
    if (connector && !connector.enabled)
      return this.localize.term("contentStudio_aiConnectionConnectorOff", connector.displayName);
    if (!connection.enabled) return "";
    if (connection.credentialState !== "Configured" && connection.credentialState !== "NotRequired")
      return this.localize.term("contentStudio_aiConnectionNoKey");
    if (connection.status !== "Available")
      return connection.statusReason || this.localize.term("contentStudio_aiConnectionNeedsAttention");
    return consent ? "" : this.localize.term("contentStudio_aiConnectionNeedsConsent");
  }

  #renderConnection(connection: AiConnectionView, data: ContentStudioAiProvidersResponse) {
    const provider = data.providers.find((p) => p.providerId === connection.providerId);
    const consent = this.#activeConsent(connection.id);
    const busy = this._busyId !== undefined;
    const problem = this.#problem(connection, consent);
    const test = this._testResult?.connectionId === connection.id ? this._testResult : undefined;
    return html`<li
      class="connection-card"
      data-testid="cs-ai-connection-row"
      data-connection-id=${connection.id}
      data-connection-name=${connection.displayName}
      data-connection-enabled=${connection.enabled ? "true" : "false"}>
      <div class="connection-head">
        <div class="connection-title">
          <strong>${connection.displayName}</strong>
          <span class="meta"
            >${[
              connection.providerDisplayName === connection.displayName
                ? ""
                : (connection.providerDisplayName ?? connection.providerId),
              connection.oauthStatus ? `OAuth ${connection.oauthStatus}` : "",
              this.#scopeLabel(connection.siteScopeKey),
            ]
              .filter(Boolean)
              .join(" · ")}</span
          >
        </div>
        ${this.#renderSwitch(
          "cs-ai-connection-toggle-enabled",
          this.localize.term("contentStudio_aiConnectorSwitch", connection.displayName),
          connection.enabled,
          (e) => void this.#toggleConnection(e, connection),
        )}
      </div>
      <dl class="models">
        ${this.#renderModels("contentStudio_modelsForText", connection.allowedModels)}
        ${connection.allowedPictureModels.length
          ? this.#renderModels("contentStudio_modelsForPictures", connection.allowedPictureModels)
          : nothing}
      </dl>
      ${problem ? html`<p class="status-warn" role="status">${problem}</p>` : nothing}
      ${test
        ? html`<p class=${test.healthy ? "ok" : "warn"} role="status" data-testid="cs-ai-connection-test-result">
            ${test.healthy ? this.localize.term("contentStudio_aiConnectionTestOk") : test.message || this.localize.term("contentStudio_aiConnectionTestFailed")}
          </p>`
        : nothing}
      <div class="actions">
        ${consent ? nothing : this.#renderConsentAction(connection, busy, connection.enabled ? "primary" : "secondary")}
        <uui-button
          look="secondary"
          data-testid="cs-ai-connection-models"
          .disabled=${busy || !connection.providerInstalled}
          @click=${() => void this.#changeModels(connection, provider)}
          >${this.localize.term("contentStudio_modelsChange")}</uui-button
        >
        ${provider?.capabilities.connectionTesting
          ? html`<uui-button
              look="secondary"
              data-testid="cs-ai-connection-test"
              .state=${this._busyId === connection.id ? "waiting" : undefined}
              .disabled=${busy || !connection.enabled || !this.#connectorOf(connection)?.enabled}
              @click=${() => void this.#test(connection)}
              >${this.localize.term("contentStudio_aiConnectionTest")}</uui-button
            >`
          : nothing}
        <uui-button
          look="secondary"
          data-testid="cs-ai-connection-edit"
          data-connection-id=${connection.id}
          .disabled=${busy}
          @click=${() => void this.#editConnection(connection)}
          >${this.localize.term("contentStudio_aiConnectionEdit")}</uui-button
        >
        <uui-button
          look="placeholder"
          data-testid="cs-ai-connection-more"
          aria-expanded=${this._moreId === connection.id ? "true" : "false"}
          @click=${() => (this._moreId = this._moreId === connection.id ? undefined : connection.id)}
          >${this.localize.term("contentStudio_aiConnectionMore")}</uui-button
        >
        ${this._moreId === connection.id
          ? html`${consent ? this.#renderConsentAction(connection, busy, "secondary") : nothing}
            ${this.#renderMoreActions(connection, busy)}`
          : nothing}
      </div>
    </li>`;
  }

  #renderModels(term: string, models: string[]) {
    return html`<div>
      <dt>${this.localize.term(term)}</dt>
      <dd>${models.length ? models.map((m) => html`<span class="chip">${m}</span>`) : "—"}</dd>
    </div>`;
  }

  #renderConsentAction(connection: AiConnectionView, busy: boolean, look: "primary" | "secondary") {
    return html`<uui-button
      look=${look}
      data-testid="cs-ai-connection-consent"
      .disabled=${busy}
      @click=${() => void this.#manageConsent(connection)}
      >${this.localize.term(
        this.#activeConsent(connection.id) ? "contentStudio_aiConsentManage" : "contentStudio_aiConsentGive",
      )}</uui-button
    >`;
  }

  #renderMoreActions(
    connection: AiConnectionView,
    busy: boolean,
  ) {
    return html`
        ${connection.credentialState === "Configured"
          ? html`<uui-button look="secondary" color="warning" .disabled=${busy} @click=${() => void this.#deleteCredential(connection)}
              >${this.localize.term("contentStudio_aiCredentialDelete")}</uui-button
            >`
          : nothing}
        <uui-button look="secondary" color="danger" .disabled=${busy} @click=${() => void this.#deleteConnection(connection)}
          >${this.localize.term("contentStudio_aiConnectionDelete")}</uui-button
        >
    `;
  }

  static override styles = css`
    :host {
      display: block;
    }
    .page {
      display: grid;
      gap: var(--uui-size-space-5);
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      margin: 0;
    }
    .list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    .connectors {
      display: grid;
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .connectors li {
      align-items: center;
      display: flex;
      gap: var(--uui-size-space-4);
      justify-content: space-between;
      padding: var(--uui-size-space-3) 0;
    }
    .connectors li + li {
      border-top: 1px solid var(--uui-color-divider);
    }
    .connectors .meta {
      margin-left: var(--uui-size-space-3);
    }
    .models {
      display: grid;
      gap: var(--uui-size-space-2);
      margin: 0;
    }
    .models div {
      display: grid;
      gap: var(--uui-size-space-1) var(--uui-size-space-4);
      grid-template-columns: 10rem 1fr;
    }
    .models dt {
      color: var(--uui-color-text-alt);
    }
    .models dd {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin: 0;
      min-width: 0;
      overflow-wrap: anywhere;
    }
    @media (max-width: 600px) {
      .models div {
        grid-template-columns: 1fr;
      }
    }
    .connection-card {
      display: grid;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .connection-head {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-2) var(--uui-size-space-4);
    }
    .connection-title {
      display: flex;
      flex-wrap: wrap;
      align-items: baseline;
      gap: var(--uui-size-space-2);
    }
    .chip {
      display: inline-flex;
      align-items: center;
      padding: 0 var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      background: var(--uui-color-surface-alt, transparent);
      line-height: 1.6;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      padding-top: var(--uui-size-space-2);
      border-top: 1px solid var(--uui-color-divider);
    }
    .error,
    .warn,
    .status-warn {
      color: var(--uui-color-danger);
      margin: 0;
    }
    .status-warn {
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      font-size: var(--uui-type-small-size);
    }
    .ok {
      margin: 0;
      color: var(--uui-color-positive-standalone, var(--uui-color-positive));
    }
  `;
}

export default ContentStudioAiProvidersElement;
export { ContentStudioAiProvidersElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-ai-providers": ContentStudioAiProvidersElement;
  }
}
