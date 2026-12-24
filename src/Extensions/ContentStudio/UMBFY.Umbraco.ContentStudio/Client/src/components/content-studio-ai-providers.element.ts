import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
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

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_aiConnectionsForbidden",
  failed: "contentStudio_statusFailed",
};

/**
 * Settings › AI Connections: installed providers, connections, consent and Data Protection readiness.
 */
@customElement("umbfy-content-studio-ai-providers")
export class ContentStudioAiProvidersElement extends UmbLitElement {
  @state() private _loading = true;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _providers?: ContentStudioAiProvidersResponse;
  @state() private _connections: AiConnectionView[] = [];
  @state() private _consents: AiConsentView[] = [];
  @state() private _keyRing?: AiKeyRingHealth;
  /** Leaves out the introduction where the surrounding screen already gives it. */
  @property({ type: Boolean })
  compact = false;

  @state() private _busyId?: string;
  /** Connection whose less common actions are shown. */
  @state() private _moreId?: string;
  @state() private _message?: string;
  @state() private _testResult?: AiConnectionTestResult;
  @state() private _lastVerified: Record<string, string> = {};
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
      const [providers, connections, keyRing, consents] = await Promise.all([
        fetchAiProviders(() => this.#authConfig()),
        fetchAiConnections(() => this.#authConfig()),
        fetchAiKeyRingHealth(() => this.#authConfig()),
        fetchAiConsents(() => this.#authConfig()),
      ]);
      this._providers = providers;
      this._connections = connections;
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
        await this.#load();
        await this.#studio?.refresh();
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
        await this.#load();
        await this.#studio?.refresh();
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
        await this.#load();
        await this.#studio?.refresh();
      }
    } catch {
      /* cancelled */
    }
  }

  async #toggleEnabled(connection: AiConnectionView) {
    const enabling = !connection.enabled;
    const ok = await this.#confirm(
      enabling
        ? this.localize.term("contentStudio_aiConnectionEnableConfirmTitle")
        : this.localize.term("contentStudio_aiConnectionDisableConfirmTitle"),
      enabling
        ? this.localize.term("contentStudio_aiConnectionEnableConfirm")
        : this.localize.term("contentStudio_aiConnectionDisableConfirm"),
      enabling
        ? this.localize.term("contentStudio_aiConnectionEnable")
        : this.localize.term("contentStudio_aiConnectionDisable"),
      enabling ? "warning" : "danger",
    );
    if (!ok) return;
    this._busyId = connection.id;
    try {
      await setAiConnectionEnabled(() => this.#authConfig(), connection.id, enabling, connection.revision);
      this._message = enabling
        ? this.localize.term("contentStudio_aiConnectionEnabled")
        : this.localize.term("contentStudio_aiConnectionDisabled");
      await this.#load();
      await this.#studio?.refresh();
    } catch (e) {
      this._error = requestErrorKind(e);
    } finally {
      this._busyId = undefined;
    }
  }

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
      await this.#load();
      await this.#studio?.refresh();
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
      await this.#load();
      await this.#studio?.refresh();
    } catch (e) {
      this._error = requestErrorKind(e);
    } finally {
      this._busyId = undefined;
    }
  }

  async #test(connection: AiConnectionView) {
    this._busyId = connection.id;
    this._testResult = undefined;
    try {
      this._testResult = await testAiConnection(() => this.#authConfig(), connection.id);
      if (this._testResult.testedUtc) {
        this._lastVerified = { ...this._lastVerified, [connection.id]: this._testResult.testedUtc };
      }
      this._message = this._testResult.healthy
        ? this.localize.term("contentStudio_aiConnectionTestOk")
        : this.localize.term("contentStudio_aiConnectionTestFailed");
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
        await this.#load();
        await this.#studio?.refresh();
      }
    } catch {
      /* cancelled */
    }
  }

  override render() {
    return html`
      <div class="page" data-testid="cs-ai-connections-dashboard">
        <uui-box headline=${this.localize.term("contentStudio_aiConnectionsDashboardTitle")}>
          ${this.compact
            ? nothing
            : html`<p class="meta">${this.localize.term("contentStudio_aiConnectionsDashboardIntro")}</p>`}
          ${this._loading
            ? html`<p role="status">${this.localize.term("contentStudio_statusLoading")}</p>`
            : nothing}
          ${this._error
            ? html`<p class="error" role="alert">${this.localize.term(ERROR_TERMS[this._error])}</p>
                <uui-button look="secondary" @click=${() => void this.#load()}
                  >${this.localize.term("contentStudio_statusRetry")}</uui-button
                >`
            : nothing}
          ${this._message ? html`<p class="ok" role="status">${this._message}</p>` : nothing}
          ${!this._loading && !this._error && this._providers ? this.#renderBody() : nothing}
        </uui-box>
        ${this._keyRing
          ? html`<umbfy-content-studio-data-protection-readiness
              .health=${this._keyRing}></umbfy-content-studio-data-protection-readiness>`
          : nothing}
      </div>
    `;
  }

  #renderBody() {
    const data = this._providers!;
    return html`
      ${data.providers.length === 0
        ? html`<div class="empty" role="status" data-testid="cs-ai-providers-empty">
            <p>${this.localize.term("contentStudio_aiProvidersEmpty")}</p>
            <p class="meta">${data.installHint ?? this.localize.term("contentStudio_aiProvidersInstallHint")}</p>
          </div>`
        : html`
            <section>
              <div class="row">
                <uui-button
                  look=${this._connections.length ? "secondary" : "primary"}
                  color=${this._connections.length ? "default" : "positive"}
                  data-testid="cs-ai-connection-add"
                  @click=${() => void this.#addConnection()}
                  >${this.localize.term("contentStudio_aiConnectionAdd")}</uui-button
                >
              </div>
              ${this._connections.length === 0
                ? html`<p class="empty" role="status">${this.localize.term("contentStudio_aiConnectionsEmpty")}</p>`
                : html`<ul class="list">
                    ${this._connections.map((c) => this.#renderConnection(c, data))}
                  </ul>`}
            </section>
          `}
      ${data.rejected.length
        ? html`<p class="warn" role="status">
            ${this.localize.term("contentStudio_aiProvidersRejected", String(data.rejected.length))}
          </p>`
        : nothing}
      ${this._testResult
        ? html`<p class=${this._testResult.healthy ? "ok" : "warn"} role="status">
            ${this._testResult.message ?? (this._testResult.healthy ? "OK" : "Failed")}
          </p>`
        : nothing}
    `;
  }

  #renderConnection(connection: AiConnectionView, data: ContentStudioAiProvidersResponse) {
    const provider = data.providers.find((p) => p.providerId === connection.providerId);
    const consent = this.#activeConsent(connection.id);
    const busy = this._busyId === connection.id;
    const verifiedAt = this._lastVerified[connection.id];
    return html`<li
      class="connection-card"
      data-testid="cs-ai-connection-row"
      data-connection-id=${connection.id}
      data-connection-name=${connection.displayName}
      data-connection-enabled=${connection.enabled ? "true" : "false"}>
      <div class="connection-head">
        <div class="connection-title">
          <strong>${connection.displayName}</strong>
          ${connection.providerDisplayName === connection.displayName
            ? nothing
            : html`<span class="meta">${connection.providerDisplayName ?? connection.providerId}</span>`}
        </div>
        <div class="chips" aria-label=${connection.displayName}>
          <span class="chip ${connection.enabled ? "chip-on" : "chip-off"}"
            >${connection.enabled
              ? this.localize.term("contentStudio_aiConnectionStateOn")
              : this.localize.term("contentStudio_aiConnectionStateOff")}</span
          >
          ${connection.enabled && connection.status !== "Available"
            ? html`<span class="chip chip-warn">${this.localize.term("contentStudio_aiConnectionNeedsAttention")}</span>`
            : nothing}
          ${connection.credentialState !== "Configured" && connection.credentialState !== "NotRequired"
            ? html`<span class="chip chip-warn">${this.localize.term("contentStudio_aiConnectionNoKey")}</span>`
            : nothing}
          <span class="chip ${consent ? "" : "chip-warn"}"
            >${consent
              ? this.localize.term("contentStudio_aiConsentActive")
              : this.localize.term("contentStudio_aiConsentMissing")}</span
          >
          ${connection.oauthStatus ? html`<span class="chip">OAuth ${connection.oauthStatus}</span>` : nothing}
          ${!connection.providerInstalled
            ? html`<span class="chip chip-warn">${this.localize.term("contentStudio_aiConnectionProviderMissing")}</span>`
            : nothing}
        </div>
      </div>
      <p class="meta details">
        ${this.localize.term("contentStudio_aiConnectionModel")}: ${connection.modelId || "—"}
        ${connection.settings?.[IMAGE_MODEL_FIELD]
          ? ` · ${this.localize.term("contentStudio_aiConnectionPictureModel")}: ${connection.settings[IMAGE_MODEL_FIELD]}`
          : ""}
        · ${this.localize.term("contentStudio_aiWizardWebsiteScope")}: ${this.#scopeLabel(connection.siteScopeKey)}
        ${verifiedAt ? ` · ${this.localize.term("contentStudio_aiConnectionLastVerified", verifiedAt)}` : ""}
      </p>
      ${connection.statusReason ? html`<p class="status-warn">${connection.statusReason}</p>` : nothing}
      <div class="actions">
        <uui-button
          look="secondary"
          data-testid="cs-ai-connection-edit"
          data-connection-id=${connection.id}
          .disabled=${busy}
          @click=${() => void this.#editConnection(connection)}
          >${this.localize.term("contentStudio_aiConnectionEdit")}</uui-button
        >
        <uui-button
          look="secondary"
          data-testid="cs-ai-connection-models"
          .disabled=${busy || !connection.providerInstalled}
          @click=${() => void this.#changeModels(connection, provider)}
          >${this.localize.term("contentStudio_modelsChange")}</uui-button
        >
        <uui-button
          look="secondary"
          data-testid="cs-ai-connection-toggle-enabled"
          data-connection-id=${connection.id}
          .disabled=${busy}
          @click=${() => void this.#toggleEnabled(connection)}
          >${connection.enabled
            ? this.localize.term("contentStudio_aiConnectionDisable")
            : this.localize.term("contentStudio_aiConnectionEnable")}</uui-button
        >
        ${provider?.capabilities.connectionTesting
          ? html`<uui-button look="secondary" .disabled=${busy} @click=${() => void this.#test(connection)}
              >${this.localize.term("contentStudio_aiConnectionTest")}</uui-button
            >`
          : nothing}
        <uui-button look="secondary" .disabled=${busy} @click=${() => void this.#manageConsent(connection)}
          >${this.localize.term("contentStudio_aiConsentManage")}</uui-button
        >
        <uui-button
          look="placeholder"
          data-testid="cs-ai-connection-more"
          aria-expanded=${this._moreId === connection.id ? "true" : "false"}
          @click=${() => (this._moreId = this._moreId === connection.id ? undefined : connection.id)}
          >${this.localize.term("contentStudio_aiConnectionMore")}</uui-button
        >
        ${this._moreId === connection.id ? this.#renderMoreActions(connection, busy) : nothing}
      </div>
    </li>`;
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
      gap: var(--uui-size-layout-1);
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      margin: 0;
    }
    .empty {
      padding: var(--uui-size-space-5) 0;
    }
    .list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-4);
    }
    .list > li:not(.connection-card) {
      border-top: 1px solid var(--uui-color-divider);
      padding-top: var(--uui-size-space-3);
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
      gap: var(--uui-size-space-2) var(--uui-size-space-4);
    }
    .connection-title {
      display: flex;
      flex-wrap: wrap;
      align-items: baseline;
      gap: var(--uui-size-space-2);
    }
    .chips {
      display: flex;
      flex-wrap: wrap;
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
    .chip-on {
      color: var(--uui-color-positive);
      border-color: var(--uui-color-positive);
    }
    .chip-off {
      color: var(--uui-color-text-alt);
    }
    .chip-warn {
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      border-color: var(--uui-color-warning-standalone, var(--uui-color-warning));
    }
    .details {
      line-height: 1.45;
    }
    .row {
      display: flex;
      justify-content: flex-end;
      margin-bottom: var(--uui-size-space-3);
      align-items: center;
      gap: var(--uui-size-space-3);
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
      color: var(--uui-color-positive);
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
