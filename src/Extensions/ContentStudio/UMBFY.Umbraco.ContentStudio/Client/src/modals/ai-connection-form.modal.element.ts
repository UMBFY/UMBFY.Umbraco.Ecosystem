import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  createAiConnection,
  deleteAiConnection,
  discoverAiModels,
  fetchAiConsentPolicy,
  grantAiConsent,
  replaceAiCredential,
  setAiConnectionEnabled,
  testAiConnection,
  updateAiConnection,
  type AiConnectionTestResult,
  type AiConnectionView,
  type AiConnectionWriteRequest,
  type AiConsentPolicyView,
  type AiModelDiscoveryResult,
} from "../api/content-studio-ai-connections.api.js";
import type { ContentStudioAiProviderDto } from "../api/content-studio-ai-providers.api.js";
import {
  requestErrorKind,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import {
  captureStudioSelection,
  defaultAuthenticationMode,
  defaultEndpointForProvider,
  evaluateConnectionReadiness,
  INSTALLATION_WIDE_SCOPE,
  isStudioSelectionCurrent,
  modelLooksStructuredCapable,
  previousWizardStep,
  sanitizeProviderMessage,
  usesSimplifiedCredentialForm,
  type AiAuthStrategy,
  type AiConnectionWizardStepId,
  type StudioSelectionSnapshot,
} from "../components/studio/ai-connection-wizard.js";
import type {
  AiConnectionFormModalData,
  AiConnectionFormModalValue,
} from "./ai-connection-form.modal.token.js";

@customElement("umbfy-content-studio-ai-connection-form-modal")
export class ContentStudioAiConnectionFormModalElement extends UmbModalBaseElement<
  AiConnectionFormModalData,
  AiConnectionFormModalValue
> {
  @state() private _step: AiConnectionWizardStepId = "provider";
  @state() private _providerId = "";
  @state() private _authStrategy: AiAuthStrategy = "api-key";
  @state() private _displayName = "";
  @state() private _endpointBaseUrl = "";
  @state() private _modelId = "";
  @state() private _authenticationMode = "ApiKeyHeader";
  @state() private _secret = "";
  @state() private _replaceSecret = false;
  @state() private _showAdvanced = false;
  @state() private _fieldValues: Record<string, string> = {};
  @state() private _siteScopeKey = INSTALLATION_WIDE_SCOPE;
  @state() private _busy = false;
  @state() private _error?: string;
  @state() private _connection?: AiConnectionView;
  @state() private _testResult?: AiConnectionTestResult;
  @state() private _models?: AiModelDiscoveryResult;
  @state() private _consentPolicy?: AiConsentPolicyView;
  @state() private _consentCategories: string[] = [];
  @state() private _consentAck = false;
  @state() private _consentSaved = false;
  @state() private _studioGuard?: StudioSelectionSnapshot;

  /** Connection was created in this wizard session (may be abandoned on cancel). */
  #createdInSession = false;
  /** Finish completed successfully — do not delete on close. */
  #setupCompleted = false;
  /** Preserve enabled flag from the connection being edited. */
  #preserveEnabled = false;
  #credentialsDirty = false;
  #verifyAbort?: AbortController;

  override connectedCallback(): void {
    super.connectedCallback();
    const connection = this.data?.connection;
    if (connection) {
      this._connection = connection;
      this._providerId = connection.providerId;
      this._displayName = connection.displayName;
      this._endpointBaseUrl = connection.endpointBaseUrl;
      this._modelId = connection.modelId;
      this._authenticationMode = connection.authenticationMode;
      this._fieldValues = { ...connection.settings };
      this._siteScopeKey = connection.siteScopeKey || INSTALLATION_WIDE_SCOPE;
      this._step = "credentials";
      this._authStrategy = "api-key";
      this.#preserveEnabled = connection.enabled;
    } else {
      const first = this.data?.providers[0];
      if (first) {
        this._providerId = first.providerId;
        this.#applyProviderDefaults(first);
      }
      const selected = (this.data?.selectedSiteRootKey ?? "").trim();
      this._siteScopeKey = selected || INSTALLATION_WIDE_SCOPE;
    }
  }

  override disconnectedCallback(): void {
    this.#verifyAbort?.abort();
    this.#clearSensitiveFrontendState();
    void this.#abandonIncompleteCreate();
    super.disconnectedCallback();
  }

  #provider(): ContentStudioAiProviderDto | undefined {
    return this.data?.providers.find((p) => p.providerId === this._providerId);
  }

  #applyProviderDefaults(provider: ContentStudioAiProviderDto): void {
    this.#clearSensitiveFrontendState();
    this.#invalidateVerificationAndConsent();
    this._authenticationMode = defaultAuthenticationMode(provider.providerId, provider.authenticationModes);
    this._endpointBaseUrl = defaultEndpointForProvider(provider.providerId, "");
    const fields: Record<string, string> = {};
    for (const field of provider.configurationFields) {
      if (field.kind === "Password") continue; // secrets only via write-only _secret
      fields[field.fieldId] = "";
    }
    this._fieldValues = fields;
    this._authStrategy = "api-key";
    this.#credentialsDirty = true;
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

  #needsSecret(): boolean {
    return this._authStrategy === "api-key" &&
      (this._authenticationMode === "ApiKeyHeader" || this._authenticationMode === "BearerToken");
  }

  #simplified(): boolean {
    return usesSimplifiedCredentialForm(this._providerId);
  }

  #accountOptions() {
    return this.#provider()?.accountAuthorizationOptions ?? [];
  }

  #errorMessage(error: unknown): string {
    const kind = requestErrorKind(error);
    if (kind === "forbidden") return this.localize.term("contentStudio_aiConnectionsForbidden");
    if (kind === "unauthorized") return this.localize.term("contentStudio_statusUnauthorized");
    return this.localize.term("contentStudio_statusFailed");
  }

  #liveStudioSelection(): { selectedSiteRootKey?: string; generation: number } {
    if (this.data?.getLiveStudioScope) {
      return this.data.getLiveStudioScope();
    }
    return {
      selectedSiteRootKey: this.data?.selectedSiteRootKey,
      generation: this.data?.generation ?? 0,
    };
  }

  #captureLiveStudioGuard(): StudioSelectionSnapshot | undefined {
    return captureStudioSelection(this.#liveStudioSelection());
  }

  #studioSelectionStillCurrent(captured?: StudioSelectionSnapshot): boolean {
    if (!captured) return true;
    return isStudioSelectionCurrent(captured, this.#liveStudioSelection());
  }

  #invalidateVerificationAndConsent(): void {
    this._testResult = undefined;
    this._models = undefined;
    this._consentSaved = false;
    this._consentAck = false;
  }

  #clearSensitiveFrontendState(): void {
    this._secret = "";
    this._replaceSecret = false;
  }

  #markCredentialsDirty(): void {
    this.#credentialsDirty = true;
    this.#invalidateVerificationAndConsent();
  }

  async #abandonIncompleteCreate(): Promise<void> {
    if (!this.#createdInSession || this.#setupCompleted || !this._connection) return;
    const connection = this._connection;
    try {
      if (connection.enabled) {
        const disabled = await setAiConnectionEnabled(
          () => this.#authConfig(),
          connection.id,
          false,
          connection.revision,
        );
        this._connection = disabled;
      }
      await deleteAiConnection(() => this.#authConfig(), connection.id, this._connection.revision);
      this._connection = undefined;
      this.#createdInSession = false;
    } catch {
      // Best-effort cleanup; disabled orphans are safer than enabled ones.
    }
  }

  async #cancel(): Promise<void> {
    this.#verifyAbort?.abort();
    await this.#abandonIncompleteCreate();
    this.#clearSensitiveFrontendState();
    this.modalContext?.reject();
  }

  async #goNext(): Promise<void> {
    this._error = undefined;
    if (this._authStrategy === "oauth-account") {
      const option = this.#accountOptions().find((o) => o.mode === "OAuthAuthorizationCodePkce");
      if (!option?.operational) {
        this._error = this.localize.term("contentStudio_aiOAuthNotAvailable");
        return;
      }
    }

    if (this._step === "provider") {
      this._step = "credentials";
      return;
    }

    if (this._step === "credentials") {
      if (!(await this.#ensureConnectionSaved())) return;
      this._step = "verify";
      return;
    }

    if (this._step === "verify") {
      if (this._testResult?.healthy !== true) {
        this._error = this.localize.term("contentStudio_aiWizardVerifyRequired");
        return;
      }
      if (!this._modelId.trim()) {
        this._error = this.localize.term("contentStudio_aiWizardModelRequired");
        return;
      }
      if (!(await this.#persistModelSelection())) return;
      this._studioGuard = this.#captureLiveStudioGuard();
      this._step = "scope";
      return;
    }

    if (this._step === "scope") {
      if (!(await this.#persistScope())) return;
      await this.#loadConsentPolicy();
      this._step = "consent";
      return;
    }

    if (this._step === "consent") {
      if (!(await this.#saveConsent())) return;
      this._step = "review";
      return;
    }

    if (this._step === "review") {
      if (!(await this.#enableOnFinish())) return;
      this.#setupCompleted = true;
      this.#clearSensitiveFrontendState();
      this.value = { saved: true, connectionId: this._connection?.id };
      this.modalContext?.submit();
    }
  }

  #goBack(): void {
    this._error = undefined;
    // Provider is locked once a connection row exists — avoid UI/persisted mismatch.
    if (this._step === "credentials" && this._connection) return;
    const prev = previousWizardStep(this._step);
    if (prev) this._step = prev;
  }

  #canGoBack(): boolean {
    if (this._step === "credentials" && this._connection) return false;
    return !!previousWizardStep(this._step);
  }

  async #ensureConnectionSaved(): Promise<boolean> {
    if (!this._displayName.trim()) {
      this._error = this.localize.term("contentStudio_aiWizardNameRequired");
      return false;
    }
    if (this.#needsSecret() && !this._connection && !this._secret.trim()) {
      this._error = this.localize.term("contentStudio_aiConnectionSecretRequired");
      return false;
    }
    if (this.#needsSecret() && !this.data?.keyRingAllowed && (!this._connection || this._replaceSecret)) {
      this._error = this.localize.term("contentStudio_aiKeyRingBlocked");
      return false;
    }

    const guard = this.#captureLiveStudioGuard();
    this._busy = true;
    try {
      const settings: Record<string, string> = {};
      for (const [key, value] of Object.entries(this._fieldValues)) {
        if (value.trim()) settings[key] = value.trim();
      }

      if (!this._connection) {
        // Create disabled until verification + Finish enablement.
        const body: AiConnectionWriteRequest = {
          providerId: this._providerId,
          displayName: this._displayName.trim(),
          endpointBaseUrl: (this._endpointBaseUrl || defaultEndpointForProvider(this._providerId)).trim(),
          modelId: this._modelId.trim(),
          authenticationMode: this._authenticationMode,
          settings,
          siteScopeKey: this._siteScopeKey,
          enabled: false,
          secret: this.#needsSecret() ? this._secret : undefined,
        };
        this._connection = await createAiConnection(() => this.#authConfig(), body);
        if (!this.#studioSelectionStillCurrent(guard)) {
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          return false;
        }
        this.#createdInSession = true;
        this.#clearSensitiveFrontendState();
        this.#credentialsDirty = false;
        this.#invalidateVerificationAndConsent();
      } else {
        // Credential replacement must succeed before unrelated configuration updates.
        if (this._replaceSecret && this.#needsSecret()) {
          if (!this._secret.trim()) {
            this._error = this.localize.term("contentStudio_aiConnectionSecretRequired");
            return false;
          }
          this._connection = await replaceAiCredential(() => this.#authConfig(), this._connection.id, {
            secret: this._secret,
            expectedRevision: this._connection.revision,
          });
          this.#clearSensitiveFrontendState();
          this.#invalidateVerificationAndConsent();
        }

        if (!this.#studioSelectionStillCurrent(guard)) {
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          return false;
        }

        const enabled = this.#preserveEnabled && this.data?.mode === "edit"
          ? this._connection.enabled
          : false;

        this._connection = await updateAiConnection(() => this.#authConfig(), this._connection.id, {
          displayName: this._displayName.trim(),
          endpointBaseUrl: (this._endpointBaseUrl || this._connection.endpointBaseUrl).trim(),
          modelId: this._modelId.trim() || this._connection.modelId,
          authenticationMode: this._authenticationMode,
          settings,
          siteScopeKey: this._connection.siteScopeKey,
          enabled,
          expectedRevision: this._connection.revision,
        });
        if (this.#credentialsDirty) {
          this.#invalidateVerificationAndConsent();
        }
        this.#credentialsDirty = false;
      }
      return true;
    } catch (error) {
      this._error = this.#errorMessage(error);
      return false;
    } finally {
      this._busy = false;
    }
  }

  async #runVerify(): Promise<void> {
    if (!this._connection || this._busy) return;
    this.#verifyAbort?.abort();
    this.#verifyAbort = new AbortController();
    const signal = this.#verifyAbort.signal;
    const connectionId = this._connection.id;
    const guard = this.#captureLiveStudioGuard();
    this._busy = true;
    this._error = undefined;
    this._testResult = undefined;
    this._models = undefined;
    try {
      this._testResult = await testAiConnection(() => this.#authConfig(), connectionId, signal);
      if (signal.aborted || this._connection?.id !== connectionId) return;
      if (!this.#studioSelectionStillCurrent(guard)) {
        this._testResult = undefined;
        this._models = undefined;
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        return;
      }
      if (this._testResult.healthy && this.#provider()?.capabilities.modelListing) {
        this._models = await discoverAiModels(() => this.#authConfig(), connectionId, signal);
        if (signal.aborted || this._connection?.id !== connectionId) return;
        if (!this.#studioSelectionStillCurrent(guard)) {
          this._testResult = undefined;
          this._models = undefined;
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          return;
        }
        if (!this._modelId && this._models.models[0]) {
          this._modelId = this._models.models[0].modelId;
        }
      }
    } catch (error) {
      if (signal.aborted) return;
      this._error = this.#errorMessage(error);
    } finally {
      if (!signal.aborted) this._busy = false;
    }
  }

  async #persistModelSelection(): Promise<boolean> {
    if (!this._connection) return false;
    if (this._testResult?.healthy !== true) {
      this._error = this.localize.term("contentStudio_aiWizardVerifyRequired");
      return false;
    }
    const guard = this.#captureLiveStudioGuard();
    this._busy = true;
    try {
      this._connection = await updateAiConnection(() => this.#authConfig(), this._connection.id, {
        displayName: this._displayName.trim(),
        endpointBaseUrl: this._connection.endpointBaseUrl,
        modelId: this._modelId.trim(),
        authenticationMode: this._connection.authenticationMode,
        settings: this._connection.settings,
        siteScopeKey: this._connection.siteScopeKey,
        enabled: this._connection.enabled,
        expectedRevision: this._connection.revision,
      });
      if (!this.#studioSelectionStillCurrent(guard)) {
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        return false;
      }
      return true;
    } catch (error) {
      this._error = this.#errorMessage(error);
      return false;
    } finally {
      this._busy = false;
    }
  }

  async #persistScope(): Promise<boolean> {
    if (!this._connection) return false;
    const guard = this._studioGuard ?? this.#captureLiveStudioGuard();
    if (!this.#studioSelectionStillCurrent(guard)) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }
    this._busy = true;
    try {
      this._connection = await updateAiConnection(() => this.#authConfig(), this._connection.id, {
        displayName: this._displayName.trim(),
        endpointBaseUrl: this._connection.endpointBaseUrl,
        modelId: this._connection.modelId,
        authenticationMode: this._connection.authenticationMode,
        settings: this._connection.settings,
        siteScopeKey: this._siteScopeKey,
        enabled: this._connection.enabled,
        expectedRevision: this._connection.revision,
      });
      this._studioGuard = this.#captureLiveStudioGuard();
      return true;
    } catch (error) {
      this._error = this.#errorMessage(error);
      return false;
    } finally {
      this._busy = false;
    }
  }

  async #loadConsentPolicy(): Promise<void> {
    try {
      this._consentPolicy = await fetchAiConsentPolicy(() => this.#authConfig());
      if (!this._consentCategories.length && this._consentPolicy.dataCategories.length) {
        this._consentCategories = this._consentPolicy.dataCategories.map((c) => c.id);
      }
    } catch (error) {
      this._error = this.#errorMessage(error);
    }
  }

  async #saveConsent(): Promise<boolean> {
    if (!this._connection) return false;
    if (!this._consentAck || !this._consentCategories.length) {
      this._error = this.localize.term("contentStudio_aiConsentIncomplete");
      return false;
    }
    const guard = this._studioGuard ?? this.#captureLiveStudioGuard();
    if (!this.#studioSelectionStillCurrent(guard)) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }
    this._busy = true;
    try {
      await grantAiConsent(() => this.#authConfig(), {
        connectionId: this._connection.id,
        siteRootKey: this._siteScopeKey,
        dataCategories: this._consentCategories,
        policyVersion: this._consentPolicy?.policyVersion,
        acknowledged: true,
      });
      if (!this.#studioSelectionStillCurrent(guard)) {
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        this._consentSaved = false;
        return false;
      }
      this._consentSaved = true;
      return true;
    } catch (error) {
      this._error = this.#errorMessage(error);
      return false;
    } finally {
      this._busy = false;
    }
  }

  async #enableOnFinish(): Promise<boolean> {
    if (!this._connection) return false;
    const ready = this.#readiness();
    if (!ready.authenticationVerified) {
      this._error = this.localize.term("contentStudio_aiWizardVerifyRequired");
      return false;
    }
    if (!ready.readyToEnable) {
      this._error = this.localize.term("contentStudio_aiWizardReadyNo");
      return false;
    }
    if (this._connection.enabled) return true;

    const guard = this.#captureLiveStudioGuard();
    this._busy = true;
    try {
      this._connection = await setAiConnectionEnabled(
        () => this.#authConfig(),
        this._connection.id,
        true,
        this._connection.revision,
      );
      if (!this.#studioSelectionStillCurrent(guard)) {
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        return false;
      }
      return true;
    } catch (error) {
      this._error = this.#errorMessage(error);
      return false;
    } finally {
      this._busy = false;
    }
  }

  #readiness() {
    return evaluateConnectionReadiness({
      connectionSaved: !!this._connection,
      credentialState: this._connection?.credentialState,
      testHealthy: this._testResult?.healthy,
      modelsDiscovered: (this._models?.models.length ?? 0) > 0,
      modelId: this._modelId || this._connection?.modelId,
      consentActive: this._consentSaved,
      enabled: this._connection?.enabled,
      status: this._connection?.status,
      keyRingAllowed: this.data?.keyRingAllowed,
      providerInstalled: this._connection?.providerInstalled ?? true,
    });
  }

  override render() {
    const editing = this.data?.mode === "edit";
    const headline = editing
      ? this.localize.term("contentStudio_aiConnectionEdit")
      : this.localize.term("contentStudio_aiWizardTitle");
    return html`
      <umb-body-layout headline=${headline} data-testid="cs-ai-connection-wizard">
        <div class="wizard">
          ${this.#renderStepper()}
          ${this._error ? html`<p class="error" role="alert">${this._error}</p>` : nothing}
          ${!this.data?.keyRingAllowed && this.#needsSecret()
            ? html`<p class="warn" role="status">${this.localize.term("contentStudio_aiKeyRingBlocked")}</p>`
            : nothing}
          ${this.#renderStep()}
        </div>
        <div slot="actions">
          <uui-button look="secondary" data-testid="cs-ai-wizard-cancel" @click=${() => void this.#cancel()}
            >${this.localize.term("contentStudio_aiConnectionCancel")}</uui-button
          >
          ${this.#canGoBack()
            ? html`<uui-button look="secondary" data-testid="cs-ai-wizard-back" .disabled=${this._busy} @click=${() => this.#goBack()}
                >${this.localize.term("contentStudio_aiWizardBack")}</uui-button
              >`
            : nothing}
          <uui-button
            look="primary"
            color="positive"
            data-testid="cs-ai-wizard-next"
            .state=${this._busy ? "waiting" : undefined}
            @click=${() => void this.#goNext()}
            >${this._step === "review"
              ? this.localize.term("contentStudio_aiWizardDone")
              : this.localize.term("contentStudio_aiWizardNext")}</uui-button
          >
        </div>
      </umb-body-layout>
    `;
  }

  #renderStepper() {
    const labels: Record<AiConnectionWizardStepId, string> = {
      provider: this.localize.term("contentStudio_aiWizardStepProvider"),
      credentials: this.localize.term("contentStudio_aiWizardStepCredentials"),
      verify: this.localize.term("contentStudio_aiWizardStepVerify"),
      scope: this.localize.term("contentStudio_aiWizardStepScope"),
      consent: this.localize.term("contentStudio_aiWizardStepConsent"),
      review: this.localize.term("contentStudio_aiWizardStepReview"),
    };
    return html`<ol class="steps" aria-label=${this.localize.term("contentStudio_aiWizardTitle")}>
      ${(Object.keys(labels) as AiConnectionWizardStepId[]).map((id, index) => {
        const active = id === this._step;
        return html`<li class=${active ? "active" : ""}>
          <span class="num">${index + 1}</span>
          <span>${labels[id]}</span>
        </li>`;
      })}
    </ol>`;
  }

  #renderStep() {
    switch (this._step) {
      case "provider":
        return this.#renderProviderStep();
      case "credentials":
        return this.#renderCredentialsStep();
      case "verify":
        return this.#renderVerifyStep();
      case "scope":
        return this.#renderScopeStep();
      case "consent":
        return this.#renderConsentStep();
      case "review":
        return this.#renderReviewStep();
      default:
        return nothing;
    }
  }

  #renderProviderStep() {
    const providers = this.data?.providers ?? [];
    if (!providers.length) {
      return html`<div class="empty" role="status" data-testid="cs-ai-wizard-no-providers">
        <p>${this.localize.term("contentStudio_aiProvidersEmpty")}</p>
        <p class="meta">${this.localize.term("contentStudio_aiProvidersInstallHint")}</p>
      </div>`;
    }
    return html`
      <section data-testid="cs-ai-wizard-provider">
        <h3>${this.localize.term("contentStudio_aiWizardStepProvider")}</h3>
        <p class="meta">${this.localize.term("contentStudio_aiWizardProviderHelp")}</p>
        <div class="choices">
          ${providers.map(
            (p) => html`<label class="choice ${this._providerId === p.providerId ? "selected" : ""}" data-testid=${`cs-ai-wizard-provider-${p.providerId}`}>
              <input
                type="radio"
                name="provider"
                .checked=${this._providerId === p.providerId}
                @change=${() => {
                  this._providerId = p.providerId;
                  this.#applyProviderDefaults(p);
                }}
              />
              <span>
                <strong>${p.displayName}</strong>
                <span class="meta">${p.description}</span>
              </span>
            </label>`,
          )}
        </div>
        ${this.#renderAuthStrategies()}
      </section>
    `;
  }

  #renderAuthStrategies() {
    const account = this.#accountOptions();
    return html`
      <h4>${this.localize.term("contentStudio_aiWizardAuthStrategy")}</h4>
      <div class="choices">
        <label class="choice ${this._authStrategy === "api-key" ? "selected" : ""}">
          <input
            type="radio"
            name="authStrategy"
            .checked=${this._authStrategy === "api-key"}
            @change=${() => (this._authStrategy = "api-key")}
          />
          <span>
            <strong>${this.localize.term("contentStudio_aiWizardAuthApiKey")}</strong>
            <span class="meta">${this.localize.term("contentStudio_aiWizardAuthApiKeyHelp")}</span>
          </span>
        </label>
        ${account.map(
          (opt) => html`<label
            class="choice ${this._authStrategy === "oauth-account" ? "selected" : ""} ${opt.operational ? "" : "disabled"}"
            data-testid="cs-ai-wizard-auth-oauth">
            <input
              type="radio"
              name="authStrategy"
              .checked=${this._authStrategy === "oauth-account"}
              .disabled=${!opt.operational}
              @change=${() => {
                if (opt.operational) this._authStrategy = "oauth-account";
              }}
            />
            <span>
              <strong>${opt.displayName}</strong>
              <span class="badge">${opt.statusLabel}</span>
              <span class="meta">${opt.explanation}</span>
            </span>
          </label>`,
        )}
      </div>
    `;
  }

  #renderCredentialsStep() {
    const provider = this.#provider();
    const simplified = this.#simplified();
    const advancedFields = (provider?.configurationFields ?? []).filter((f) => f.kind !== "Password");
    const isTrustedLocal = this._authenticationMode === "TrustedLocalEndpoint";
    return html`
      <section data-testid="cs-ai-wizard-credentials">
        <h3>${this.localize.term("contentStudio_aiWizardStepCredentials")}</h3>
        ${this._connection && !this._connection.enabled
          ? html`<p class="warn" role="status" data-testid="cs-ai-wizard-pending">
              ${this.localize.term("contentStudio_aiWizardPendingDisabled")}
            </p>`
          : nothing}
        <label>
          <span>${this.localize.term("contentStudio_aiConnectionName")}</span>
          <uui-input
            data-testid="cs-ai-wizard-name"
            .value=${this._displayName}
            @input=${(e: Event) => {
              this._displayName = (e.target as HTMLInputElement).value;
              this.#markCredentialsDirty();
            }}
            required></uui-input>
        </label>

        ${!simplified
          ? html`
              <label>
                <span>${this.localize.term("contentStudio_aiConnectionEndpoint")}</span>
                <uui-input
                  data-testid="cs-ai-wizard-endpoint"
                  .value=${this._endpointBaseUrl}
                  @input=${(e: Event) => {
                    this._endpointBaseUrl = (e.target as HTMLInputElement).value;
                    this.#markCredentialsDirty();
                  }}
                  required></uui-input>
              </label>
              ${!isTrustedLocal
                ? html`<label>
                    <span>${this.localize.term("contentStudio_aiConnectionAuthMode")}</span>
                    <select
                      .value=${this._authenticationMode}
                      @change=${(e: Event) => {
                        this._authenticationMode = (e.target as HTMLSelectElement).value;
                        this.#markCredentialsDirty();
                      }}>
                      ${(provider?.authenticationModes ?? ["ApiKeyHeader"]).map(
                        (mode) => html`<option value=${mode}>${mode}</option>`,
                      )}
                    </select>
                  </label>`
                : html`<p class="meta">${this.localize.term("contentStudio_aiWizardTrustedLocalHelp")}</p>`}
            `
          : html`<p class="meta">${this.localize.term("contentStudio_aiWizardOpenAiEndpointFixed")}</p>`}

        ${this.data?.mode === "edit" && this.#needsSecret()
          ? html`<label class="check">
              <uui-checkbox
                data-testid="cs-ai-wizard-replace-secret"
                .checked=${this._replaceSecret}
                @change=${(e: Event) => {
                  this._replaceSecret = (e.target as HTMLInputElement).checked;
                  if (this._replaceSecret) this.#markCredentialsDirty();
                }}>
                ${this.localize.term("contentStudio_aiConnectionReplaceSecret")}
              </uui-checkbox>
            </label>`
          : nothing}

        ${this.#needsSecret() && (this.data?.mode !== "edit" || this._replaceSecret)
          ? html`<label>
              <span>${this.localize.term("contentStudio_aiConnectionSecret")}</span>
              <uui-input
                data-testid="cs-ai-wizard-secret"
                type="password"
                autocomplete="new-password"
                .value=${this._secret}
                @input=${(e: Event) => {
                  this._secret = (e.target as HTMLInputElement).value;
                  this.#markCredentialsDirty();
                }}
                placeholder=${this.localize.term("contentStudio_aiConnectionSecretPlaceholder")}></uui-input>
              <span class="meta">${this.localize.term("contentStudio_aiConnectionSecretHelp")}</span>
            </label>`
          : this.data?.mode === "edit" && this.#needsSecret()
            ? html`<p class="meta" data-testid="cs-ai-wizard-credential-preserved">${this.localize.term("contentStudio_aiWizardCredentialPreserved")}</p>`
            : nothing}

        ${advancedFields.length
          ? html`
              <uui-button look="secondary" @click=${() => (this._showAdvanced = !this._showAdvanced)}
                >${this._showAdvanced
                  ? this.localize.term("contentStudio_aiWizardHideAdvanced")
                  : this.localize.term("contentStudio_aiWizardShowAdvanced")}</uui-button
              >
              ${this._showAdvanced
                ? advancedFields.map(
                    (field) => html`<label>
                      <span>${field.label}${field.required ? " *" : ""}</span>
                      <uui-input
                        .value=${this._fieldValues[field.fieldId] ?? ""}
                        .placeholder=${field.placeholder ?? ""}
                        @input=${(e: Event) => {
                          this._fieldValues = {
                            ...this._fieldValues,
                            [field.fieldId]: (e.target as HTMLInputElement).value,
                          };
                          this.#markCredentialsDirty();
                        }}></uui-input>
                      ${field.helpText ? html`<span class="meta">${field.helpText}</span>` : nothing}
                    </label>`,
                  )
                : nothing}
            `
          : nothing}
      </section>
    `;
  }

  #renderVerifyStep() {
    const models = this._models?.models ?? [];
    const verified = this._testResult?.healthy === true;
    return html`
      <section data-testid="cs-ai-wizard-verify">
        <h3>${this.localize.term("contentStudio_aiWizardStepVerify")}</h3>
        <p class="meta">${this.localize.term("contentStudio_aiWizardVerifyHelp")}</p>
        <uui-button
          look="primary"
          data-testid="cs-ai-wizard-run-verify"
          .state=${this._busy ? "waiting" : undefined}
          @click=${() => void this.#runVerify()}
          >${this.localize.term("contentStudio_aiConnectionTest")}</uui-button
        >
        ${this._testResult
          ? html`<p class=${this._testResult.healthy ? "ok" : "warn"} role="status" data-testid="cs-ai-wizard-verify-result">
              ${sanitizeProviderMessage(this._testResult.message) ||
              (this._testResult.healthy
                ? this.localize.term("contentStudio_aiConnectionTestOk")
                : this.localize.term("contentStudio_aiConnectionTestFailed"))}
              ${this._testResult.testedUtc
                ? html`<span class="meta"> · ${this._testResult.testedUtc}</span>`
                : nothing}
            </p>`
          : nothing}
        ${models.length
          ? html`
              <p class="meta">${this.localize.term("contentStudio_aiWizardModelDiscoveryNote")}</p>
              <label>
                <span>${this.localize.term("contentStudio_aiConnectionModel")}</span>
                <select
                  data-testid="cs-ai-wizard-model"
                  .value=${this._modelId}
                  @change=${(e: Event) => (this._modelId = (e.target as HTMLSelectElement).value)}>
                  ${models.map(
                    (m) => html`<option value=${m.modelId}>
                      ${m.displayName}${modelLooksStructuredCapable(m.capabilityTags)
                        ? ""
                        : ` (${this.localize.term("contentStudio_aiWizardModelLimited")})`}
                    </option>`,
                  )}
                </select>
              </label>
            `
          : verified
            ? html`<label>
                <span>${this.localize.term("contentStudio_aiConnectionModel")}</span>
                <uui-input
                  data-testid="cs-ai-wizard-model-manual"
                  .value=${this._modelId}
                  @input=${(e: Event) => (this._modelId = (e.target as HTMLInputElement).value)}></uui-input>
                <span class="meta">${this.localize.term("contentStudio_aiWizardManualModelHelp")}</span>
              </label>`
            : html`<p class="meta">${this.localize.term("contentStudio_aiWizardManualModelBlocked")}</p>`}
      </section>
    `;
  }

  #renderScopeStep() {
    const websites = this.data?.websites ?? [];
    const allowWide = this.data?.allowInstallationWide !== false;
    return html`
      <section data-testid="cs-ai-wizard-scope">
        <h3>${this.localize.term("contentStudio_aiWizardStepScope")}</h3>
        <p class="meta">${this.localize.term("contentStudio_aiWizardScopeHelp")}</p>
        <label>
          <span>${this.localize.term("contentStudio_aiWizardWebsiteScope")}</span>
          <select
            data-testid="cs-ai-wizard-scope-select"
            .value=${this._siteScopeKey}
            @change=${(e: Event) => {
              // Editable connection scope — does not invalidate Studio selection guard.
              this._siteScopeKey = (e.target as HTMLSelectElement).value;
            }}>
            ${allowWide
              ? html`<option value=${INSTALLATION_WIDE_SCOPE}>
                  ${this.localize.term("contentStudio_aiWizardScopeInstallation")}
                </option>`
              : nothing}
            ${websites.map(
              (w) => html`<option value=${w.key}>${w.name || w.key}</option>`,
            )}
          </select>
        </label>
      </section>
    `;
  }

  #renderConsentStep() {
    const policy = this._consentPolicy;
    return html`
      <section data-testid="cs-ai-wizard-consent">
        <h3>${this.localize.term("contentStudio_aiWizardStepConsent")}</h3>
        ${!policy
          ? html`<uui-loader></uui-loader>`
          : html`
              <h4>${policy.title}</h4>
              ${policy.paragraphs.map((p) => html`<p>${p}</p>`)}
              <p class="meta">${this.localize.term("contentStudio_aiConsentDestination", this._connection?.endpointHost ?? "")}</p>
              <p class="meta">${this.localize.term("contentStudio_aiWizardConsentCharges")}</p>
              <fieldset>
                <legend>${this.localize.term("contentStudio_aiConsentCategories")}</legend>
                ${policy.dataCategories.map(
                  (cat) => html`<label class="check">
                    <uui-checkbox
                      .checked=${this._consentCategories.includes(cat.id)}
                      @change=${(e: Event) => {
                        const checked = (e.target as HTMLInputElement).checked;
                        this._consentCategories = checked
                          ? [...new Set([...this._consentCategories, cat.id])]
                          : this._consentCategories.filter((id) => id !== cat.id);
                      }}
                      >${cat.label}</uui-checkbox
                    >
                  </label>`,
                )}
              </fieldset>
              ${policy.neverSent?.length
                ? html`<p class="meta">${this.localize.term("contentStudio_aiConsentNeverSent")} ${policy.neverSent.join(", ")}</p>`
                : nothing}
              <label class="check">
                <uui-checkbox
                  data-testid="cs-ai-wizard-consent-ack"
                  .checked=${this._consentAck}
                  @change=${(e: Event) => (this._consentAck = (e.target as HTMLInputElement).checked)}
                  >${policy.acknowledgement}</uui-checkbox
                >
              </label>
            `}
      </section>
    `;
  }

  #renderReviewStep() {
    const ready = this.#readiness();
    const rows: Array<[string, boolean]> = [
      [this.localize.term("contentStudio_aiWizardReadyConfig"), ready.configurationSaved],
      [this.localize.term("contentStudio_aiWizardReadyCredentials"), ready.credentialsConfigured],
      [this.localize.term("contentStudio_aiWizardReadyVerified"), ready.authenticationVerified],
      [this.localize.term("contentStudio_aiWizardReadyModels"), ready.modelDiscoverySucceeded],
      [this.localize.term("contentStudio_aiWizardReadyModelSelected"), ready.modelSelected],
      [this.localize.term("contentStudio_aiWizardReadyConsent"), ready.consentRecorded],
      [this.localize.term("contentStudio_aiWizardReadyOperational"), ready.operationallyAvailable],
    ];
    return html`
      <section data-testid="cs-ai-wizard-review">
        <h3>${this.localize.term("contentStudio_aiWizardStepReview")}</h3>
        <ul class="readiness">
          ${rows.map(
            ([label, ok]) => html`<li class=${ok ? "ok" : "warn"}>
              <strong>${ok ? "✓" : "•"}</strong> ${label}
            </li>`,
          )}
        </ul>
        ${ready.operationallyAvailable
          ? html`<p class="ok">${this.localize.term("contentStudio_aiWizardReadyYes")}</p>`
          : ready.readyToEnable
            ? html`<p class="ok" data-testid="cs-ai-wizard-will-enable">${this.localize.term("contentStudio_aiWizardReadyWillEnable")}</p>`
            : html`<p class="warn">${this.localize.term("contentStudio_aiWizardReadyNo")}</p>`}
      </section>
    `;
  }

  static override styles = css`
    .wizard {
      display: grid;
      gap: var(--uui-size-space-4);
      padding: var(--uui-size-space-5);
    }
    .steps {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
      list-style: none;
      padding: 0;
      margin: 0;
    }
    .steps li {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: center;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-font-size-small);
    }
    .steps li.active {
      color: var(--uui-color-text);
      font-weight: 600;
    }
    .num {
      display: inline-flex;
      width: 1.4rem;
      height: 1.4rem;
      align-items: center;
      justify-content: center;
      border-radius: 50%;
      border: 1px solid var(--uui-color-border);
    }
    section {
      display: grid;
      gap: var(--uui-size-space-3);
    }
    label {
      display: grid;
      gap: var(--uui-size-space-1);
    }
    .choices {
      display: grid;
      gap: var(--uui-size-space-3);
    }
    .choice {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }
    .choice.selected {
      border-color: var(--uui-color-focus);
    }
    .choice.disabled {
      opacity: 0.75;
    }
    .badge {
      display: inline-block;
      margin-left: var(--uui-size-space-2);
      font-size: var(--uui-font-size-small);
      color: var(--uui-color-text-alt);
    }
    .check {
      display: block;
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-font-size-small);
    }
    .readiness {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-2);
    }
    .error,
    .warn {
      color: var(--uui-color-danger);
    }
    .ok {
      color: var(--uui-color-positive);
    }
  `;
}

export default ContentStudioAiConnectionFormModalElement;
