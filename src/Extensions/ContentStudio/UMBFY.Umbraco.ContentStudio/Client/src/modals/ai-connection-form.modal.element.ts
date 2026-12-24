import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  createAiConnection,
  deleteAiConnection,
  discoverAiModels,
  fetchAiConsentPolicy,
  fetchAiConsents,
  grantAiConsent,
  replaceAiCredential,
  setAiConnectionEnabled,
  testAiConnection,
  updateAiConnection,
  type AiConnectionTestResult,
  type AiConnectionView,
  type AiConnectionWriteRequest,
  type AiConsentPolicyView,
  type AiConsentView,
  type AiModelDiscoveryResult,
} from "../api/content-studio-ai-connections.api.js";
import type { ContentStudioAiProviderDto } from "../api/content-studio-ai-providers.api.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  requestErrorKind,
  type ContentStudioAuthConfig,
} from "../api/content-studio-http.js";
import {
  captureStudioSelection,
  claimCreatedConnectionOwnership,
  consentCategoriesChanged,
  defaultAuthenticationMode,
  defaultEndpointForProvider,
  evaluateConnectionReadiness,
  finishIntentShouldEnable,
  INSTALLATION_WIDE_SCOPE,
  isActiveConsentAlreadyExistsConflict,
  isSecuritySensitiveConnectionChange,
  isStudioSelectionCurrent,
  matchingActiveConsent,
  modelLooksStructuredCapable,
  previousWizardStep,
  resolveConsentGrantConflict,
  resolveFinishEnablementIntent,
  shouldAbortConsentMutation,
  sanitizeProviderMessage,
  settingsRecordChanged,
  shouldCleanupCreatedConnection,
  shouldDeleteAfterCancelledEnable,
  shouldDisableAfterCancelledEnable,
  shouldDisableBeforeSecurityEdit,
  shouldInvalidateConsent,
  shouldReconcileCancelledEnablement,
  usesSimplifiedCredentialForm,
  wizardStepIndex,
  type AiAuthStrategy,
  type AiConnectionWizardStepId,
  type StudioSelectionSnapshot,
  type WizardCreatedOwnership,
} from "../components/studio/ai-connection-wizard.js";
import type {
  AiConnectionFormModalData,
  AiConnectionFormModalValue,
} from "./ai-connection-form.modal.token.js";

const AUTH_MODE_TERMS: Record<string, string> = {
  ApiKeyHeader: "contentStudio_aiAuthModeApiKeyHeader",
  BearerToken: "contentStudio_aiAuthModeBearerToken",
  TrustedLocalEndpoint: "contentStudio_aiAuthModeTrustedLocal",
};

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
  @state() private _lifecycleNote?: string;
  /** Explicit user request to enable an intentionally disabled connection on Finish. */
  @state() private _requestEnableOnFinish = false;

  /** Parent Studio selection captured once at open — never silently replaced. */
  #parentStudioGuard?: StudioSelectionSnapshot;
  #ownership?: WizardCreatedOwnership;
  #setupCompleted = false;
  #cancelledOrDisconnected = false;
  #cleanupInFlight = false;
  #alreadyCleaned = false;
  #cleanupFailed = false;
  /** Enabled at edit open — may restore only after verified security edit. */
  #wasEnabledAtEditOpen = false;
  #disabledForSecurityEdit = false;
  #baselineEndpoint = "";
  #baselineAuthMode = "";
  #baselineSettings: Record<string, string> = {};
  #baselineSiteScope = INSTALLATION_WIDE_SCOPE;
  #consentedSiteScope?: string;
  #consentedPolicyVersion?: string;
  #consentedCategories?: string[];
  #securityDirty = false;
  #verifyAbort?: AbortController;
  /** Serialises Finish enablement with cancel/cleanup so they cannot race unsafely. */
  #enableInFlight?: Promise<boolean>;
  #enabledByThisFinish = false;

  override connectedCallback(): void {
    super.connectedCallback();
    this.#parentStudioGuard = captureStudioSelection(this.#liveStudioSelection());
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
      this.#wasEnabledAtEditOpen = connection.enabled;
      this.#baselineEndpoint = connection.endpointBaseUrl;
      this.#baselineAuthMode = connection.authenticationMode;
      this.#baselineSettings = { ...connection.settings };
      this.#baselineSiteScope = connection.siteScopeKey || INSTALLATION_WIDE_SCOPE;
    } else {
      const first = this.data?.providers[0];
      if (first) {
        this._providerId = first.providerId;
        this.#applyProviderDefaults(first);
      }
      const selected = (this.data?.selectedSiteRootKey ?? "").trim();
      this._siteScopeKey = selected || INSTALLATION_WIDE_SCOPE;
      this.#baselineSiteScope = this._siteScopeKey;
    }
  }

  override disconnectedCallback(): void {
    // Successful Finish already set #setupCompleted — do not reverse enablement on disconnect.
    const setupAlreadyCompleted = this.#setupCompleted;
    this.#cancelledOrDisconnected = true;
    this.#verifyAbort?.abort();
    this.#clearSensitiveFrontendState();
    void (async () => {
      if (this.#enableInFlight) {
        try {
          await this.#enableInFlight;
        } catch {
          /* enablement errors handled in #runEnableOnFinish */
        }
      }
      if (setupAlreadyCompleted || this.#setupCompleted) {
        // Completed setup: never disable/delete on modal disconnect.
        return;
      }
      await this.#reconcileCancelledEnablement();
      await this.#cleanupOwnedCreateIfNeeded();
    })();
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
    this.#securityDirty = true;
    this.#baselineEndpoint = this._endpointBaseUrl;
    this.#baselineAuthMode = this._authenticationMode;
    this.#baselineSettings = {};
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
    const detail = formatContentStudioValidationError(error, "");
    if (detail) return detail;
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

  /** Validates the original parent Studio guard against the live Studio selection. */
  #parentStudioStillCurrent(): boolean {
    if (!this.#parentStudioGuard) return true;
    return isStudioSelectionCurrent(this.#parentStudioGuard, this.#liveStudioSelection());
  }

  #invalidateVerificationAndConsent(): void {
    this._testResult = undefined;
    this._models = undefined;
    this.#invalidateConsentOnly();
  }

  #clearSensitiveFrontendState(): void {
    this._secret = "";
    this._replaceSecret = false;
  }

  #markSecurityDirty(): void {
    this.#securityDirty = true;
    this.#invalidateVerificationAndConsent();
  }

  #invalidateConsentOnly(): void {
    this._consentSaved = false;
    this._consentAck = false;
    this.#consentedSiteScope = undefined;
    this.#consentedPolicyVersion = undefined;
    this.#consentedCategories = undefined;
  }

  async #cleanupOwnedCreateIfNeeded(): Promise<boolean> {
    // Never delete existing connections — only session-created unfinished ownership rows.
    const studioGuardStale = !this.#parentStudioStillCurrent();
    if (
      !shouldCleanupCreatedConnection({
        ownership: this.#ownership,
        setupCompleted: this.#setupCompleted,
        alreadyCleaned: this.#alreadyCleaned,
        cancelledOrDisconnected: this.#cancelledOrDisconnected,
        studioGuardStale,
      })
    ) {
      return this.#alreadyCleaned;
    }
    if (this.#cleanupInFlight) return this.#alreadyCleaned;

    this.#cleanupInFlight = true;
    const ownership = this.#ownership!;
    try {
      // Prefer the latest persisted revision (e.g. after a late enable response).
      let revision = this._connection?.revision ?? ownership.revision;
      if (this._connection?.enabled || this.#enabledByThisFinish) {
        const disabled = await setAiConnectionEnabled(
          () => this.#authConfig(),
          ownership.connectionId,
          false,
          revision,
        );
        this._connection = disabled;
        revision = disabled.revision;
        this.#enabledByThisFinish = false;
      }
      await deleteAiConnection(() => this.#authConfig(), ownership.connectionId, revision);
      this.#alreadyCleaned = true;
      this.#ownership = undefined;
      this._connection = undefined;
      this.#cleanupFailed = false;
      return true;
    } catch {
      this.#cleanupFailed = true;
      // Disabled orphans are safer than enabled ones. Operators can delete from Settings › AI.
      this._lifecycleNote = this.localize.term("contentStudio_aiWizardCleanupFailed");
      this._error = this.localize.term("contentStudio_aiWizardCleanupFailed");
      return false;
    } finally {
      this.#cleanupInFlight = false;
    }
  }

  /**
   * Revert a late Finish enablement when the wizard was cancelled mid-flight.
   * Never touches successfully completed setups or connections that were already enabled
   * before this wizard opened.
   */
  async #reconcileCancelledEnablement(): Promise<void> {
    const studioGuardStale = !this.#parentStudioStillCurrent();
    if (
      !shouldReconcileCancelledEnablement({
        hasConnection: !!this._connection,
        setupCompleted: this.#setupCompleted,
        cancelledOrDisconnected: this.#cancelledOrDisconnected,
        studioGuardStale,
      })
    ) {
      return;
    }

    // Owned unfinished creates are cleaned up separately (delete path).
    if (
      shouldDeleteAfterCancelledEnable({
        hasSessionCreateOwnership: !!this.#ownership,
        setupCompleted: this.#setupCompleted,
      })
    ) {
      await this.#cleanupOwnedCreateIfNeeded();
      return;
    }

    // Only reverse enablement that THIS Finish call just applied — never pre-existing enabled state.
    if (
      shouldDisableAfterCancelledEnable({
        hasSessionCreateOwnership: !!this.#ownership,
        enabledByThisFinish: this.#enabledByThisFinish,
      })
    ) {
      try {
        this._connection = await setAiConnectionEnabled(
          () => this.#authConfig(),
          this._connection!.id,
          false,
          this._connection!.revision,
        );
        this.#enabledByThisFinish = false;
      } catch {
        this.#cleanupFailed = true;
        this._lifecycleNote = this.localize.term("contentStudio_aiWizardCleanupFailed");
        this._error = this.localize.term("contentStudio_aiWizardCleanupFailed");
      }
    }
  }

  async #cancel(): Promise<void> {
    this.#cancelledOrDisconnected = true;
    this.#verifyAbort?.abort();
    // Wait for in-flight Finish enablement so cleanup can use the persisted revision.
    if (this.#enableInFlight) {
      try {
        await this.#enableInFlight;
      } catch {
        // Enablement errors are handled inside #enableOnFinish.
      }
    }
    await this.#reconcileCancelledEnablement();
    await this.#cleanupOwnedCreateIfNeeded();
    this.#clearSensitiveFrontendState();
    // Security edits that already replaced credentials cannot restore the prior secret.
    if (this.#disabledForSecurityEdit && this._connection && !this._connection.enabled) {
      this._lifecycleNote = this.localize.term("contentStudio_aiWizardEditCancelLeftDisabled");
    }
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
      if (this.#cancelledOrDisconnected) return;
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
    if (!this.#parentStudioStillCurrent()) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }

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
        const created = await createAiConnection(() => this.#authConfig(), body);
        // Claim ownership immediately before post-create stale/cancel checks.
        this._connection = created;
        this.#ownership = claimCreatedConnectionOwnership(created);
        this.#clearSensitiveFrontendState();
        this.#securityDirty = false;
        this.#invalidateVerificationAndConsent();

        if (this.#cancelledOrDisconnected || !this.#parentStudioStillCurrent()) {
          await this.#cleanupOwnedCreateIfNeeded();
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          return false;
        }
      } else {
        const endpointChanged =
          (this._endpointBaseUrl || this._connection.endpointBaseUrl).trim() !==
          (this.#baselineEndpoint || this._connection.endpointBaseUrl).trim();
        const authenticationModeChanged = this._authenticationMode !== this.#baselineAuthMode;
        const settingsChanged = settingsRecordChanged(settings, this.#baselineSettings);
        const securitySensitive = isSecuritySensitiveConnectionChange({
          replaceSecret: this._replaceSecret && this.#needsSecret(),
          endpointChanged,
          authenticationModeChanged,
          settingsChanged,
        });

        if (
          shouldDisableBeforeSecurityEdit({
            currentlyEnabled: this._connection.enabled,
            securitySensitive,
          })
        ) {
          this._connection = await setAiConnectionEnabled(
            () => this.#authConfig(),
            this._connection.id,
            false,
            this._connection.revision,
          );
          this.#disabledForSecurityEdit = true;
          this._lifecycleNote = this.localize.term("contentStudio_aiWizardDisabledForSecurityEdit");
        }

        // Credential replacement must succeed before unrelated configuration updates.
        // Prior secrets are not recoverable after replace — never claim silent rollback.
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

        if (this.#cancelledOrDisconnected || !this.#parentStudioStillCurrent()) {
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          return false;
        }

        // Metadata-only edits preserve enablement; security edits stay disabled until Finish.
        const enabled = securitySensitive || this.#disabledForSecurityEdit
          ? false
          : this.data?.mode === "edit"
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

        if (securitySensitive || this.#securityDirty) {
          this.#invalidateVerificationAndConsent();
        }
        this.#securityDirty = false;
        this.#baselineEndpoint = this._connection.endpointBaseUrl;
        this.#baselineAuthMode = this._connection.authenticationMode;
        this.#baselineSettings = { ...this._connection.settings };
      }

      if (!this.#parentStudioStillCurrent()) {
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        if (this.#ownership) await this.#cleanupOwnedCreateIfNeeded();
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

  async #runVerify(): Promise<void> {
    if (!this._connection || this._busy) return;
    if (!this.#parentStudioStillCurrent()) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return;
    }
    this.#verifyAbort?.abort();
    this.#verifyAbort = new AbortController();
    const signal = this.#verifyAbort.signal;
    const connectionId = this._connection.id;
    this._busy = true;
    this._error = undefined;
    this._testResult = undefined;
    this._models = undefined;
    try {
      this._testResult = await testAiConnection(() => this.#authConfig(), connectionId, signal);
      if (signal.aborted || this._connection?.id !== connectionId) return;
      if (!this.#parentStudioStillCurrent()) {
        this._testResult = undefined;
        this._models = undefined;
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        return;
      }
      if (this._testResult.healthy && this.#provider()?.capabilities.modelListing) {
        this._models = await discoverAiModels(() => this.#authConfig(), connectionId, signal);
        if (signal.aborted || this._connection?.id !== connectionId) return;
        if (!this.#parentStudioStillCurrent()) {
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
    if (!this.#parentStudioStillCurrent()) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }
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
      if (!this.#parentStudioStillCurrent()) {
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
    if (!this.#parentStudioStillCurrent()) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }
    const previousScope = this.#baselineSiteScope;
    const scopeChanged = this._siteScopeKey !== previousScope;
    // Only compare against a known consented scope — undefined means "not recorded in this
    // session yet", not "scope diverged". Hydration from the server fills the baseline.
    const consentedScopeChanged =
      this.#consentedSiteScope !== undefined && this._siteScopeKey !== this.#consentedSiteScope;
    if (
      shouldInvalidateConsent({
        siteScopeChanged: scopeChanged || consentedScopeChanged,
      })
    ) {
      this.#invalidateConsentOnly();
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
      // Never replace the original parent Studio guard with the live selection here.
      if (!this.#parentStudioStillCurrent()) {
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        return false;
      }
      this.#baselineSiteScope = this._siteScopeKey;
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
      if (
        shouldInvalidateConsent({
          policyVersionChanged:
            !!this.#consentedPolicyVersion &&
            this.#consentedPolicyVersion !== this._consentPolicy.policyVersion,
        })
      ) {
        this.#invalidateConsentOnly();
      }
      if (!this._consentCategories.length && this._consentPolicy.dataCategories.length) {
        this._consentCategories = this._consentPolicy.dataCategories.map((c) => c.id);
      }
      // Hydrate session baselines from the exact-scope active consent only — never from
      // installation-wide when the wizard is scoped to an individual website.
      if (this._connection && this.#consentedSiteScope === undefined) {
        const existing = await fetchAiConsents(() => this.#authConfig(), this._connection.id);
        if (this.#cancelledOrDisconnected || !this.#parentStudioStillCurrent()) {
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          return;
        }
        const active = matchingActiveConsent({
          consents: existing,
          connectionId: this._connection.id,
          siteRootKey: this._siteScopeKey,
          policyVersion: this._consentPolicy.policyVersion,
          dataCategories: this._consentCategories.length
            ? this._consentCategories
            : this._consentPolicy.dataCategories.map((c) => c.id),
          destinationHost: this._connection.endpointHost,
        });
        if (active) {
          this.#consentedSiteScope = active.siteRootKey;
          this.#consentedPolicyVersion = active.policyVersion;
          this.#consentedCategories = [...active.dataCategories];
          if (!this._consentCategories.length) {
            this._consentCategories = [...active.dataCategories];
          }
        }
      }
    } catch (error) {
      this._error = this.#errorMessage(error);
    }
  }

  #markConsentSaved(from?: AiConsentView): void {
    this._consentSaved = true;
    this.#consentedSiteScope = from?.siteRootKey ?? this._siteScopeKey;
    this.#consentedPolicyVersion = from?.policyVersion ?? this._consentPolicy?.policyVersion;
    this.#consentedCategories = from ? [...from.dataCategories] : [...this._consentCategories];
  }

  #consentSessionStillValid(): boolean {
    return !shouldAbortConsentMutation({
      cancelledOrDisconnected: this.#cancelledOrDisconnected,
      parentStudioStillCurrent: this.#parentStudioStillCurrent(),
    });
  }

  async #saveConsent(): Promise<boolean> {
    if (!this._connection) return false;
    // uui-checkbox may visually check before Lit state catches up — trust the live control.
    if (!this._consentAck) {
      const ack = this.renderRoot?.querySelector(
        '[data-testid="cs-ai-wizard-consent-ack"]',
      ) as (HTMLInputElement & { checked?: boolean }) | null;
      this._consentAck = !!(ack?.checked ?? ack?.hasAttribute("checked"));
    }
    if (!this._consentAck || !this._consentCategories.length) {
      this._error = this.localize.term("contentStudio_aiConsentIncomplete");
      return false;
    }
    if (!this._consentPolicy?.policyVersion?.trim()) {
      this._error = this.localize.term("contentStudio_aiConsentPolicyRequired");
      return false;
    }
    if (!this.#consentSessionStillValid()) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }
    this._busy = true;
    try {
      const grantBody = {
        connectionId: this._connection.id,
        siteRootKey: this._siteScopeKey,
        dataCategories: this._consentCategories,
        policyVersion: this._consentPolicy.policyVersion,
        acknowledged: true,
      };

      try {
        await grantAiConsent(() => this.#authConfig(), grantBody);
      } catch (error) {
        // Non-destructive conflict handling only — never auto-revoke.
        if (
          !(error instanceof ContentStudioRequestError) ||
          !isActiveConsentAlreadyExistsConflict(error)
        ) {
          throw error;
        }

        if (!this.#consentSessionStillValid()) {
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          this._consentSaved = false;
          return false;
        }

        const existing = await fetchAiConsents(() => this.#authConfig(), this._connection.id);
        if (!this.#consentSessionStillValid()) {
          this._error = this.localize.term("contentStudio_aiWizardScopeStale");
          this._consentSaved = false;
          return false;
        }

        const resolution = resolveConsentGrantConflict({
          isRecognizedActiveConsentConflict: true,
          consents: existing,
          connectionId: this._connection.id,
          requestedSiteRootKey: this._siteScopeKey,
          installationWideScope: INSTALLATION_WIDE_SCOPE,
          policyVersion: this._consentPolicy.policyVersion,
          dataCategories: this._consentCategories,
          destinationHost: this._connection.endpointHost,
        });

        if (resolution.kind === "accept-existing") {
          if (!this.#consentSessionStillValid()) {
            this._error = this.localize.term("contentStudio_aiWizardScopeStale");
            this._consentSaved = false;
            return false;
          }
          this.#markConsentSaved(resolution.consent);
          return true;
        }

        if (resolution.kind === "existing-differs") {
          this._error = this.localize.term("contentStudio_aiConsentConflictExists");
          this._consentSaved = false;
          return false;
        }

        if (resolution.kind === "installation-wide-not-replaceable") {
          this._error = this.localize.term("contentStudio_aiConsentConflictInstallationWide");
          this._consentSaved = false;
          return false;
        }

        if (resolution.kind === "policy-required") {
          this._error = this.localize.term("contentStudio_aiConsentPolicyRequired");
          this._consentSaved = false;
          return false;
        }

        // Unrelated 409 / missing row after recognized conflict message — surface original error.
        throw error;
      }

      if (!this.#consentSessionStillValid()) {
        this._error = this.localize.term("contentStudio_aiWizardScopeStale");
        this._consentSaved = false;
        return false;
      }
      this.#markConsentSaved();
      return true;
    } catch (error) {
      this._error = this.#errorMessage(error);
      this._consentSaved = false;
      return false;
    } finally {
      this._busy = false;
    }
  }

  #finishIntent() {
    const ready = this.#readiness();
    return resolveFinishEnablementIntent({
      currentlyEnabled: !!this._connection?.enabled,
      isSessionCreate: !!this.#ownership || this.data?.mode === "create",
      wasEnabledAtEditOpen: this.#wasEnabledAtEditOpen,
      disabledForSecurityEdit: this.#disabledForSecurityEdit,
      authenticationVerified: ready.authenticationVerified,
      consentRecorded: ready.consentRecorded,
      explicitEnableRequested: this._requestEnableOnFinish,
    });
  }

  async #enableOnFinish(): Promise<boolean> {
    if (this.#enableInFlight) return this.#enableInFlight;
    const run = this.#runEnableOnFinish();
    this.#enableInFlight = run;
    try {
      return await run;
    } finally {
      if (this.#enableInFlight === run) this.#enableInFlight = undefined;
    }
  }

  async #runEnableOnFinish(): Promise<boolean> {
    if (!this._connection) return false;
    if (this.#cancelledOrDisconnected) {
      this._error = this.localize.term("contentStudio_aiWizardCancelledBeforeFinish");
      return false;
    }

    const ready = this.#readiness();
    if (!ready.authenticationVerified) {
      this._error = this.localize.term("contentStudio_aiWizardVerifyRequired");
      return false;
    }
    if (!this.#parentStudioStillCurrent()) {
      this._error = this.localize.term("contentStudio_aiWizardScopeStale");
      return false;
    }

    const intent = this.#finishIntent();
    if (intent === "skip-already-enabled") return true;

    if (intent === "preserve-disabled") {
      // Intentionally disabled connections stay disabled unless explicitly requested.
      return true;
    }

    if (!finishIntentShouldEnable(intent)) {
      this._error = this.localize.term("contentStudio_aiWizardReadyNo");
      return false;
    }

    if (!ready.readyToEnable && !this._connection.enabled) {
      this._error = this.localize.term("contentStudio_aiWizardReadyNo");
      return false;
    }

    this._busy = true;
    try {
      if (this.#cancelledOrDisconnected) {
        this._error = this.localize.term("contentStudio_aiWizardCancelledBeforeFinish");
        return false;
      }

      const enabled = await setAiConnectionEnabled(
        () => this.#authConfig(),
        this._connection.id,
        true,
        this._connection.revision,
      );
      // Always reconcile with the persisted revision from the enable response.
      this._connection = enabled;
      this.#enabledByThisFinish = true;

      if (this.#cancelledOrDisconnected || !this.#parentStudioStillCurrent()) {
        await this.#reconcileCancelledEnablement();
        this._error = this.#cancelledOrDisconnected
          ? this.localize.term("contentStudio_aiWizardCancelledBeforeFinish")
          : this.localize.term("contentStudio_aiWizardScopeStale");
        return false;
      }

      this.#disabledForSecurityEdit = false;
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
          ${this._error ? html`<p class="banner danger" role="alert">${this._error}</p>` : nothing}
          ${this._lifecycleNote
            ? html`<p class="banner warn" role="status" data-testid="cs-ai-wizard-lifecycle-note">${this._lifecycleNote}</p>`
            : nothing}
          ${this.#cleanupFailed
            ? html`<p class="banner danger" role="status" data-testid="cs-ai-wizard-cleanup-failed">
                ${this.localize.term("contentStudio_aiWizardCleanupFailed")}
              </p>`
            : nothing}
          ${!this.data?.keyRingAllowed && this.#needsSecret()
            ? html`<p class="banner warn" role="status">${this.localize.term("contentStudio_aiKeyRingBlocked")}</p>`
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
    const current = wizardStepIndex(this._step);
    return html`<ol class="steps" aria-label=${this.localize.term("contentStudio_aiWizardTitle")}>
      ${(Object.keys(labels) as AiConnectionWizardStepId[]).map((id, index) => {
        const active = id === this._step;
        const done = index < current;
        const state = active ? "active" : done ? "done" : "upcoming";
        return html`<li class=${state} aria-current=${active ? "step" : "false"}>
          <span class="num" aria-hidden="true">${done ? "✓" : index + 1}</span>
          <span class="step-label">${labels[id]}</span>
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

  #setFieldValue(fieldId: string, value: string): void {
    this._fieldValues = { ...this._fieldValues, [fieldId]: value };
    this.#markSecurityDirty();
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
          ? html`<p class="banner info" role="status" data-testid="cs-ai-wizard-pending">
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
              // Display name is metadata-only — do not invalidate verification/consent.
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
                    this.#markSecurityDirty();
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
                        this.#markSecurityDirty();
                      }}>
                      ${(provider?.authenticationModes ?? ["ApiKeyHeader"]).map(
                        (mode) => html`<option value=${mode} ?selected=${mode === this._authenticationMode}>${this.localize.term(AUTH_MODE_TERMS[mode] ?? mode)}</option>`,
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
                  if (this._replaceSecret) this.#markSecurityDirty();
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
                  this.#markSecurityDirty();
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
                      ${field.kind === "SingleSelect" && field.options?.length
                        ? html`<select
                            data-testid="cs-ai-wizard-field-${field.fieldId}"
                            @change=${(e: Event) =>
                              this.#setFieldValue(field.fieldId, (e.target as HTMLSelectElement).value)}>
                            ${field.options.map(
                              (option) => html`<option
                                value=${option.value}
                                ?selected=${option.value === (this._fieldValues[field.fieldId] || field.options![0].value)}>
                                ${option.label}
                              </option>`,
                            )}
                          </select>`
                        : html`<uui-input
                            .value=${this._fieldValues[field.fieldId] ?? ""}
                            .placeholder=${field.placeholder ?? ""}
                            @input=${(e: Event) =>
                              this.#setFieldValue(field.fieldId, (e.target as HTMLInputElement).value)}></uui-input>`}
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
          ? html`<p class=${this._testResult.healthy ? "status-ok" : "status-warn"} role="status" data-testid="cs-ai-wizard-verify-result">
              ${sanitizeProviderMessage(this._testResult.message) ||
              (this._testResult.healthy
                ? this.localize.term("contentStudio_aiConnectionTestOk")
                : this.localize.term("contentStudio_aiConnectionTestFailed"))}
              ${this._testResult.testedUtc
                ? html`<span class="meta"> · ${new Date(this._testResult.testedUtc).toLocaleString()}</span>`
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
                    (m) => html`<option value=${m.modelId} ?selected=${m.modelId === this._modelId}>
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
              // Editable connection scope — independent of parent Studio guard.
              this._siteScopeKey = (e.target as HTMLSelectElement).value;
              if (
                shouldInvalidateConsent({
                  siteScopeChanged: this._siteScopeKey !== this.#consentedSiteScope,
                })
              ) {
                this.#invalidateConsentOnly();
              }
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
                        const next = checked
                          ? [...new Set([...this._consentCategories, cat.id])]
                          : this._consentCategories.filter((id) => id !== cat.id);
                        this._consentCategories = next;
                        if (
                          shouldInvalidateConsent({
                            categoriesChanged: consentCategoriesChanged(next, this.#consentedCategories),
                          })
                        ) {
                          this.#invalidateConsentOnly();
                        }
                      }}
                      >${cat.label}</uui-checkbox
                    >
                  </label>`,
                )}
              </fieldset>
              ${policy.neverSent?.length
                ? html`<p class="meta">${this.localize.term("contentStudio_aiConsentNeverSent")} ${policy.neverSent.join(", ")}</p>`
                : nothing}
              <label class="check ack">
                <uui-checkbox
                  data-testid="cs-ai-wizard-consent-ack"
                  .checked=${this._consentAck}
                  @change=${(e: Event) => {
                    const target = e.target as HTMLInputElement & { checked?: boolean };
                    this._consentAck = !!(target.checked ?? target.hasAttribute("checked"));
                    if (!this._consentAck) {
                      this._consentSaved = false;
                    }
                  }}
                  >${policy.acknowledgement}</uui-checkbox
                >
              </label>
              ${!this._consentAck && this._consentCategories.length
                ? html`<p class="note" role="status">${this.localize.term("contentStudio_aiWizardConsentAckRequired")}</p>`
                : nothing}
            `}
      </section>
    `;
  }

  #renderReviewStep() {
    const ready = this.#readiness();
    const intent = this.#finishIntent();
    const showExplicitEnable =
      this.data?.mode === "edit" &&
      !this.#ownership &&
      !this.#wasEnabledAtEditOpen &&
      !this._connection?.enabled;
    const rows: Array<[string, boolean]> = [
      [this.localize.term("contentStudio_aiWizardReadyConfig"), ready.configurationSaved],
      [this.localize.term("contentStudio_aiWizardReadyCredentials"), ready.credentialsConfigured],
      [this.localize.term("contentStudio_aiWizardReadyVerified"), ready.authenticationVerified],
      [this.localize.term("contentStudio_aiWizardReadyModels"), ready.modelDiscoverySucceeded],
      [this.localize.term("contentStudio_aiWizardReadyModelSelected"), ready.modelSelected],
      [this.localize.term("contentStudio_aiWizardReadyConsent"), ready.consentRecorded],
      [this.localize.term("contentStudio_aiWizardReadyOperational"), ready.operationallyAvailable],
    ];

    let outcome = html`<p class="status-warn">${this.localize.term("contentStudio_aiWizardReadyNo")}</p>`;
    if (intent === "preserve-disabled") {
      outcome = html`<p class="status-info" data-testid="cs-ai-wizard-stay-disabled">${this.localize.term("contentStudio_aiWizardStayDisabled")}</p>`;
    } else if (intent === "skip-already-enabled" && ready.operationallyAvailable) {
      outcome = html`<p class="status-ok">${this.localize.term("contentStudio_aiWizardReadyYes")}</p>`;
    } else if (finishIntentShouldEnable(intent) && ready.readyToEnable) {
      outcome = html`<p class="status-ok" data-testid="cs-ai-wizard-will-enable">${this.localize.term("contentStudio_aiWizardReadyWillEnable")}</p>`;
    }

    return html`
      <section data-testid="cs-ai-wizard-review">
        <h3>${this.localize.term("contentStudio_aiWizardStepReview")}</h3>
        <p class="meta">${this.localize.term("contentStudio_aiWizardReviewHelp")}</p>
        <ul class="readiness" role="list">
          ${rows.map(
            ([label, ok]) => html`<li class=${ok ? "ok" : "pending"}>
              <span class="ready-mark" aria-hidden="true">${ok ? "✓" : "–"}</span>
              <span>${label}</span>
            </li>`,
          )}
        </ul>
        ${showExplicitEnable
          ? html`<div class="enable-opt" data-testid="cs-ai-wizard-request-enable">
              <label class="check">
                <uui-checkbox
                  .checked=${this._requestEnableOnFinish}
                  @change=${(e: Event) => {
                    this._requestEnableOnFinish = (e.target as HTMLInputElement).checked;
                  }}
                  >${this.localize.term("contentStudio_aiWizardRequestEnable")}</uui-checkbox
                >
              </label>
              <p class="meta">${this.localize.term("contentStudio_aiWizardRequestEnableHelp")}</p>
            </div>`
          : nothing}
        ${outcome}
      </section>
    `;
  }

  static override styles = css`
    .wizard {
      display: grid;
      gap: var(--uui-size-space-5);
      padding: var(--uui-size-space-5);
      max-width: 44rem;
    }
    .steps {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2) var(--uui-size-space-4);
      list-style: none;
      padding: var(--uui-size-space-3) 0 var(--uui-size-space-4);
      margin: 0;
      border-bottom: 1px solid var(--uui-color-border);
    }
    .steps li {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: center;
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      line-height: 1.3;
    }
    .steps li.active {
      color: var(--uui-color-text);
      font-weight: 600;
    }
    .steps li.done {
      color: var(--uui-color-text);
    }
    .steps li.upcoming .step-label {
      opacity: 0.85;
    }
    .num {
      display: inline-flex;
      width: 1.5rem;
      height: 1.5rem;
      flex: 0 0 auto;
      align-items: center;
      justify-content: center;
      border-radius: 50%;
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
      font-size: var(--uui-type-small-size);
    }
    .steps li.active .num {
      border-color: var(--uui-color-current);
      background: var(--uui-color-current);
      color: var(--uui-color-current-contrast, #fff);
    }
    .steps li.done .num {
      border-color: var(--uui-color-positive);
      color: var(--uui-color-positive);
    }
    section {
      display: grid;
      gap: var(--uui-size-space-4);
    }
    section > h3 {
      margin: 0;
      font-size: var(--uui-type-h5-size, 1.1rem);
      font-weight: 600;
    }
    section > h4 {
      margin: var(--uui-size-space-2) 0 0;
      font-size: var(--uui-type-default-size);
      font-weight: 600;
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
      align-items: start;
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      cursor: pointer;
    }
    .choice:hover {
      border-color: var(--uui-color-border-standalone);
    }
    .choice.selected {
      border-color: var(--uui-color-current);
      box-shadow: inset 0 0 0 1px var(--uui-color-current);
    }
    .choice.disabled {
      opacity: 0.72;
      cursor: not-allowed;
    }
    .choice strong {
      display: block;
      margin-bottom: var(--uui-size-space-1);
    }
    .badge {
      display: inline-block;
      margin: 0 0 var(--uui-size-space-1);
      padding: 0 var(--uui-size-space-2);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      background: var(--uui-color-surface-alt, transparent);
    }
    .check {
      display: block;
    }
    .check.ack {
      margin-top: var(--uui-size-space-2);
      padding-top: var(--uui-size-space-3);
      border-top: 1px solid var(--uui-color-border);
    }
    .enable-opt {
      display: grid;
      gap: var(--uui-size-space-1);
      padding: var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt, var(--uui-color-surface));
    }
    .meta,
    .note {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
      margin: 0;
    }
    .readiness {
      list-style: none;
      padding: var(--uui-size-space-3);
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    .readiness li {
      display: grid;
      grid-template-columns: 1.25rem 1fr;
      gap: var(--uui-size-space-2);
      align-items: start;
    }
    .readiness li.ok {
      color: var(--uui-color-text);
    }
    .readiness li.pending {
      color: var(--uui-color-text-alt);
    }
    .ready-mark {
      font-weight: 600;
      color: var(--uui-color-positive);
    }
    .readiness li.pending .ready-mark {
      color: var(--uui-color-text-alt);
    }
    .banner {
      margin: 0;
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      font-size: var(--uui-type-small-size);
      line-height: 1.4;
    }
    .banner.danger {
      color: var(--uui-color-danger);
      border-color: var(--uui-color-danger-standalone, var(--uui-color-danger));
      background: var(--uui-color-danger-emphasis, transparent);
    }
    .banner.warn {
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      border-color: var(--uui-color-warning-standalone, var(--uui-color-warning));
      background: var(--uui-color-warning-emphasis, transparent);
    }
    .banner.info {
      color: var(--uui-color-text);
      border-color: var(--uui-color-border-standalone, var(--uui-color-border));
      background: var(--uui-color-surface-alt, transparent);
    }
    .status-ok {
      margin: 0;
      color: var(--uui-color-positive);
      font-weight: 600;
    }
    .status-warn {
      margin: 0;
      color: var(--uui-color-warning-standalone, var(--uui-color-warning));
    }
    .status-info {
      margin: 0;
      color: var(--uui-color-text-alt);
    }
    fieldset {
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      margin: 0;
      display: grid;
      gap: var(--uui-size-space-2);
    }
    legend {
      padding: 0 var(--uui-size-space-1);
      font-weight: 600;
    }
  `;
}

export default ContentStudioAiConnectionFormModalElement;
