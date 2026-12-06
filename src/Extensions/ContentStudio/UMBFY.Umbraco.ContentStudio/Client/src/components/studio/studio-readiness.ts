import { resolveCultureSelectionState, type CultureSelectionState } from "./studio-destination.shared.js";

/** Deterministic setup readiness statuses. Failed loads are never Incomplete. */
export type StudioReadinessStatus =
  | "ready"
  | "incomplete"
  | "optional"
  | "blocked"
  | "unauthorized"
  | "unavailable"
  | "loading";

export type StudioReadinessRequirement =
  | "required"
  | "optional";

export type StudioReadinessCheckId =
  | "website"
  | "culture"
  | "business-profile"
  | "business-information"
  | "brand-guidelines"
  | "knowledge-sources"
  | "knowledge-extraction"
  | "ai-providers"
  | "ai-connection"
  | "credentials-data-protection"
  | "consent"
  | "semantic-mappings";

export type StudioReadinessCheck = {
  id: StudioReadinessCheckId;
  requirement: StudioReadinessRequirement;
  status: StudioReadinessStatus;
  /** Localization key for the check title. */
  titleKey: string;
  /** Localization key for status detail / remediation. */
  bodyKey: string;
  /** Destination pathname or empty when toolbar-only. */
  hrefPath?: string;
  /** Settings tab when hrefPath is settings. */
  settingsTab?: "ai" | "mappings" | "security" | "diagnostics";
};

export type StudioReadinessProgress = {
  /** Completed required checks among those that are evaluable. */
  completed: number;
  /** Required checks that are evaluable (ready / incomplete / blocked / optional). */
  applicable: number;
  /**
   * Required checks that are still Loading / Unavailable / Unauthorized —
   * these prevent claiming setup completion even when evaluable checks are ready.
   */
  unresolved: number;
  /** completed / applicable when unresolved === 0 and applicable > 0; otherwise 0. */
  ratio: number;
};

export type StudioReadinessReport = {
  checks: StudioReadinessCheck[];
  progress: StudioReadinessProgress;
  cultureSelection: CultureSelectionState;
  /**
   * True only when every required check is Ready.
   * Unavailable / unauthorized / loading mandatory checks never yield true.
   */
  coreComplete: boolean;
  /** Fresh-install welcome candidate (presentation only). */
  welcomeCandidate: boolean;
  /** Existing configured install — prefer Review Setup over Get Started. */
  reviewCandidate: boolean;
};

export type StudioReadinessInput = {
  loading?: boolean;
  websitesFailed?: boolean;
  culturesFailed?: boolean;
  profilesFailed?: boolean;
  capabilitiesFailed?: boolean;
  aiConnectionsFailed?: boolean;
  websitesCount?: number;
  selectedSiteRootKey?: string;
  culturesCount?: number;
  selectedCulture?: string;
  assignedProfile?: { id: string; status?: string } | null;
  /** Draft | Active | Archived | missing — Active required for business-profile Ready. */
  assignedProfileStatus?: "Draft" | "Active" | "Archived" | "missing" | string | null;
  canManageBusinessProfiles?: boolean;
  canManageBrandGuidelines?: boolean;
  canManageKnowledgeSources?: boolean;
  /** From profileCompleteness().missing for business info fields. */
  businessInfoMissing?: string[] | null;
  businessInfoFailed?: boolean;
  /** Brand-oriented missing labels (logo, brand name, tone, …). */
  brandMissing?: string[] | null;
  brandFailed?: boolean;
  knowledgeSourceCount?: number | null;
  knowledgeFailed?: boolean;
  /** Extracted inventory total for the scoped site/culture, when known. */
  knowledgeExtractedCount?: number | null;
  knowledgeExtractionFailed?: boolean;
  providersInstalledCount?: number | null;
  providersFailed?: boolean;
  /**
   * Configuration AI connection (enabled + installed + site scope).
   * Distinct from operational readiness (Available + credentials).
   */
  aiConnectionConfigured?: boolean;
  /**
   * Operational AI connection for the selected website (eligible + credential-ready).
   * Must not be inferred from enabled/providerInstalled alone.
   */
  aiConnectionReady?: boolean;
  keyRingFailed?: boolean;
  credentialOperationsAllowed?: boolean | null;
  consentFailed?: boolean;
  /**
   * Consent matched to an operational eligible connection + website with required categories
   * for the intended operation (not merely another connection or empty categories).
   */
  consentActive?: boolean | null;
  /**
   * Explicit manage rights. Do not treat successful reads as proof of mutation rights —
   * leave undefined when unknown; set false only when authorization denies manage.
   */
  canManageConsent?: boolean;
  mappingsFailed?: boolean;
  /** Confirmed write-eligible mapping count (suggestions do not count). */
  mappingsConfirmedCount?: number | null;
  mappingsSuggestedCount?: number | null;
  mappingsInvalidCount?: number | null;
  /** Evaluation could not finish for all relevant document types (bounded sample truncated / partial). */
  mappingsEvaluationIncomplete?: boolean;
  /**
   * Explicit manage rights. Do not treat successful reads as proof of mutation rights —
   * leave undefined when unknown; set false only when authorization denies manage.
   */
  canManageMappings?: boolean;
  /** Extracted inventory had failed/stale rows for the scoped site/culture. */
  knowledgeExtractionHasFailures?: boolean;
};

const TITLE: Record<StudioReadinessCheckId, string> = {
  website: "contentStudio_readyWebsiteTitle",
  culture: "contentStudio_readyCultureTitle",
  "business-profile": "contentStudio_readyProfileTitle",
  "business-information": "contentStudio_readyBusinessInfoTitle",
  "brand-guidelines": "contentStudio_readyBrandTitle",
  "knowledge-sources": "contentStudio_readyKnowledgeSourcesTitle",
  "knowledge-extraction": "contentStudio_readyKnowledgeExtractTitle",
  "ai-providers": "contentStudio_readyProvidersTitle",
  "ai-connection": "contentStudio_readyAiConnectionTitle",
  "credentials-data-protection": "contentStudio_readyKeyRingTitle",
  consent: "contentStudio_readyConsentTitle",
  "semantic-mappings": "contentStudio_readyMappingsTitle",
};

function bodyFor(id: StudioReadinessCheckId, status: StudioReadinessStatus): string {
  return `contentStudio_ready_${id.replace(/-/g, "_")}_${status}`;
}

function isUnresolvedStatus(status: StudioReadinessStatus): boolean {
  return status === "loading" || status === "unavailable" || status === "unauthorized";
}

function progressOf(checks: readonly StudioReadinessCheck[]): StudioReadinessProgress {
  const required = checks.filter((c) => c.requirement === "required");
  const unresolved = required.filter((c) => isUnresolvedStatus(c.status)).length;
  const applicable = required.filter((c) => !isUnresolvedStatus(c.status));
  const completed = applicable.filter((c) => c.status === "ready").length;
  const applicableCount = applicable.length;
  // Never report a full ratio while mandatory checks are unresolved.
  const ratio =
    unresolved > 0 || applicableCount === 0 ? 0 : completed / applicableCount;
  return {
    completed,
    applicable: applicableCount,
    unresolved,
    ratio,
  };
}

/**
 * Pure readiness evaluation from persisted Studio configuration signals.
 * Does not invent percentages beyond completed/applicable required checks.
 */
export function evaluateStudioReadiness(input: StudioReadinessInput): StudioReadinessReport {
  if (input.loading) {
    const loadingChecks: StudioReadinessCheck[] = (
      [
        "website",
        "culture",
        "business-profile",
        "business-information",
        "brand-guidelines",
        "knowledge-sources",
        "knowledge-extraction",
        "ai-providers",
        "ai-connection",
        "credentials-data-protection",
        "consent",
        "semantic-mappings",
      ] as const
    ).map((id) => ({
      id,
      requirement: id === "business-information" || id === "brand-guidelines" || id === "knowledge-extraction" || id === "semantic-mappings"
        ? "optional"
        : "required",
      status: "loading",
      titleKey: TITLE[id],
      bodyKey: bodyFor(id, "loading"),
    }));
    return {
      checks: loadingChecks,
      progress: { completed: 0, applicable: 0, unresolved: loadingChecks.filter((c) => c.requirement === "required").length, ratio: 0 },
      cultureSelection: "unresolved",
      coreComplete: false,
      welcomeCandidate: false,
      reviewCandidate: false,
    };
  }

  const cultureSelection = resolveCultureSelectionState({
    culturesFailed: input.culturesFailed,
    cultures: Array.from({ length: input.culturesCount ?? 0 }),
    selectedCulture: input.selectedCulture,
  });

  const checks: StudioReadinessCheck[] = [];

  // 1. Website
  {
    let status: StudioReadinessStatus;
    if (input.websitesFailed) status = "unavailable";
    else if ((input.websitesCount ?? 0) === 0) status = "blocked";
    else if (!input.selectedSiteRootKey?.trim()) status = "incomplete";
    else status = "ready";
    checks.push({
      id: "website",
      requirement: "required",
      status,
      titleKey: TITLE.website,
      bodyKey: bodyFor("website", status),
      hrefPath: "overview",
    });
  }

  // 2. Culture / languages
  {
    let status: StudioReadinessStatus;
    if (input.culturesFailed) status = "unavailable";
    else if (cultureSelection === "unresolved") status = "incomplete";
    else status = "ready"; // invariant (no languages) or resolved selection
    checks.push({
      id: "culture",
      requirement: "required",
      status,
      titleKey: TITLE.culture,
      bodyKey: bodyFor("culture", status),
      hrefPath: "overview",
    });
  }

  // 3. Business profile assignment — Active required (Draft/Archived/missing/unknown never Ready).
  {
    const rawStatus = (input.assignedProfileStatus ?? input.assignedProfile?.status ?? "").toString().trim();
    const normalized = rawStatus.toLowerCase();
    // Unknown/missing lifecycle status must never default to Active.
    const effectiveStatus =
      !input.assignedProfile || normalized === "" || normalized === "missing"
        ? "missing"
        : normalized === "active" || normalized === "draft" || normalized === "archived"
          ? normalized
          : "unknown";
    let status: StudioReadinessStatus;
    let bodyKey: string;
    if (input.profilesFailed || input.capabilitiesFailed) {
      status = "unavailable";
      bodyKey = bodyFor("business-profile", status);
    } else if (input.canManageBusinessProfiles === false && (!input.assignedProfile || effectiveStatus !== "active")) {
      status = "unauthorized";
      bodyKey = bodyFor("business-profile", status);
    } else if (effectiveStatus === "missing") {
      status = "incomplete";
      bodyKey = bodyFor("business-profile", status);
    } else if (effectiveStatus === "draft") {
      status = "incomplete";
      bodyKey = "contentStudio_ready_business_profile_draft";
    } else if (effectiveStatus === "archived") {
      status = "blocked";
      bodyKey = "contentStudio_ready_business_profile_archived";
    } else if (effectiveStatus === "active") {
      status = "ready";
      bodyKey = bodyFor("business-profile", status);
    } else {
      status = "incomplete";
      bodyKey = "contentStudio_ready_business_profile_unknown_status";
    }
    checks.push({
      id: "business-profile",
      requirement: "required",
      status,
      titleKey: TITLE["business-profile"],
      bodyKey,
      hrefPath: "business-brand",
    });
  }

  // 4. Business information (optional completeness)
  {
    let status: StudioReadinessStatus;
    if (input.profilesFailed || input.businessInfoFailed) status = "unavailable";
    else if (!input.assignedProfile) status = "incomplete";
    else if ((input.businessInfoMissing?.length ?? 0) > 0) status = "optional";
    else status = "ready";
    checks.push({
      id: "business-information",
      requirement: "optional",
      status,
      titleKey: TITLE["business-information"],
      bodyKey: bodyFor("business-information", status),
      hrefPath: "business-brand",
    });
  }

  // 5. Brand guidelines (optional)
  {
    let status: StudioReadinessStatus;
    if (input.profilesFailed || input.brandFailed) status = "unavailable";
    else if (!input.assignedProfile) status = "incomplete";
    else if (input.canManageBrandGuidelines === false && (input.brandMissing?.length ?? 0) > 0)
      status = "unauthorized";
    else if ((input.brandMissing?.length ?? 0) > 0) status = "optional";
    else status = "ready";
    checks.push({
      id: "brand-guidelines",
      requirement: "optional",
      status,
      titleKey: TITLE["brand-guidelines"],
      bodyKey: bodyFor("brand-guidelines", status),
      hrefPath: "business-brand",
    });
  }

  // 6. Knowledge sources
  {
    let status: StudioReadinessStatus;
    if (input.profilesFailed || input.knowledgeFailed) status = "unavailable";
    else if (!input.assignedProfile) status = "incomplete";
    else if (input.canManageKnowledgeSources === false && (input.knowledgeSourceCount ?? 0) === 0)
      status = "unauthorized";
    else if ((input.knowledgeSourceCount ?? 0) === 0) status = "incomplete";
    else status = "ready";
    checks.push({
      id: "knowledge-sources",
      requirement: "required",
      status,
      titleKey: TITLE["knowledge-sources"],
      bodyKey: bodyFor("knowledge-sources", status),
      hrefPath: "knowledge",
    });
  }

  // 7. Knowledge extraction (optional — sources may be manual-only)
  {
    let status: StudioReadinessStatus;
    if (input.profilesFailed || input.knowledgeExtractionFailed) status = "unavailable";
    else if (!input.assignedProfile || (input.knowledgeSourceCount ?? 0) === 0) status = "incomplete";
    else if (input.knowledgeExtractionHasFailures) status = "optional";
    else if ((input.knowledgeExtractedCount ?? 0) === 0) status = "optional";
    else status = "ready";
    checks.push({
      id: "knowledge-extraction",
      requirement: "optional",
      status,
      titleKey: TITLE["knowledge-extraction"],
      bodyKey: bodyFor("knowledge-extraction", status),
      hrefPath: "knowledge",
    });
  }

  // 8. Installed AI providers
  {
    let status: StudioReadinessStatus;
    if (input.providersFailed) status = "unavailable";
    else if ((input.providersInstalledCount ?? 0) === 0) status = "blocked";
    else status = "ready";
    checks.push({
      id: "ai-providers",
      requirement: "required",
      status,
      titleKey: TITLE["ai-providers"],
      bodyKey: bodyFor("ai-providers", status),
      hrefPath: "settings",
      settingsTab: "ai",
    });
  }

  // 9. AI connection for website — configuration vs operational kept distinct.
  {
    const configured = input.aiConnectionConfigured ?? input.aiConnectionReady;
    const operational = input.aiConnectionReady === true;
    let status: StudioReadinessStatus;
    let bodyKey: string;
    if (input.aiConnectionsFailed) {
      status = "unavailable";
      bodyKey = bodyFor("ai-connection", status);
    } else if ((input.providersInstalledCount ?? 0) === 0) {
      status = "blocked";
      bodyKey = bodyFor("ai-connection", status);
    } else if (!configured) {
      status = "incomplete";
      bodyKey = bodyFor("ai-connection", status);
    } else if (!operational) {
      status = "incomplete";
      bodyKey = "contentStudio_ready_ai_connection_configured_not_operational";
    } else {
      status = "ready";
      bodyKey = bodyFor("ai-connection", status);
    }
    checks.push({
      id: "ai-connection",
      requirement: "required",
      status,
      titleKey: TITLE["ai-connection"],
      bodyKey,
      hrefPath: "settings",
      settingsTab: "ai",
    });
  }

  // 10. Credentials / Data Protection (never auto-attest)
  {
    let status: StudioReadinessStatus;
    if (input.keyRingFailed) status = "unavailable";
    else if (input.credentialOperationsAllowed == null) status = "incomplete";
    else if (!input.credentialOperationsAllowed) status = "blocked";
    else status = "ready";
    checks.push({
      id: "credentials-data-protection",
      requirement: "required",
      status,
      titleKey: TITLE["credentials-data-protection"],
      bodyKey: bodyFor("credentials-data-protection", status),
      hrefPath: "settings",
      settingsTab: "security",
    });
  }

  // 11. Consent — operational connection + categories for intended operation.
  {
    let status: StudioReadinessStatus;
    let bodyKey: string;
    if (input.consentFailed || input.aiConnectionsFailed) {
      status = "unavailable";
      bodyKey = bodyFor("consent", status);
    } else if (!input.aiConnectionReady) {
      status = "incomplete";
      bodyKey = bodyFor("consent", status);
    } else if (input.canManageConsent === false && input.consentActive !== true) {
      status = "unauthorized";
      bodyKey = bodyFor("consent", status);
    } else if (input.consentActive !== true) {
      status = "incomplete";
      bodyKey = "contentStudio_ready_consent_categories_incomplete";
    } else {
      status = "ready";
      bodyKey = bodyFor("consent", status);
    }
    checks.push({
      id: "consent",
      requirement: "required",
      status,
      titleKey: TITLE.consent,
      bodyKey,
      hrefPath: "settings",
      settingsTab: "security",
    });
  }

  // 12. Semantic mappings (optional — suggestions never count as confirmed)
  {
    let status: StudioReadinessStatus;
    let bodyKey: string;
    if (input.mappingsFailed) {
      status = "unavailable";
      bodyKey = bodyFor("semantic-mappings", status);
    } else if (input.canManageMappings === false && (input.mappingsConfirmedCount ?? 0) === 0) {
      status = "unauthorized";
      bodyKey = bodyFor("semantic-mappings", status);
    } else if ((input.mappingsConfirmedCount ?? 0) > 0 && input.mappingsEvaluationIncomplete) {
      // Partial sample found write-eligible mappings — distinct from a complete evaluation.
      status = "ready";
      bodyKey = "contentStudio_ready_semantic_mappings_partial_eval";
    } else if ((input.mappingsConfirmedCount ?? 0) > 0) {
      status = "ready";
      bodyKey = bodyFor("semantic-mappings", status);
    } else if (input.mappingsEvaluationIncomplete) {
      status = "optional";
      bodyKey = "contentStudio_ready_semantic_mappings_incomplete_eval";
    } else {
      status = "optional"; // missing / suggested-only / invalid-only / no relevant types yet
      bodyKey = bodyFor("semantic-mappings", status);
    }
    checks.push({
      id: "semantic-mappings",
      requirement: "optional",
      status,
      titleKey: TITLE["semantic-mappings"],
      bodyKey,
      hrefPath: "settings",
      settingsTab: "mappings",
    });
  }

  const progress = progressOf(checks);
  const required = checks.filter((c) => c.requirement === "required");
  // Every mandatory check must be Ready — unresolved/incomplete/blocked never complete setup.
  const coreComplete = required.length > 0 && required.every((c) => c.status === "ready");

  const profileIsActive =
    (input.assignedProfileStatus ?? input.assignedProfile?.status ?? "").toString().trim().toLowerCase() ===
    "active";

  const welcomeCandidate =
    !input.selectedSiteRootKey &&
    !input.assignedProfile &&
    !input.aiConnectionReady &&
    (input.knowledgeSourceCount == null || input.knowledgeSourceCount === 0);

  const reviewCandidate =
    !!input.selectedSiteRootKey &&
    !!input.assignedProfile &&
    profileIsActive &&
    (input.aiConnectionReady === true || (input.knowledgeSourceCount ?? 0) > 0);

  return {
    checks,
    progress,
    cultureSelection,
    coreComplete,
    welcomeCandidate,
    reviewCandidate,
  };
}

export function formatReadinessProgress(progress: StudioReadinessProgress): string {
  if (progress.unresolved > 0) {
    return `${progress.completed} / ${progress.applicable + progress.unresolved} (${progress.unresolved} unavailable)`;
  }
  if (progress.applicable === 0) return "0 / 0";
  return `${progress.completed} / ${progress.applicable}`;
}

/** Session presentation only — never a substitute for persisted configuration. */
export const CONTENT_STUDIO_ONBOARDING_SESSION_KEY = "umbfy.contentStudio.onboarding.session";

export type OnboardingSessionState = {
  /** Website the presentation state applies to (never configuration completion). */
  siteRootKey?: string;
  /** User dismissed the welcome card without starting. */
  dismissedWelcome?: boolean;
  /** Last wizard step id the user was on (resume hint). */
  lastStepId?: string;
  /** Steps the user explicitly skipped this session. */
  skippedStepIds?: string[];
  /** User opened Review Setup intentionally. */
  reviewMode?: boolean;
};

function sessionStorageKey(siteRootKey?: string): string {
  const site = (siteRootKey ?? "").trim().toLowerCase() || "none";
  return `${CONTENT_STUDIO_ONBOARDING_SESSION_KEY}:${site}`;
}

export function readOnboardingSession(siteRootKey?: string): OnboardingSessionState {
  try {
    const raw = globalThis.sessionStorage?.getItem(sessionStorageKey(siteRootKey));
    if (!raw) return {};
    const parsed = JSON.parse(raw) as OnboardingSessionState;
    return parsed && typeof parsed === "object" ? parsed : {};
  } catch {
    return {};
  }
}

export function writeOnboardingSession(
  patch: Partial<OnboardingSessionState>,
  siteRootKey?: string,
): OnboardingSessionState {
  const site = siteRootKey ?? patch.siteRootKey;
  const next = { ...readOnboardingSession(site), ...patch, siteRootKey: site };
  try {
    globalThis.sessionStorage?.setItem(sessionStorageKey(site), JSON.stringify(next));
  } catch {
    // Ignore private mode / SSR.
  }
  return next;
}

export const ONBOARDING_STEP_IDS = [
  "website-languages",
  "business-profile",
  "brand-identity",
  "ai-connection",
  "website-knowledge",
  "semantic-mappings",
  "summary",
] as const;

export type OnboardingStepId = (typeof ONBOARDING_STEP_IDS)[number];

export function isOnboardingStepId(value: string | undefined): value is OnboardingStepId {
  return !!value && (ONBOARDING_STEP_IDS as readonly string[]).includes(value);
}

/**
 * Presentation resume for a website. When the target site has no saved session,
 * reset to the initial website-languages step (never carry another site's wizard state).
 */
export function resolveOnboardingPresentationForSite(
  siteRootKey: string | undefined,
  _previous?: { step?: OnboardingStepId; skippedStepIds?: string[]; reviewMode?: boolean },
): { step: OnboardingStepId; skippedStepIds: string[]; reviewMode: boolean; hasSavedSession: boolean } {
  const session = readOnboardingSession(siteRootKey);
  const hasSavedSession =
    isOnboardingStepId(session.lastStepId) ||
    (session.skippedStepIds?.length ?? 0) > 0 ||
    session.reviewMode === true ||
    session.dismissedWelcome === true;
  if (!hasSavedSession) {
    return {
      step: "website-languages",
      skippedStepIds: [],
      reviewMode: false,
      hasSavedSession: false,
    };
  }
  return {
    // Invalid/missing lastStepId must not inherit another website's presentation step.
    step: isOnboardingStepId(session.lastStepId) ? session.lastStepId : "website-languages",
    skippedStepIds: session.skippedStepIds ?? [],
    reviewMode: !!session.reviewMode,
    hasSavedSession: true,
  };
}

/** Capture website/culture/generation before async onboarding mutations. */
export type OnboardingMutationScope = {
  siteRootKey: string;
  culture: string;
  generation: number;
};

export function captureOnboardingMutationScope(input: {
  selectedSiteRootKey?: string;
  selectedCulture?: string;
  generation: number;
}): OnboardingMutationScope {
  return {
    siteRootKey: (input.selectedSiteRootKey ?? "").trim(),
    culture: (input.selectedCulture ?? "").trim(),
    generation: input.generation,
  };
}

/** True when the captured scope still matches the current Studio selection generation. */
export function isOnboardingMutationScopeCurrent(
  captured: OnboardingMutationScope,
  current: { selectedSiteRootKey?: string; generation: number },
): boolean {
  const site = (current.selectedSiteRootKey ?? "").trim();
  return captured.generation === current.generation && captured.siteRootKey === site;
}

/**
 * Capture activation intent before the confirmation modal.
 * Activation must use these values — never a later snapshot's profile.
 */
export type OnboardingActivationScope = OnboardingMutationScope & {
  profileId: string;
  expectedRevision: number;
  displayName: string;
};

export function captureOnboardingActivationScope(input: {
  selectedSiteRootKey?: string;
  selectedCulture?: string;
  generation: number;
  profileId?: string;
  expectedRevision?: number;
  displayName?: string;
}): OnboardingActivationScope | undefined {
  const siteRootKey = (input.selectedSiteRootKey ?? "").trim();
  const profileId = (input.profileId ?? "").trim();
  const expectedRevision = input.expectedRevision;
  if (!siteRootKey || !profileId || expectedRevision == null || !Number.isFinite(expectedRevision)) {
    return undefined;
  }
  return {
    siteRootKey,
    culture: (input.selectedCulture ?? "").trim(),
    generation: input.generation,
    profileId,
    expectedRevision,
    displayName: (input.displayName ?? "").trim(),
  };
}

/** True when site/culture/generation and the originally confirmed profile identity/revision remain current. */
export function isOnboardingActivationScopeCurrent(
  captured: OnboardingActivationScope,
  current: {
    selectedSiteRootKey?: string;
    selectedCulture?: string;
    generation: number;
    assignedProfileId?: string;
    assignedProfileRevision?: number;
    assignedProfileStatus?: string;
    canManageBusinessProfiles?: boolean;
  },
): boolean {
  if (
    !isOnboardingMutationScopeCurrent(captured, {
      selectedSiteRootKey: current.selectedSiteRootKey,
      generation: current.generation,
    })
  ) {
    return false;
  }
  if ((current.selectedCulture ?? "").trim() !== captured.culture) return false;
  if (current.canManageBusinessProfiles !== true) return false;
  if ((current.assignedProfileId ?? "").trim() !== captured.profileId) return false;
  if (current.assignedProfileRevision !== captured.expectedRevision) return false;
  return (current.assignedProfileStatus ?? "").trim().toLowerCase() === "draft";
}
