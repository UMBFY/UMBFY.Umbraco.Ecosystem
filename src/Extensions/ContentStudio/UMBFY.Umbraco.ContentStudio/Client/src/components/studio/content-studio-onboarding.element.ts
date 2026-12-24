import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import {
  CONTENT_STUDIO_SECTION_PATH,
  CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS,
  CONTENT_STUDIO_VIEW_BUSINESS_ALIAS,
  CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS,
  CONTENT_STUDIO_VIEW_HEALTH_ALIAS,
  CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS,
  CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS,
  CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS,
  CONTENT_STUDIO_VIEW_SETTINGS_ALIAS,
  CONTENT_STUDIO_NAV_ITEMS,
} from "../../constants.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import {
  assignBusinessProfileSite,
  createBusinessProfile,
  emptyBrandDocument,
  emptyBusinessDocument,
  fetchBusinessProfiles,
  fetchKnowledgeSources,
  profileCompleteness,
  updateBusinessProfile,
  type BusinessProfileView,
} from "../../api/content-studio-business-profiles.api.js";
import {
  fetchAiConsents,
  fetchAiKeyRingHealth,
  type AiConsentView,
  type AiKeyRingHealth,
} from "../../api/content-studio-ai-connections.api.js";
import { fetchAiProviders } from "../../api/content-studio-ai-providers.api.js";
import { fetchKnowledgeInventory } from "../../api/content-studio-knowledge-extraction.api.js";
import {
  fetchContentStudioInventory,
  fetchContentStudioSchema,
} from "../../api/content-studio-intelligence.api.js";
import { fetchEffectiveMappings } from "../../api/content-studio-mappings.api.js";
import {
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import { CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL } from "../../modals/business-profile-create.modal.token.js";
import {
  DestinationRequestGate,
  filterKnowledgeSourcesForStudioScope,
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
} from "./studio-destination.shared.js";
import {
  countInvalidMappings,
  countSuggestedMappings,
  countWriteEligibleMappings,
  hasOperationalConsentForAnyEligibleConnection,
  isAiConnectionConfigured,
  isAiConnectionOperationallyReady,
  normalizeBusinessProfileStatus,
  ONBOARDING_CONSENT_CATEGORIES_BASELINE,
  ONBOARDING_INVENTORY_SAMPLE_TAKE,
  ONBOARDING_MAPPING_TYPE_LIMIT,
  selectRelevantDocumentTypeKeys,
} from "./studio-ai-eligibility.js";
import {
  captureOnboardingActivationScope,
  captureOnboardingMutationScope,
  evaluateStudioReadiness,
  formatReadinessProgress,
  isOnboardingActivationScopeCurrent,
  isOnboardingMutationScopeCurrent,
  ONBOARDING_STEP_IDS,
  resolveOnboardingPresentationForSite,
  writeOnboardingSession,
  type OnboardingStepId,
  type StudioReadinessCheck,
  type StudioReadinessReport,
} from "./studio-readiness.js";
import "../content-studio-bi-knowledge.element.js";

const BRAND_MISSING_LABELS = new Set(["Brand name", "Logo", "Tone of voice"]);
const BUSINESS_INFO_LABELS = new Set([
  "Company name",
  "Description",
  "Mission",
  "Contact",
  "Products or services",
  "Audiences",
  "Website assignment",
]);

@customElement("umbfy-content-studio-onboarding")
export class ContentStudioOnboardingElement extends UmbLitElement {
  @state() private _snapshot?: StudioSnapshot;
  @state() private _step: OnboardingStepId = "website-languages";
  @state() private _report?: StudioReadinessReport;
  @state() private _profiles: BusinessProfileView[] = [];
  @state() private _keyRing?: AiKeyRingHealth;
  @state() private _loadingExtras = false;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _busy = false;
  @state() private _skipped = new Set<string>();
  @state() private _reviewMode = false;

  #studio?: ContentStudioStudioContext;
  #generation = -1;
  #loadKey = "";
  #gate = new DestinationRequestGate();

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.#studio = ctx;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        if (snapshot.loading) return;
        this.#hydrateSession(snapshot.selectedSiteRootKey);
        const key = `${snapshot.generation}|${snapshot.selectedSiteRootKey ?? ""}|${snapshot.selectedCulture ?? ""}`;
        if (key === this.#loadKey) return;
        this.#loadKey = key;
        this.#generation = snapshot.generation;
        void this.#reload();
      });
    });
  }

  #hydrateSession(siteRootKey?: string): void {
    // Website without saved presentation state must reset — never carry another site's wizard step.
    const presentation = resolveOnboardingPresentationForSite(siteRootKey, {
      step: this._step,
      skippedStepIds: [...this._skipped],
      reviewMode: this._reviewMode,
    });
    this._step = presentation.step;
    this._skipped = new Set(presentation.skippedStepIds);
    this._reviewMode = presentation.reviewMode;
  }

  /** Force readiness re-evaluation after config mutations (even when generation is unchanged). */
  #forceReload(): void {
    this.#loadKey = "";
    void this.#reload();
  }

  disconnectedCallback(): void {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    const config = auth.getOpenApiConfiguration();
    return { base: config.base, credentials: config.credentials, token: config.token };
  }

  async #reload(): Promise<void> {
    const studio = this.#studio;
    const snap = this._snapshot;
    if (!studio || !snap) return;
    const { signal, isCurrent } = this.#gate.begin(studio.createScopeSignal());
    const generation = this.#generation;
    this._loadingExtras = true;
    this._error = undefined;

    try {
      const getConfig = () => this.#authConfig();
      const site = snap.selectedSiteRootKey;
      const cultureState = resolveCultureSelectionState(snap);

      let consentsForbidden = false;
      const [profiles, providers, keyRing, consents] = await Promise.all([
        snap.profilesFailed
          ? Promise.resolve([] as BusinessProfileView[])
          : fetchBusinessProfiles(getConfig, signal).catch(() => [] as BusinessProfileView[]),
        fetchAiProviders(getConfig, signal)
          .then((response) => response)
          .catch(() => null),
        fetchAiKeyRingHealth(getConfig, signal).catch(() => null),
        fetchAiConsents(getConfig, undefined, signal).catch((error) => {
          if (error instanceof ContentStudioRequestError && error.status === 403) {
            consentsForbidden = true;
            return [] as AiConsentView[];
          }
          return null;
        }),
      ]);
      if (!isCurrent() || studio.getGeneration() !== generation) return;

      this._profiles = profiles;
      this._keyRing = keyRing ?? undefined;

      let businessInfoMissing: string[] | null = null;
      let brandMissing: string[] | null = null;
      let businessInfoFailed = false;
      let brandFailed = false;
      const profile = snap.assignedProfile;
      if (profile) {
        try {
          const completeness = profileCompleteness(profile);
          businessInfoMissing = completeness.missing.filter((m) => BUSINESS_INFO_LABELS.has(m));
          brandMissing = completeness.missing.filter((m) => BRAND_MISSING_LABELS.has(m));
        } catch {
          businessInfoFailed = true;
          brandFailed = true;
        }
      }

      let knowledgeSourceCount: number | null = null;
      let knowledgeFailed = false;
      let knowledgeExtractedCount: number | null = null;
      let knowledgeExtractionFailed = false;
      let knowledgeExtractionHasFailures = false;
      const cultureFilter = studioCultureFilterFromSelection(cultureState, snap.selectedCulture);
      if (profile?.id && site && cultureState !== "unresolved") {
        try {
          const sources = await fetchKnowledgeSources(profile.id, getConfig, signal);
          if (!isCurrent() || studio.getGeneration() !== generation) return;
          // Shared profiles: only count sources applicable to the selected website/culture.
          knowledgeSourceCount = filterKnowledgeSourcesForStudioScope(
            sources,
            site,
            snap.selectedCulture,
            cultureFilter,
          ).length;
          try {
            const inventory = await fetchKnowledgeInventory(
              profile.id,
              {
                skip: 0,
                take: 25,
                siteRootKey: site,
                culture: cultureState === "invariant" ? null : snap.selectedCulture ?? null,
                cultureScoped: true,
              },
              getConfig,
              signal,
            );
            if (!isCurrent() || studio.getGeneration() !== generation) return;
            knowledgeExtractedCount = inventory.total;
            knowledgeExtractionHasFailures = (inventory.items ?? []).some((item) => {
              const status = String(item.extractionStatus ?? "").toLowerCase();
              return status === "failed" || status === "stale" || status === "error";
            });
          } catch {
            knowledgeExtractionFailed = true;
          }
        } catch {
          knowledgeFailed = true;
        }
      }

      let mappingsConfirmedCount: number | null = null;
      let mappingsSuggestedCount: number | null = null;
      let mappingsInvalidCount: number | null = null;
      let mappingsFailed = false;
      let mappingsEvaluationIncomplete = false;
      // Do not infer mutation rights from a successful read — only mark false on explicit 403.
      let canManageMappings: boolean | undefined = undefined;
      if (site && cultureState !== "unresolved") {
        try {
          const [schema, inventory] = await Promise.all([
            fetchContentStudioSchema(getConfig, signal),
            fetchContentStudioInventory(
              getConfig,
              {
                skip: 0,
                take: ONBOARDING_INVENTORY_SAMPLE_TAKE,
                siteRootKey: site,
                culture: cultureState === "invariant" ? undefined : snap.selectedCulture,
              },
              signal,
            ),
          ]);
          if (!isCurrent() || studio.getGeneration() !== generation) return;
          const aliases = (inventory.items ?? []).map((item) => item.documentTypeAlias);
          const relevant = selectRelevantDocumentTypeKeys({
            schemaDocumentTypes: schema.documentTypes ?? [],
            inventoryAliases: aliases,
            limit: ONBOARDING_MAPPING_TYPE_LIMIT,
          });
          mappingsEvaluationIncomplete =
            relevant.truncated || inventory.truncated === true || inventory.total > (inventory.items?.length ?? 0);
          if (relevant.keys.length === 0) {
            mappingsConfirmedCount = 0;
            mappingsSuggestedCount = 0;
            mappingsInvalidCount = 0;
          } else {
            let confirmed = 0;
            let suggested = 0;
            let invalid = 0;
            for (const typeKey of relevant.keys) {
              const effective = await fetchEffectiveMappings(
                getConfig,
                typeKey,
                site,
                cultureState === "invariant" ? undefined : snap.selectedCulture,
                signal,
              );
              if (!isCurrent() || studio.getGeneration() !== generation) return;
              const maps = effective.mappings ?? [];
              confirmed += countWriteEligibleMappings(maps);
              suggested += countSuggestedMappings(maps);
              invalid += countInvalidMappings(maps);
            }
            mappingsConfirmedCount = confirmed;
            mappingsSuggestedCount = suggested;
            mappingsInvalidCount = invalid;
          }
        } catch (error) {
          if (error instanceof ContentStudioRequestError && error.status === 403) {
            canManageMappings = false;
            mappingsConfirmedCount = 0;
          } else {
            mappingsFailed = true;
          }
        }
      }

      const connections = snap.aiConnections ?? [];
      const aiConnectionConfigured =
        !snap.aiConnectionsFailed && isAiConnectionConfigured(connections, site);
      const aiConnectionReady =
        !snap.aiConnectionsFailed && isAiConnectionOperationallyReady(connections, site);

      let canManageConsent: boolean | undefined = consentsForbidden ? false : undefined;
      let consentFailed = consents === null;
      let consentRows: AiConsentView[] | null = consents;

      // Load connection-scoped consents for all operational eligible connections (not only the first).
      if (aiConnectionReady && !snap.aiConnectionsFailed && canManageConsent !== false) {
        try {
          // Broad list already loaded; keep it. A 403 on the list marks manage denied.
          if (consentRows == null) {
            consentRows = await fetchAiConsents(getConfig, undefined, signal);
            if (!isCurrent() || studio.getGeneration() !== generation) return;
          }
          consentFailed = false;
        } catch (error) {
          if (error instanceof ContentStudioRequestError && error.status === 403) {
            canManageConsent = false;
            consentFailed = false;
            consentRows = [];
          } else {
            consentFailed = true;
            consentRows = null;
          }
        }
      }

      const activeConsent =
        consentRows == null
          ? null
          : hasOperationalConsentForAnyEligibleConnection(
              connections,
              consentRows,
              site,
              ONBOARDING_CONSENT_CATEGORIES_BASELINE,
            );

      const providersFailed = providers === null;
      const providersInstalledCount = providers?.providers?.length ?? null;
      const keyRingFailed = keyRing === null;
      const assignedStatus = normalizeBusinessProfileStatus(snap.assignedProfile?.status);

      this._report = evaluateStudioReadiness({
        websitesFailed: snap.websitesFailed,
        culturesFailed: snap.culturesFailed,
        profilesFailed: snap.profilesFailed,
        capabilitiesFailed: snap.capabilitiesFailed,
        aiConnectionsFailed: snap.aiConnectionsFailed,
        websitesCount: snap.websites.length,
        selectedSiteRootKey: snap.selectedSiteRootKey,
        culturesCount: snap.cultures.length,
        selectedCulture: snap.selectedCulture,
        assignedProfile: snap.assignedProfile,
        assignedProfileStatus: assignedStatus,
        canManageBusinessProfiles: snap.capabilities.canManageBusinessProfiles,
        canManageBrandGuidelines: snap.capabilities.canManageBrandGuidelines,
        canManageKnowledgeSources: snap.capabilities.canManageKnowledgeSources,
        businessInfoMissing,
        businessInfoFailed,
        brandMissing,
        brandFailed,
        knowledgeSourceCount,
        knowledgeFailed,
        knowledgeExtractedCount,
        knowledgeExtractionFailed,
        knowledgeExtractionHasFailures,
        providersInstalledCount,
        providersFailed,
        aiConnectionConfigured,
        aiConnectionReady,
        keyRingFailed,
        credentialOperationsAllowed: keyRing?.credentialOperationsAllowed ?? null,
        consentFailed,
        consentActive: activeConsent,
        canManageConsent,
        mappingsFailed,
        mappingsConfirmedCount,
        mappingsSuggestedCount,
        mappingsInvalidCount,
        mappingsEvaluationIncomplete,
        canManageMappings,
      });
      if (!isCurrent() || studio.getGeneration() !== generation) return;
      this._loadingExtras = false;
    } catch (error) {
      if (!isCurrent() || studio.getGeneration() !== generation) return;
      this._error = requestErrorKind(error);
      this._loadingExtras = false;
    }
  }

  #href(pathname: string, query?: string): string {
    const base = `${CONTENT_STUDIO_SECTION_PATH}/view/${pathname}`;
    return query ? `${base}?${query}` : base;
  }

  #hrefForAlias(alias: string): string {
    const item = CONTENT_STUDIO_NAV_ITEMS.find((n) => n.alias === alias);
    return this.#href(item?.pathname ?? "overview");
  }

  #persistStep(step: OnboardingStepId): void {
    this._step = step;
    writeOnboardingSession(
      { lastStepId: step, skippedStepIds: [...this._skipped], reviewMode: this._reviewMode },
      this._snapshot?.selectedSiteRootKey,
    );
  }

  #stepIndex(): number {
    return ONBOARDING_STEP_IDS.indexOf(this._step);
  }

  #go(delta: number): void {
    const next = this.#stepIndex() + delta;
    if (next < 0 || next >= ONBOARDING_STEP_IDS.length) return;
    this.#persistStep(ONBOARDING_STEP_IDS[next]!);
  }

  #skipCurrent(): void {
    const optional = this._step === "brand-identity" || this._step === "semantic-mappings" || this._step === "website-knowledge";
    if (!optional && this._step !== "website-knowledge") return;
    this._skipped = new Set(this._skipped).add(this._step);
    writeOnboardingSession(
      { skippedStepIds: [...this._skipped] },
      this._snapshot?.selectedSiteRootKey,
    );
    this.#go(1);
  }

  async #selectWebsite(ev: Event): Promise<void> {
    const value = (ev.target as HTMLSelectElement).value || undefined;
    await this.#studio?.selectWebsite(value);
  }

  async #selectCulture(ev: Event): Promise<void> {
    const value = (ev.target as HTMLSelectElement).value || undefined;
    await this.#studio?.selectCulture(value);
  }

  async #createProfile(): Promise<void> {
    if (!this._snapshot?.capabilities.canManageBusinessProfiles || this._busy) return;
    const scope = captureOnboardingMutationScope({
      selectedSiteRootKey: this._snapshot.selectedSiteRootKey,
      selectedCulture: this._snapshot.selectedCulture,
      generation: this.#generation,
    });
    if (!scope.siteRootKey) return;

    let displayName = "";
    try {
      const value = await umbOpenModal(this, CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL, { data: {} });
      displayName = value?.displayName?.trim() ?? "";
    } catch {
      return;
    }
    if (!displayName) return;

    // Abort if the user switched website/culture while the modal was open.
    const snapAfterModal = this._snapshot;
    if (
      !snapAfterModal ||
      !isOnboardingMutationScopeCurrent(scope, {
        selectedSiteRootKey: snapAfterModal.selectedSiteRootKey,
        generation: this.#studio?.getGeneration() ?? this.#generation,
      })
    ) {
      this._error = "failed";
      return;
    }

    this._busy = true;
    let createdId: string | undefined;
    try {
      const created = await createBusinessProfile(
        {
          displayName,
          status: "Draft",
          business: emptyBusinessDocument(),
          brand: emptyBrandDocument(),
        },
        () => this.#authConfig(),
      );
      createdId = created.id;

      const snapAfterCreate = this._snapshot;
      if (
        !snapAfterCreate ||
        !isOnboardingMutationScopeCurrent(scope, {
          selectedSiteRootKey: snapAfterCreate.selectedSiteRootKey,
          generation: this.#studio?.getGeneration() ?? this.#generation,
        })
      ) {
        // Profile exists but must not be assigned to a different website — leave unassigned.
        await this.#studio?.refresh();
        this.#forceReload();
        return;
      }

      await assignBusinessProfileSite(
        created.id,
        { siteRootKey: scope.siteRootKey },
        () => this.#authConfig(),
      );
      await this.#studio?.refresh();
      this.#forceReload();
    } catch (error) {
      this._error = requestErrorKind(error);
      // Partial create: refresh so the orphan draft is visible in Business & Brand.
      if (createdId) {
        await this.#studio?.refresh();
        this.#forceReload();
      }
    } finally {
      this._busy = false;
    }
  }

  async #assignExisting(ev: Event): Promise<void> {
    const profileId = (ev.target as HTMLSelectElement).value;
    if (!profileId || !this._snapshot?.capabilities.canManageBusinessProfiles || this._busy) return;
    const scope = captureOnboardingMutationScope({
      selectedSiteRootKey: this._snapshot.selectedSiteRootKey,
      selectedCulture: this._snapshot.selectedCulture,
      generation: this.#generation,
    });
    if (!scope.siteRootKey) return;
    this._busy = true;
    try {
      const snapNow = this._snapshot;
      if (
        !snapNow ||
        !isOnboardingMutationScopeCurrent(scope, {
          selectedSiteRootKey: snapNow.selectedSiteRootKey,
          generation: this.#studio?.getGeneration() ?? this.#generation,
        })
      ) {
        return;
      }
      await assignBusinessProfileSite(profileId, { siteRootKey: scope.siteRootKey }, () => this.#authConfig());
      await this.#studio?.refresh();
      this.#forceReload();
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busy = false;
    }
  }

  /** Explicit activation only — never automatic when creating/assigning Draft profiles. */
  async #activateAssignedProfile(): Promise<void> {
    const snap = this._snapshot;
    const profile = snap?.assignedProfile;
    if (!profile || !snap?.capabilities.canManageBusinessProfiles || this._busy) return;
    if (normalizeBusinessProfileStatus(profile.status) !== "Draft") return;

    // Capture intended website/culture/generation/profile/revision BEFORE the confirmation modal.
    const activation = captureOnboardingActivationScope({
      selectedSiteRootKey: snap.selectedSiteRootKey,
      selectedCulture: snap.selectedCulture,
      generation: this.#generation,
      profileId: profile.id,
      expectedRevision: profile.revision,
      displayName: profile.displayName,
    });
    if (!activation) return;
    const businessDocument = profile.business;

    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, {
        data: {
          headline: this.localize.term("contentStudio_biActivate"),
          content: this.localize.term("contentStudio_onboardingActivateConfirm"),
          confirmLabel: this.localize.term("contentStudio_biActivate"),
          color: "warning",
        },
      });
    } catch {
      return;
    }

    this._busy = true;
    try {
      const snapNow = this._snapshot;
      if (
        !snapNow ||
        !isOnboardingActivationScopeCurrent(activation, {
          selectedSiteRootKey: snapNow.selectedSiteRootKey,
          selectedCulture: snapNow.selectedCulture,
          generation: this.#studio?.getGeneration() ?? this.#generation,
          assignedProfileId: snapNow.assignedProfile?.id,
          assignedProfileRevision: snapNow.assignedProfile?.revision,
          assignedProfileStatus: snapNow.assignedProfile?.status,
          canManageBusinessProfiles: snapNow.capabilities.canManageBusinessProfiles,
        })
      ) {
        // Website/culture switched, profile reassigned, revision changed, or rights/lifecycle no longer Draft.
        this._error = "failed";
        return;
      }

      // Activate only the originally confirmed profile — never a later snapshot's assignment.
      await updateBusinessProfile(
        activation.profileId,
        {
          displayName: activation.displayName || snapNow.assignedProfile!.displayName,
          status: "Active",
          business: businessDocument,
          expectedRevision: activation.expectedRevision,
        },
        () => this.#authConfig(),
      );
      await this.#studio?.refresh();
      this.#forceReload();
    } catch (error) {
      this._error = requestErrorKind(error);
    } finally {
      this._busy = false;
    }
  }

  #check(id: string): StudioReadinessCheck | undefined {
    return this._report?.checks.find((c) => c.id === id);
  }

  #stepTitleKey(id: OnboardingStepId): string {
    const keys: Record<OnboardingStepId, string> = {
      "website-languages": "contentStudio_onboardingStep_website_languages",
      "business-profile": "contentStudio_onboardingStep_business_profile",
      "brand-identity": "contentStudio_onboardingStep_brand_identity",
      "ai-connection": "contentStudio_onboardingStep_ai_connection",
      "website-knowledge": "contentStudio_onboardingStep_website_knowledge",
      "semantic-mappings": "contentStudio_onboardingStep_semantic_mappings",
      summary: "contentStudio_onboardingStep_summary",
    };
    return keys[id];
  }

  #statusBadge(status: string) {
    const statusKeys: Record<string, string> = {
      ready: "contentStudio_readyStatus_ready",
      incomplete: "contentStudio_readyStatus_incomplete",
      optional: "contentStudio_readyStatus_optional",
      blocked: "contentStudio_readyStatus_blocked",
      unauthorized: "contentStudio_readyStatus_unauthorized",
      unavailable: "contentStudio_readyStatus_unavailable",
      loading: "contentStudio_readyStatus_loading",
    };
    const term = statusKeys[status] ?? "contentStudio_readyStatus_unavailable";
    return html`<span class="badge status-${status}" data-testid=${`cs-ready-status-${status}`}>${this.localize.term(term)}</span>`;
  }

  override render() {
    const snap = this._snapshot;
    if (!snap || (snap.loading && !this._report)) {
      return html`<div class="page" data-testid="cs-onboarding"><uui-loader></uui-loader></div>`;
    }

    if (this._error === "unauthorized" || this._error === "forbidden") {
      return html`
        <div class="page" data-testid="cs-onboarding">
          <uui-box>
            <p>${this.localize.term(this._error === "unauthorized" ? "contentStudio_statusUnauthorized" : "contentStudio_statusForbidden")}</p>
          </uui-box>
        </div>
      `;
    }

    const report = this._report;
    const progressLabel = report ? formatReadinessProgress(report.progress) : "—";

    return html`
      <div class="page" data-testid="cs-onboarding">
        <header class="header">
          <div>
            <h1>${this.localize.term(this._reviewMode ? "contentStudio_onboardingReviewTitle" : "contentStudio_onboardingTitle")}</h1>
            <p>${this.localize.term("contentStudio_onboardingTagline")}</p>
          </div>
          <div class="progress" data-testid="cs-onboarding-progress">
            <strong>${this.localize.term("contentStudio_onboardingProgress")}</strong>
            <span>${progressLabel}</span>
            ${this._loadingExtras ? html`<uui-loader-circle></uui-loader-circle>` : nothing}
          </div>
        </header>

        <nav class="steps" aria-label=${this.localize.term("contentStudio_onboardingStepsLabel")}>
          ${ONBOARDING_STEP_IDS.map((id, index) => {
            const active = id === this._step;
            const skipped = this._skipped.has(id);
            return html`
              <button
                type="button"
                class="step ${active ? "active" : ""} ${skipped ? "skipped" : ""}"
                data-testid=${`cs-onboarding-step-${id}`}
                @click=${() => this.#persistStep(id)}
              >
                <span class="step-index">${index + 1}</span>
                <span class="step-label">${this.localize.term(this.#stepTitleKey(id))}</span>
              </button>
            `;
          })}
        </nav>

        <uui-box class="panel">
          ${this.#renderStep(snap)}
        </uui-box>

        <footer class="footer">
          <uui-button look="secondary" data-testid="cs-onboarding-exit" href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS)}
            >${this.localize.term("contentStudio_onboardingExit")}</uui-button
          >
          <div class="footer-actions">
            ${this.#stepIndex() > 0
              ? html`<uui-button look="secondary" data-testid="cs-onboarding-back" @click=${() => this.#go(-1)}
                  >${this.localize.term("contentStudio_onboardingBack")}</uui-button
                >`
              : nothing}
            ${this._step === "brand-identity" || this._step === "semantic-mappings" || this._step === "website-knowledge"
              ? html`<uui-button look="secondary" data-testid="cs-onboarding-skip" @click=${() => this.#skipCurrent()}
                  >${this.localize.term("contentStudio_onboardingSkip")}</uui-button
                >`
              : nothing}
            ${this._step !== "summary"
              ? html`<uui-button look="primary" color="positive" data-testid="cs-onboarding-next" @click=${() => this.#go(1)}
                  >${this.localize.term("contentStudio_onboardingNext")}</uui-button
                >`
              : html`<uui-button look="primary" color="positive" data-testid="cs-onboarding-finish" href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS)}
                  >${this.localize.term("contentStudio_onboardingFinish")}</uui-button
                >`}
          </div>
        </footer>
      </div>
    `;
  }

  #renderStep(snap: StudioSnapshot) {
    switch (this._step) {
      case "website-languages":
        return this.#renderWebsiteStep(snap);
      case "business-profile":
        return this.#renderProfileStep(snap);
      case "brand-identity":
        return this.#renderBrandStep(snap);
      case "ai-connection":
        return this.#renderAiStep(snap);
      case "website-knowledge":
        return this.#renderKnowledgeStep(snap);
      case "semantic-mappings":
        return this.#renderMappingsStep();
      case "summary":
      default:
        return this.#renderSummary(snap);
    }
  }

  #renderWebsiteStep(snap: StudioSnapshot) {
    const check = this.#check("website");
    const cultureCheck = this.#check("culture");
    return html`
      <div data-testid="cs-onboarding-panel-website">
        <h2>${this.localize.term(this.#stepTitleKey("website-languages"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingWebsiteBody")}</p>
        ${check ? this.#statusBadge(check.status) : nothing}
        ${snap.websitesFailed
          ? html`<p class="muted">${this.localize.term("contentStudio_studioWebsiteFailed")}</p>`
          : html`
              <label class="field">
                <span>${this.localize.term("contentStudio_studioWebsite")}</span>
                <select data-testid="cs-onboarding-website" .value=${snap.selectedSiteRootKey ?? ""} @change=${(e: Event) => void this.#selectWebsite(e)}>
                    <option value="">${this.localize.term("contentStudio_onboardingSelectWebsite")}</option>
                  ${snap.websites.map(
                    (w) => html`<option value=${w.key} ?selected=${w.key === snap.selectedSiteRootKey}>${w.name}${w.profileId ? "" : ` (${this.localize.term("contentStudio_onboardingNoProfile")})`}</option>`,
                  )}
                </select>
              </label>
            `}
        <h3>${this.localize.term("contentStudio_studioCulture")}</h3>
        ${cultureCheck ? this.#statusBadge(cultureCheck.status) : nothing}
        ${snap.culturesFailed
          ? html`<p class="muted">${this.localize.term("contentStudio_studioCultureFailed")}</p>`
          : snap.cultures.length === 0
            ? html`<p class="muted">${this.localize.term("contentStudio_onboardingInvariantOnly")}</p>`
            : html`
                <label class="field">
                  <span>${this.localize.term("contentStudio_studioCulture")}</span>
                  <select data-testid="cs-onboarding-culture" .value=${snap.selectedCulture ?? ""} @change=${(e: Event) => void this.#selectCulture(e)}>
                    <option value="">${this.localize.term("contentStudio_onboardingSelectCulture")}</option>
                    ${snap.cultures.map((c) => html`<option value=${c.isoCode} ?selected=${c.isoCode === snap.selectedCulture}>${c.name ?? c.isoCode}</option>`)}
                  </select>
                </label>
                <p class="muted">${this.localize.term("contentStudio_onboardingCultureHint")}</p>
              `}
      </div>
    `;
  }

  #renderProfileStep(snap: StudioSnapshot) {
    const check = this.#check("business-profile");
    const canManage = snap.capabilities.canManageBusinessProfiles;
    const status = normalizeBusinessProfileStatus(snap.assignedProfile?.status);
    return html`
      <div data-testid="cs-onboarding-panel-profile">
        <h2>${this.localize.term(this.#stepTitleKey("business-profile"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingProfileBody")}</p>
        ${check ? this.#statusBadge(check.status) : nothing}
        ${!snap.selectedSiteRootKey
          ? html`<p class="muted">${this.localize.term("contentStudio_onboardingNeedWebsite")}</p>`
          : html`
              <p>
                <strong>${this.localize.term("contentStudio_studioBusinessProfile")}:</strong>
                ${snap.assignedProfile?.displayName ?? this.localize.term("contentStudio_studioProfileMissing")}
                ${snap.assignedProfile
                  ? html`<span class="muted" data-testid="cs-onboarding-profile-status"> (${status})</span>`
                  : nothing}
              </p>
              ${status === "Draft" && canManage
                ? html`
                    <p class="warn" data-testid="cs-onboarding-profile-draft-hint">
                      ${this.localize.term("contentStudio_onboardingProfileDraftHint")}
                    </p>
                    <uui-button
                      look="primary"
                      data-testid="cs-onboarding-activate-profile"
                      ?disabled=${this._busy}
                      @click=${() => void this.#activateAssignedProfile()}
                      >${this.localize.term("contentStudio_biActivate")}</uui-button
                    >
                  `
                : nothing}
              ${status === "Archived"
                ? html`<p class="warn">${this.localize.term("contentStudio_onboardingProfileArchivedHint")}</p>`
                : nothing}
              ${canManage
                ? html`
                    <div class="row">
                      <uui-button look="secondary" data-testid="cs-onboarding-create-profile" ?disabled=${this._busy} @click=${() => void this.#createProfile()}
                        >${this.localize.term("contentStudio_onboardingCreateProfile")}</uui-button
                      >
                      <label class="field grow">
                        <span>${this.localize.term("contentStudio_onboardingAssignExisting")}</span>
                        <select data-testid="cs-onboarding-assign-profile" ?disabled=${this._busy} @change=${(e: Event) => void this.#assignExisting(e)}>
                          <option value="">${this.localize.term("contentStudio_onboardingSelectProfile")}</option>
                          ${this._profiles
                            .filter((p) => p.status !== "Archived")
                            .map((p) => html`<option value=${p.id}>${p.displayName} (${p.status})</option>`)}
                        </select>
                      </label>
                    </div>
                    <p class="muted">${this.localize.term("contentStudio_onboardingDiscoveryHint")}</p>
                    <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_BUSINESS_ALIAS)}>${this.localize.term("contentStudio_onboardingOpenBusiness")}</a>
                  `
                : html`<p class="muted">${this.localize.term("contentStudio_onboardingProfileUnauthorized")}</p>`}
            `}
      </div>
    `;
  }
  #renderBrandStep(snap: StudioSnapshot) {
    const check = this.#check("brand-guidelines");
    return html`
      <div data-testid="cs-onboarding-panel-brand">
        <h2>${this.localize.term(this.#stepTitleKey("brand-identity"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingBrandBody")}</p>
        ${check ? this.#statusBadge(check.status) : nothing}
        <ul class="checklist">
          <li>${this.localize.term("contentStudio_onboardingBrandCompany")}</li>
          <li>${this.localize.term("contentStudio_onboardingBrandLogo")}</li>
          <li>${this.localize.term("contentStudio_onboardingBrandColors")}</li>
          <li>${this.localize.term("contentStudio_onboardingBrandTypography")}</li>
          <li>${this.localize.term("contentStudio_onboardingBrandAudience")}</li>
          <li>${this.localize.term("contentStudio_onboardingBrandTone")}</li>
          <li>${this.localize.term("contentStudio_onboardingBrandTerms")}</li>
        </ul>
        <p class="muted">${this.localize.term("contentStudio_onboardingBrandOptional")}</p>
        ${snap.assignedProfile
          ? html`<a data-testid="cs-onboarding-open-brand" href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_BUSINESS_ALIAS)}
              >${this.localize.term("contentStudio_onboardingOpenBusiness")}</a
            >`
          : html`<p class="muted">${this.localize.term("contentStudio_onboardingNeedProfile")}</p>`}
      </div>
    `;
  }

  #renderAiStep(snap: StudioSnapshot) {
    const provider = this.#check("ai-providers");
    const connection = this.#check("ai-connection");
    const keyRing = this.#check("credentials-data-protection");
    const consent = this.#check("consent");
    return html`
      <div data-testid="cs-onboarding-panel-ai">
        <h2>${this.localize.term(this.#stepTitleKey("ai-connection"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingAiBody")}</p>
        <ul class="checks">
          ${[provider, connection, keyRing, consent].filter(Boolean).map(
            (c) => html`
              <li>
                <strong>${this.localize.term(c!.titleKey)}</strong>
                ${this.#statusBadge(c!.status)}
                <span class="muted">${this.localize.term(c!.bodyKey)}</span>
              </li>
            `,
          )}
        </ul>
        ${this._keyRing && !this._keyRing.credentialOperationsAllowed
          ? html`<p class="warn" data-testid="cs-onboarding-keyring-blocked">${this.localize.term("contentStudio_onboardingKeyRingBlocked")}</p>`
          : nothing}
        <p class="muted">${this.localize.term("contentStudio_onboardingAiNoChatgpt")}</p>
        <a data-testid="cs-onboarding-open-ai" href=${this.#href("settings", "tab=ai")}
          >${this.localize.term("contentStudio_onboardingOpenSettingsAi")}</a
        >
        ${snap.aiConnectionsFailed
          ? html`<p class="muted">${this.localize.term("contentStudio_studioAiUnavailable")}</p>`
          : nothing}
      </div>
    `;
  }

  #renderKnowledgeStep(snap: StudioSnapshot) {
    const sources = this.#check("knowledge-sources");
    const extraction = this.#check("knowledge-extraction");
    const cultureState = resolveCultureSelectionState(snap);
    return html`
      <div data-testid="cs-onboarding-panel-knowledge">
        <h2>${this.localize.term(this.#stepTitleKey("website-knowledge"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingKnowledgeBody")}</p>
        ${sources ? this.#statusBadge(sources.status) : nothing}
        ${extraction ? html`<div>${this.#statusBadge(extraction.status)}</div>` : nothing}
        <p class="muted">${this.localize.term("contentStudio_onboardingKnowledgeNoExternal")}</p>
        ${!snap.assignedProfile
          ? html`<p class="muted">${this.localize.term("contentStudio_onboardingNeedProfile")}</p>`
          : cultureState === "unresolved"
            ? html`<p class="muted">${this.localize.term("contentStudio_knowledgeCultureFailed")}</p>`
            : !snap.selectedSiteRootKey
              ? html`<p class="muted">${this.localize.term("contentStudio_onboardingNeedWebsite")}</p>`
              : html`
                  <umbfy-content-studio-bi-knowledge
                    .profileId=${snap.assignedProfile.id}
                    .assignments=${snap.assignedProfile.assignments ?? []}
                    .canManage=${snap.capabilities.canManageKnowledgeSources}
                    .documentPickerAvailable=${true}
                    .active=${true}
                    .languages=${snap.cultures}
                    .lockScope=${true}
                    .preferredSiteRootKey=${snap.selectedSiteRootKey}
                    .cultureFilter=${cultureState === "invariant"
                      ? { kind: "invariant" as const }
                      : { kind: "culture" as const, culture: snap.selectedCulture! }}
                  ></umbfy-content-studio-bi-knowledge>
                `}
        <p>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS)}>${this.localize.term("contentStudio_navKnowledge")}</a>
        </p>
      </div>
    `;
  }

  #renderMappingsStep() {
    const check = this.#check("semantic-mappings");
    return html`
      <div data-testid="cs-onboarding-panel-mappings">
        <h2>${this.localize.term(this.#stepTitleKey("semantic-mappings"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingMappingsBody")}</p>
        ${check ? this.#statusBadge(check.status) : nothing}
        <p class="muted">${this.localize.term("contentStudio_onboardingMappingsNoSilent")}</p>
        <a data-testid="cs-onboarding-open-mappings" href=${this.#href("settings", "tab=mappings")}
          >${this.localize.term("contentStudio_onboardingOpenMappings")}</a
        >
      </div>
    `;
  }

  #renderSummary(snap: StudioSnapshot) {
    const report = this._report;
    const groups = {
      completed: report?.checks.filter((c) => c.status === "ready") ?? [],
      optional: report?.checks.filter((c) => c.status === "optional") ?? [],
      blocking: report?.checks.filter((c) => c.status === "incomplete" || c.status === "blocked") ?? [],
      unavailable: report?.checks.filter((c) => c.status === "unavailable" || c.status === "unauthorized") ?? [],
    };
    return html`
      <div data-testid="cs-onboarding-panel-summary">
        <h2>${this.localize.term(this.#stepTitleKey("summary"))}</h2>
        <p>${this.localize.term("contentStudio_onboardingSummaryBody")}</p>
        <p>
          <strong>${this.localize.term("contentStudio_onboardingProgress")}:</strong>
          ${report ? formatReadinessProgress(report.progress) : "—"}
        </p>
        ${this.#summaryGroup("contentStudio_onboardingCompleted", groups.completed)}
        ${this.#summaryGroup("contentStudio_onboardingOptionalRecs", groups.optional)}
        ${this.#summaryGroup("contentStudio_onboardingBlocking", groups.blocking)}
        ${this.#summaryGroup("contentStudio_onboardingUnavailable", groups.unavailable)}
        ${report?.coreComplete || snap.aiReady
          ? html`<section class="summary-group" data-testid="cs-onboarding-first-proposal">
              <h3>${this.localize.term("contentStudio_onboardingFirstProposalTitle")}</h3>
              <p>${this.localize.term("contentStudio_onboardingFirstProposalBody")}</p>
              <div class="links">
                <a
                  data-testid="cs-onboarding-open-ai-workspace"
                  href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS)}
                  >${this.localize.term("contentStudio_onboardingOpenAiWorkspace")}</a
                >
                <a
                  data-testid="cs-onboarding-open-proposals"
                  href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS)}
                  >${this.localize.term("contentStudio_onboardingOpenProposals")}</a
                >
              </div>
            </section>`
          : nothing}
        <h3>${this.localize.term("contentStudio_onboardingNextActions")}</h3>
        <div class="links">
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_AI_WORKSPACE_ALIAS)}>${this.localize.term("contentStudio_navAiWorkspace")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_PROPOSALS_ALIAS)}>${this.localize.term("contentStudio_navProposals")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_CONTENT_EXPLORER_ALIAS)}>${this.localize.term("contentStudio_navContentExplorer")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_HEALTH_ALIAS)}>${this.localize.term("contentStudio_navHealth")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_BUSINESS_ALIAS)}>${this.localize.term("contentStudio_navBusinessBrand")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_KNOWLEDGE_ALIAS)}>${this.localize.term("contentStudio_navKnowledge")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_SETTINGS_ALIAS)}>${this.localize.term("contentStudio_navSettings")}</a>
          <a href=${this.#hrefForAlias(CONTENT_STUDIO_VIEW_OVERVIEW_ALIAS)}>${this.localize.term("contentStudio_navOverview")}</a>
        </div>
        <p class="muted">${this.localize.term("contentStudio_onboardingNoAutoGenerate")}</p>
        ${snap.aiReady
          ? html`<p data-testid="cs-onboarding-ai-capable">${this.localize.term("contentStudio_onboardingAiCapable")}</p>`
          : html`<p class="muted">${this.localize.term("contentStudio_onboardingAiNotCapable")}</p>`}
      </div>
    `;
  }

  #summaryGroup(titleKey: string, checks: StudioReadinessCheck[]) {
    if (checks.length === 0) return nothing;
    return html`
      <section class="summary-group">
        <h3>${this.localize.term(titleKey)}</h3>
        <ul>
          ${checks.map(
            (c) => html`<li>
              ${this.localize.term(c.titleKey)} ${this.#statusBadge(c.status)}
              ${c.hrefPath
                ? html`<a href=${this.#href(c.hrefPath, c.settingsTab ? `tab=${c.settingsTab}` : undefined)}
                    >${this.localize.term("contentStudio_onboardingOpen")}</a
                  >`
                : nothing}
            </li>`,
          )}
        </ul>
      </section>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
      }
      .page {
        padding: var(--uui-size-space-6);
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }
      .header {
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        gap: var(--uui-size-space-4);
      }
      .header h1 {
        margin: 0;
        font-size: var(--uui-font-size-7);
      }
      .header p {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
      }
      .progress {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border: 1px solid var(--uui-color-divider-standalone);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
      }
      .steps {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }
      .step {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        border: 1px solid var(--uui-color-divider-standalone);
        background: var(--uui-color-surface);
        color: var(--uui-color-text);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        cursor: pointer;
      }
      .step.active {
        border-color: var(--uui-color-interactive);
        box-shadow: inset 0 0 0 1px var(--uui-color-interactive);
      }
      .step.skipped {
        opacity: 0.7;
      }
      .step-index {
        font-weight: 700;
      }
      .panel h2 {
        margin-top: 0;
      }
      .field {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        margin: var(--uui-size-space-3) 0;
        max-width: 28rem;
      }
      .field.grow {
        flex: 1;
        max-width: none;
      }
      .field select {
        padding: var(--uui-size-space-2);
      }
      .row {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: end;
      }
      .checks,
      .checklist,
      .summary-group ul {
        list-style: none;
        margin: 0;
        padding: 0;
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
      }
      .badge {
        display: inline-block;
        font-size: var(--uui-font-size-1);
        font-weight: 600;
        padding: 2px 8px;
        border-radius: var(--uui-border-radius);
        border: 1px solid var(--uui-color-divider-standalone);
        text-transform: capitalize;
      }
      .status-ready {
        color: var(--uui-color-positive);
      }
      .status-incomplete,
      .status-optional {
        color: var(--uui-color-warning, var(--uui-color-text));
      }
      .status-blocked,
      .status-unauthorized {
        color: var(--uui-color-danger);
      }
      .status-unavailable,
      .status-loading {
        color: var(--uui-color-text-alt);
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .warn {
        color: var(--uui-color-danger);
      }
      .links {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
      }
      .links a,
      a {
        color: var(--uui-color-interactive);
      }
      .footer {
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
      }
      .footer-actions {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-onboarding": ContentStudioOnboardingElement;
  }
}

export default ContentStudioOnboardingElement;
export { ContentStudioOnboardingElement as element };
