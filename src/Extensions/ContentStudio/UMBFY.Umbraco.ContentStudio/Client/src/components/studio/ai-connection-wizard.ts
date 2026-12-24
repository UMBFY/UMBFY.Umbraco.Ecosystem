/**
 * Pure helpers for the M3.10.4 simplified AI connection wizard.
 * Secrets must never be logged, stringified into URLs, or persisted in presentation state.
 */

export const OPENAI_PROVIDER_ID = "umbfy.contentstudio.ai.openai";
export const OPENAI_OFFICIAL_BASE_URL = "https://api.openai.com/";
export const PILOT_FAKE_PROVIDER_ID = "umbfy.contentstudio.ai.pilot-fake";
export const PILOT_FAKE_ENDPOINT = "http://127.0.0.1:9";
export const INSTALLATION_WIDE_SCOPE = "00000000-0000-0000-0000-000000000000";

export type AiConnectionWizardStepId = "connect" | "model" | "consent";

export const AI_CONNECTION_WIZARD_STEPS: AiConnectionWizardStepId[] = ["connect", "model", "consent"];

/** Fields most people need. Everything else has a working default and stays under "More settings". */
export function isEverydayField(field: { fieldId: string; kind: string; required: boolean }): boolean {
  return field.required || (field.kind === "Text" && /image/i.test(field.fieldId));
}

/**
 * The exact setting that lets the website call a blocked provider address, or undefined when the
 * message is about something else. Content Studio only shows it; an operator has to add it.
 */
export function outboundHostSettingFor(message: string | undefined, endpoint: string): string | undefined {
  if (!/allowlist/i.test(message ?? "")) return undefined;
  let host: string;
  try {
    host = new URL(endpoint.trim()).host;
  } catch {
    return undefined;
  }
  return JSON.stringify({ UMBFY: { ContentStudio: { Ai: { AllowedOutboundHosts: [host] } } } }, null, 2);
}

export type AiAuthStrategy = "api-key" | "oauth-account";

export type AiAccountAuthorizationOption = {
  mode: string;
  displayName: string;
  operational: boolean;
  statusLabel: string;
  explanation: string;
};

export type AiConnectionReadinessFlags = {
  configurationSaved: boolean;
  credentialsConfigured: boolean;
  authenticationVerified: boolean;
  modelDiscoverySucceeded: boolean;
  modelSelected: boolean;
  consentRecorded: boolean;
  enabled: boolean;
  /** True when all prerequisites except enablement are satisfied (Finish may enable). */
  readyToEnable: boolean;
  operationallyAvailable: boolean;
  blockedReason?: string;
};

/**
 * Live Studio selection (parent shell). Distinct from the connection's editable website scope.
 * Used to reject stale async wizard responses after website/context changes.
 */
export type StudioSelectionSnapshot = {
  selectedSiteRootKey?: string;
  generation: number;
};

/** @deprecated Prefer StudioSelectionSnapshot — connection scope is independent of Studio selection. */
export type AiConnectionWizardScope = {
  siteRootKey: string;
  generation: number;
};

/** OpenAI (and similar official adapters) hide technical endpoint/auth header fields. */
export function usesSimplifiedCredentialForm(providerId: string): boolean {
  return (providerId ?? "").trim().toLowerCase() === OPENAI_PROVIDER_ID;
}

export function defaultEndpointForProvider(providerId: string, fallback = ""): string {
  const id = (providerId ?? "").trim().toLowerCase();
  if (id === OPENAI_PROVIDER_ID) return OPENAI_OFFICIAL_BASE_URL;
  if (id === PILOT_FAKE_PROVIDER_ID) return PILOT_FAKE_ENDPOINT;
  return fallback;
}

export function defaultAuthenticationMode(
  providerId: string,
  modes: string[] | undefined,
): string {
  if (usesSimplifiedCredentialForm(providerId)) return "ApiKeyHeader";
  const usable = (modes ?? []).filter((m) => m && m !== "None");
  return usable[0] ?? "ApiKeyHeader";
}

export function operationalAuthenticationModes(modes: string[] | undefined): string[] {
  return (modes ?? []).filter((m) => m && m !== "None" && m !== "OAuthAuthorizationCodePkce");
}

export function isOAuthAccountMode(mode: string | undefined): boolean {
  return (mode ?? "").trim() === "OAuthAuthorizationCodePkce";
}

export function wizardStepIndex(step: AiConnectionWizardStepId): number {
  return AI_CONNECTION_WIZARD_STEPS.indexOf(step);
}

export function previousWizardStep(step: AiConnectionWizardStepId): AiConnectionWizardStepId | undefined {
  const i = wizardStepIndex(step);
  return i > 0 ? AI_CONNECTION_WIZARD_STEPS[i - 1] : undefined;
}

export function captureStudioSelection(input: {
  selectedSiteRootKey?: string;
  generation: number;
}): StudioSelectionSnapshot | undefined {
  if (!Number.isFinite(input.generation)) return undefined;
  const selectedSiteRootKey = (input.selectedSiteRootKey ?? "").trim();
  return {
    generation: input.generation,
    selectedSiteRootKey: selectedSiteRootKey || undefined,
  };
}

export function isStudioSelectionCurrent(
  captured: StudioSelectionSnapshot,
  current: { selectedSiteRootKey?: string; generation: number },
): boolean {
  return (
    captured.generation === current.generation &&
    (captured.selectedSiteRootKey ?? "") === (current.selectedSiteRootKey ?? "").trim()
  );
}

/** @deprecated Use captureStudioSelection — do not tie connection site scope to Studio generation. */
export function captureWizardScope(input: {
  siteRootKey?: string;
  generation: number;
}): AiConnectionWizardScope | undefined {
  const siteRootKey = (input.siteRootKey ?? "").trim();
  if (!siteRootKey || !Number.isFinite(input.generation)) return undefined;
  return { siteRootKey, generation: input.generation };
}

/** @deprecated Use isStudioSelectionCurrent for parent Studio stale rejection. */
export function isWizardScopeCurrent(
  captured: AiConnectionWizardScope,
  current: { siteRootKey?: string; generation: number },
): boolean {
  return (
    captured.generation === current.generation &&
    captured.siteRootKey === (current.siteRootKey ?? "").trim()
  );
}

/**
 * Classify readiness without equating model discovery to operational availability.
 * Authentication verification, model discovery, and inference capability are distinct.
 * Operational requires enabled + credentials + verified auth + selected model + consent.
 * Manual model ids never bypass failed verification.
 */
export function evaluateConnectionReadiness(input: {
  connectionSaved: boolean;
  credentialState?: string;
  testHealthy?: boolean;
  modelsDiscovered?: boolean;
  modelId?: string;
  consentActive?: boolean;
  enabled?: boolean;
  status?: string;
  keyRingAllowed?: boolean;
  providerInstalled?: boolean;
}): AiConnectionReadinessFlags {
  const credentialsConfigured = (input.credentialState ?? "").toLowerCase() === "configured"
    || (input.credentialState ?? "").toLowerCase() === "notrequired";
  const authenticationVerified = input.testHealthy === true;
  const modelDiscoverySucceeded = input.modelsDiscovered === true;
  const modelSelected = !!(input.modelId ?? "").trim();
  const consentRecorded = input.consentActive === true;
  const enabled = input.enabled === true;
  const status = (input.status ?? "").trim();

  let blockedReason: string | undefined;
  if (input.keyRingAllowed === false) blockedReason = "key-ring";
  else if (input.providerInstalled === false) blockedReason = "provider-missing";
  else if (!credentialsConfigured) blockedReason = "credentials";
  else if (!authenticationVerified) blockedReason = "unverified";
  else if (!modelSelected) blockedReason = "model";
  else if (!consentRecorded) blockedReason = "consent";
  else if (!enabled) blockedReason = "disabled";
  else if (status && status !== "Available") blockedReason = "status";

  const readyToEnable =
    input.connectionSaved &&
    credentialsConfigured &&
    authenticationVerified &&
    modelSelected &&
    consentRecorded &&
    input.providerInstalled !== false &&
    input.keyRingAllowed !== false;

  const operationallyAvailable =
    readyToEnable &&
    enabled &&
    (!status || status === "Available");

  return {
    configurationSaved: input.connectionSaved,
    credentialsConfigured,
    authenticationVerified,
    modelDiscoverySucceeded,
    modelSelected,
    consentRecorded,
    enabled,
    readyToEnable,
    operationallyAvailable,
    blockedReason,
  };
}

/** Redact potential secrets from provider/error text before display. */
export function sanitizeProviderMessage(message: string | null | undefined): string {
  if (!message) return "";
  return message
    .replace(/sk-[a-zA-Z0-9_-]{8,}/g, "sk-***")
    .replace(/Bearer\s+[A-Za-z0-9._~+/-]+=*/gi, "Bearer ***")
    .replace(/api[_-]?key["']?\s*[:=]\s*["']?[^"'&\s]+/gi, "api_key=***");
}

export function modelLooksStructuredCapable(tags: string[] | undefined): boolean {
  const normalized = (tags ?? []).map((t) => t.toLowerCase());
  return (
    normalized.includes("structured") ||
    normalized.includes("json") ||
    normalized.includes("json_schema") ||
    normalized.includes("structured_output")
  );
}

/** Build the disabled ChatGPT account option when product policy has not authorised it. */
export function chatgptAccountAuthorizationOption(operational: boolean): AiAccountAuthorizationOption {
  return {
    mode: "OAuthAuthorizationCodePkce",
    displayName: "Sign in with ChatGPT",
    operational,
    statusLabel: operational ? "Available" : "Requires official authorization",
    explanation: operational
      ? "Connect with an officially authorised ChatGPT account. Identity authorization is distinct from plan inference authorization; granted scopes are validated before inference."
      : "Official Sign in with ChatGPT requires verified commercial integration, an implemented authorization adapter, and inference permissions. Foundation or advertise flags alone never enable account login. ChatGPT Plus or Pro does not automatically include OpenAI API usage. API key connections remain available independently.",
  };
}

/** Ownership claimed immediately when create returns — before post-create stale checks. */
export type WizardCreatedOwnership = {
  connectionId: string;
  revision: number;
};

export function claimCreatedConnectionOwnership(connection: {
  id: string;
  revision: number;
}): WizardCreatedOwnership {
  return { connectionId: connection.id, revision: connection.revision };
}

/** True when a session-created connection must be deleted (cancel/disconnect or stale Studio). */
export function shouldCleanupCreatedConnection(input: {
  ownership: WizardCreatedOwnership | undefined;
  setupCompleted: boolean;
  alreadyCleaned: boolean;
  cancelledOrDisconnected: boolean;
  studioGuardStale: boolean;
}): boolean {
  if (!input.ownership || input.setupCompleted || input.alreadyCleaned) return false;
  return input.cancelledOrDisconnected || input.studioGuardStale;
}

/** Security-sensitive edits that must not leave an enabled connection operational unverified. */
export function isSecuritySensitiveConnectionChange(input: {
  replaceSecret?: boolean;
  endpointChanged?: boolean;
  authenticationModeChanged?: boolean;
  settingsChanged?: boolean;
}): boolean {
  return !!(
    input.replaceSecret ||
    input.endpointChanged ||
    input.authenticationModeChanged ||
    input.settingsChanged
  );
}

export function shouldDisableBeforeSecurityEdit(input: {
  currentlyEnabled: boolean;
  securitySensitive: boolean;
}): boolean {
  return input.currentlyEnabled && input.securitySensitive;
}

/** Display-name-only (and similar) changes preserve existing enablement. */
export function isMetadataOnlyConnectionChange(input: {
  displayNameChanged: boolean;
  securitySensitive: boolean;
  siteScopeChanged: boolean;
}): boolean {
  return input.displayNameChanged && !input.securitySensitive && !input.siteScopeChanged;
}

export function shouldInvalidateConsent(input: {
  siteScopeChanged?: boolean;
  endpointChanged?: boolean;
  authenticationModeChanged?: boolean;
  categoriesChanged?: boolean;
  policyVersionChanged?: boolean;
  replaceSecret?: boolean;
}): boolean {
  return !!(
    input.siteScopeChanged ||
    input.endpointChanged ||
    input.authenticationModeChanged ||
    input.categoriesChanged ||
    input.policyVersionChanged ||
    input.replaceSecret
  );
}

export function settingsRecordChanged(
  current: Record<string, string> | undefined,
  baseline: Record<string, string> | undefined,
): boolean {
  const a = current ?? {};
  const b = baseline ?? {};
  const keys = new Set([...Object.keys(a), ...Object.keys(b)]);
  for (const key of keys) {
    if ((a[key] ?? "").trim() !== (b[key] ?? "").trim()) return true;
  }
  return false;
}

/**
 * Re-enable after Finish only when the connection was enabled at edit open and we temporarily
 * disabled it for a security-sensitive change that has now been verified.
 * Never claims credential rollback — old secrets are not recoverable after replace.
 */
export function shouldRestoreEnablementOnFinish(input: {
  wasEnabledAtEditOpen: boolean;
  disabledForSecurityEdit: boolean;
  authenticationVerified: boolean;
  consentRecorded: boolean;
}): boolean {
  return (
    input.wasEnabledAtEditOpen &&
    input.disabledForSecurityEdit &&
    input.authenticationVerified &&
    input.consentRecorded
  );
}

export type FinishEnablementIntent =
  | "skip-already-enabled"
  | "enable-new-connection"
  | "restore-after-security-edit"
  | "enable-explicit-request"
  | "preserve-disabled";

/**
 * Decide whether Finish should enable the connection.
 * Intentionally disabled connections stay disabled unless the user explicitly requests enablement.
 */
export function resolveFinishEnablementIntent(input: {
  currentlyEnabled: boolean;
  isSessionCreate: boolean;
  wasEnabledAtEditOpen: boolean;
  disabledForSecurityEdit: boolean;
  authenticationVerified: boolean;
  consentRecorded: boolean;
  explicitEnableRequested: boolean;
}): FinishEnablementIntent {
  if (input.currentlyEnabled) return "skip-already-enabled";
  if (
    shouldRestoreEnablementOnFinish({
      wasEnabledAtEditOpen: input.wasEnabledAtEditOpen,
      disabledForSecurityEdit: input.disabledForSecurityEdit,
      authenticationVerified: input.authenticationVerified,
      consentRecorded: input.consentRecorded,
    })
  ) {
    return "restore-after-security-edit";
  }
  if (input.isSessionCreate) return "enable-new-connection";
  if (input.explicitEnableRequested) return "enable-explicit-request";
  return "preserve-disabled";
}

export function finishIntentShouldEnable(intent: FinishEnablementIntent): boolean {
  return (
    intent === "enable-new-connection" ||
    intent === "restore-after-security-edit" ||
    intent === "enable-explicit-request"
  );
}

/**
 * After a cancelled Finish enablement, owned session creates must be cleaned up (delete).
 * Existing connections must never be deleted — only re-disabled when we just enabled them.
 */
export function shouldDeleteAfterCancelledEnable(input: {
  hasSessionCreateOwnership: boolean;
  setupCompleted: boolean;
}): boolean {
  return input.hasSessionCreateOwnership && !input.setupCompleted;
}

/**
 * Only reverse enablement when THIS wizard session enabled the connection during Finish.
 * An already-enabled connection must never be treated as enabled-by-this-finish.
 */
export function shouldDisableAfterCancelledEnable(input: {
  hasSessionCreateOwnership: boolean;
  enabledByThisFinish: boolean;
}): boolean {
  return !input.hasSessionCreateOwnership && input.enabledByThisFinish;
}

/**
 * Cancellation reconciliation runs only for unfinished cancelled/stale sessions.
 * Successfully completed setups must never be touched on disconnect.
 */
export function shouldReconcileCancelledEnablement(input: {
  hasConnection: boolean;
  setupCompleted: boolean;
  cancelledOrDisconnected: boolean;
  studioGuardStale: boolean;
}): boolean {
  if (!input.hasConnection || input.setupCompleted) return false;
  return input.cancelledOrDisconnected || input.studioGuardStale;
}

/** Categories arrays differ regardless of order. */
export function consentCategoriesChanged(
  current: readonly string[],
  baseline: readonly string[] | undefined,
): boolean {
  if (!baseline) return current.length > 0;
  if (current.length !== baseline.length) return true;
  const a = [...current].map((c) => c.trim()).filter(Boolean).sort();
  const b = [...baseline].map((c) => c.trim()).filter(Boolean).sort();
  return a.some((value, index) => value !== b[index]);
}

/**
 * Active consent for the exact (connection, site) pair — never substitutes
 * installation-wide consent for a website-specific scope (or vice versa).
 */
export function findExactActiveConsentForScope<T extends {
  connectionId: string;
  siteRootKey: string;
  active: boolean;
}>(input: {
  consents: readonly T[];
  connectionId: string;
  siteRootKey: string;
}): T | undefined {
  return input.consents.find(
    (consent) =>
      consent.active &&
      consent.connectionId === input.connectionId &&
      consent.siteRootKey === input.siteRootKey,
  );
}

/**
 * Mirrors authoritative backend consent checks used by HasValidConsentAsync /
 * GrantAsync: current policy version, destination host, and category set.
 * Requires a loaded policy version — never accept a match without one.
 */
export function consentMatchesAuthoritativeRequirements(input: {
  policyVersion?: string;
  dataCategories: readonly string[];
  destinationHost?: string;
  consent: {
    policyVersion: string;
    dataCategories: readonly string[];
    providerDestinationHost?: string;
  };
}): boolean {
  const policyVersion = input.policyVersion?.trim();
  if (!policyVersion) return false;
  if (input.consent.policyVersion !== policyVersion) return false;

  // Fail closed: destination host is required on both sides for authoritative match.
  const expectedHost = input.destinationHost?.trim();
  const consentHost = input.consent.providerDestinationHost?.trim();
  if (!expectedHost || !consentHost) return false;
  if (expectedHost.toLowerCase() !== consentHost.toLowerCase()) return false;

  return !consentCategoriesChanged(input.dataCategories, [...input.consent.dataCategories]);
}

/**
 * Idempotent match for wizard re-acknowledgement: exact site scope only, plus
 * authoritative policy/destination/category checks. Installation-wide consent
 * must not be treated as a match for a website-specific grant.
 */
export function matchingActiveConsent<T extends {
  connectionId: string;
  siteRootKey: string;
  active: boolean;
  policyVersion: string;
  dataCategories: readonly string[];
  providerDestinationHost?: string;
}>(input: {
  consents: readonly T[];
  connectionId: string;
  siteRootKey: string;
  policyVersion?: string;
  dataCategories: readonly string[];
  destinationHost?: string;
}): T | undefined {
  const exact = findExactActiveConsentForScope({
    consents: input.consents,
    connectionId: input.connectionId,
    siteRootKey: input.siteRootKey,
  });
  if (!exact) return undefined;
  if (
    !consentMatchesAuthoritativeRequirements({
      policyVersion: input.policyVersion,
      dataCategories: input.dataCategories,
      destinationHost: input.destinationHost,
      consent: exact,
    })
  ) {
    return undefined;
  }
  return exact;
}

/** True only when a 409 body indicates an active consent row already exists for the scope. */
export function isActiveConsentAlreadyExistsConflict(error: {
  status?: number;
  body?: string;
  validationMessage?: string;
  message?: string;
}): boolean {
  if (error.status !== 409) return false;
  const text = `${error.validationMessage ?? ""} ${error.body ?? ""} ${error.message ?? ""}`.toLowerCase();
  return text.includes("active consent already exists");
}

/**
 * Replacement/revoke is only safe for the exact authorized consent scope.
 * Website edits must never treat installation-wide consent as replaceable.
 */
export function canReplaceConsentForRequestedScope(input: {
  existingConsentSiteRootKey: string;
  requestedSiteRootKey: string;
}): boolean {
  return input.existingConsentSiteRootKey === input.requestedSiteRootKey;
}

/** Abort consent mutations when the wizard was cancelled or the parent Studio switched. */
export function shouldAbortConsentMutation(input: {
  cancelledOrDisconnected: boolean;
  parentStudioStillCurrent: boolean;
}): boolean {
  return input.cancelledOrDisconnected || !input.parentStudioStillCurrent;
}

export type ConsentGrantConflictResolution<T> =
  | { kind: "accept-existing"; consent: T }
  | { kind: "existing-differs"; consent: T }
  | { kind: "installation-wide-not-replaceable"; consent: T }
  | { kind: "unrelated-conflict" }
  | { kind: "no-active-consent-for-scope" }
  | { kind: "policy-required" };

/**
 * Non-destructive conflict resolution for wizard consent Continuations.
 * Never revokes; callers surface existing-differs / installation-wide conflicts
 * so operators use Consent management explicitly.
 */
export function resolveConsentGrantConflict<T extends {
  connectionId: string;
  siteRootKey: string;
  active: boolean;
  policyVersion: string;
  dataCategories: readonly string[];
  providerDestinationHost?: string;
}>(input: {
  isRecognizedActiveConsentConflict: boolean;
  consents: readonly T[];
  connectionId: string;
  requestedSiteRootKey: string;
  installationWideScope: string;
  policyVersion?: string;
  dataCategories: readonly string[];
  destinationHost?: string;
}): ConsentGrantConflictResolution<T> {
  if (!input.isRecognizedActiveConsentConflict) return { kind: "unrelated-conflict" };
  if (!input.policyVersion?.trim()) return { kind: "policy-required" };

  const exact = findExactActiveConsentForScope({
    consents: input.consents,
    connectionId: input.connectionId,
    siteRootKey: input.requestedSiteRootKey,
  });
  if (exact) {
    if (
      consentMatchesAuthoritativeRequirements({
        policyVersion: input.policyVersion,
        dataCategories: input.dataCategories,
        destinationHost: input.destinationHost,
        consent: exact,
      })
    ) {
      return { kind: "accept-existing", consent: exact };
    }
    return { kind: "existing-differs", consent: exact };
  }

  if (input.requestedSiteRootKey !== input.installationWideScope) {
    const installationWide = findExactActiveConsentForScope({
      consents: input.consents,
      connectionId: input.connectionId,
      siteRootKey: input.installationWideScope,
    });
    if (installationWide) {
      return { kind: "installation-wide-not-replaceable", consent: installationWide };
    }
  }

  return { kind: "no-active-consent-for-scope" };
}
