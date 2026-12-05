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
  /** Completed required checks among those that are applicable (evaluable). */
  completed: number;
  /** Required checks that are applicable (not loading / unavailable / unauthorized). */
  applicable: number;
  /** completed / applicable, or 0 when applicable is 0. Never a fake “score”. */
  ratio: number;
};

export type StudioReadinessReport = {
  checks: StudioReadinessCheck[];
  progress: StudioReadinessProgress;
  cultureSelection: CultureSelectionState;
  /** True when every required applicable check is ready (optional may remain open). */
  coreComplete: boolean;
  /** True when no website/profile/AI/knowledge required work remains incomplete/blocked. */
  welcomeCandidate: boolean;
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
  assignedProfile?: { id: string } | null;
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
  /** Enabled + installed connection covering the selected website (or global). */
  aiConnectionReady?: boolean;
  keyRingFailed?: boolean;
  credentialOperationsAllowed?: boolean | null;
  consentFailed?: boolean;
  consentActive?: boolean | null;
  canManageConsent?: boolean;
  mappingsFailed?: boolean;
  mappingsConfirmedCount?: number | null;
  canManageMappings?: boolean;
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

function progressOf(checks: readonly StudioReadinessCheck[]): StudioReadinessProgress {
  const required = checks.filter((c) => c.requirement === "required");
  const applicable = required.filter(
    (c) => c.status !== "loading" && c.status !== "unavailable" && c.status !== "unauthorized",
  );
  const completed = applicable.filter((c) => c.status === "ready").length;
  const applicableCount = applicable.length;
  return {
    completed,
    applicable: applicableCount,
    ratio: applicableCount === 0 ? 0 : completed / applicableCount,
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
      progress: { completed: 0, applicable: 0, ratio: 0 },
      cultureSelection: "unresolved",
      coreComplete: false,
      welcomeCandidate: false,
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

  // 3. Business profile assignment
  {
    let status: StudioReadinessStatus;
    if (input.profilesFailed || input.capabilitiesFailed) status = "unavailable";
    else if (input.canManageBusinessProfiles === false && !input.assignedProfile) status = "unauthorized";
    else if (!input.assignedProfile) status = "incomplete";
    else status = "ready";
    checks.push({
      id: "business-profile",
      requirement: "required",
      status,
      titleKey: TITLE["business-profile"],
      bodyKey: bodyFor("business-profile", status),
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

  // 9. AI connection for website
  {
    let status: StudioReadinessStatus;
    if (input.aiConnectionsFailed) status = "unavailable";
    else if ((input.providersInstalledCount ?? 0) === 0) status = "blocked";
    else if (!input.aiConnectionReady) status = "incomplete";
    else status = "ready";
    checks.push({
      id: "ai-connection",
      requirement: "required",
      status,
      titleKey: TITLE["ai-connection"],
      bodyKey: bodyFor("ai-connection", status),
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

  // 11. Consent
  {
    let status: StudioReadinessStatus;
    if (input.consentFailed || input.aiConnectionsFailed) status = "unavailable";
    else if (!input.aiConnectionReady) status = "incomplete";
    else if (input.canManageConsent === false && input.consentActive !== true) status = "unauthorized";
    else if (input.consentActive !== true) status = "incomplete";
    else status = "ready";
    checks.push({
      id: "consent",
      requirement: "required",
      status,
      titleKey: TITLE.consent,
      bodyKey: bodyFor("consent", status),
      hrefPath: "settings",
      settingsTab: "security",
    });
  }

  // 12. Semantic mappings (optional until objectives need write-eligible maps)
  {
    let status: StudioReadinessStatus;
    if (input.mappingsFailed) status = "unavailable";
    else if (input.canManageMappings === false && (input.mappingsConfirmedCount ?? 0) === 0)
      status = "unauthorized";
    else if ((input.mappingsConfirmedCount ?? 0) === 0) status = "optional";
    else status = "ready";
    checks.push({
      id: "semantic-mappings",
      requirement: "optional",
      status,
      titleKey: TITLE["semantic-mappings"],
      bodyKey: bodyFor("semantic-mappings", status),
      hrefPath: "settings",
      settingsTab: "mappings",
    });
  }

  const progress = progressOf(checks);
  const requiredIncomplete = checks.some(
    (c) =>
      c.requirement === "required" &&
      (c.status === "incomplete" || c.status === "blocked"),
  );
  const coreComplete =
    progress.applicable > 0 &&
    progress.completed === progress.applicable &&
    !requiredIncomplete;

  const welcomeCandidate =
    !input.selectedSiteRootKey &&
    !input.assignedProfile &&
    !input.aiConnectionReady &&
    (input.knowledgeSourceCount == null || input.knowledgeSourceCount === 0);

  return {
    checks,
    progress,
    cultureSelection,
    coreComplete,
    welcomeCandidate,
  };
}

export function formatReadinessProgress(progress: StudioReadinessProgress): string {
  if (progress.applicable === 0) return "0 / 0";
  return `${progress.completed} / ${progress.applicable}`;
}

/** Session presentation only — never a substitute for persisted configuration. */
export const CONTENT_STUDIO_ONBOARDING_SESSION_KEY = "umbfy.contentStudio.onboarding.session";

export type OnboardingSessionState = {
  /** User dismissed the welcome card without starting. */
  dismissedWelcome?: boolean;
  /** Last wizard step id the user was on (resume hint). */
  lastStepId?: string;
  /** Steps the user explicitly skipped this session. */
  skippedStepIds?: string[];
  /** User opened Review Setup intentionally. */
  reviewMode?: boolean;
};

export function readOnboardingSession(): OnboardingSessionState {
  try {
    const raw = globalThis.sessionStorage?.getItem(CONTENT_STUDIO_ONBOARDING_SESSION_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw) as OnboardingSessionState;
    return parsed && typeof parsed === "object" ? parsed : {};
  } catch {
    return {};
  }
}

export function writeOnboardingSession(patch: Partial<OnboardingSessionState>): OnboardingSessionState {
  const next = { ...readOnboardingSession(), ...patch };
  try {
    globalThis.sessionStorage?.setItem(CONTENT_STUDIO_ONBOARDING_SESSION_KEY, JSON.stringify(next));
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
