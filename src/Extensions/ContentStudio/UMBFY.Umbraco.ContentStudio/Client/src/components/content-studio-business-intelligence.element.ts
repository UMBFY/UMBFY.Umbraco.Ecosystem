import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import {
  archiveBusinessProfile,
  assignBusinessProfileSite,
  createBusinessProfile,
  deleteCultureOverride,
  deleteKnowledgeSource,
  emptyBrandDocument,
  emptyBusinessDocument,
  fetchBusinessProfile,
  fetchBusinessProfileCapabilities,
  fetchBusinessProfiles,
  fetchCultureOverrides,
  fetchEffectiveBrand,
  fetchEffectiveBusiness,
  fetchKnowledgeSources,
  profileCompleteness,
  registerKnowledgeSource,
  unassignBusinessProfileSite,
  updateBrandDocument,
  updateBusinessProfile,
  updateKnowledgeSource,
  upsertCultureOverride,
  type BrandDocument,
  type BusinessClaimItem,
  type BusinessCultureOverrideView,
  type BusinessDocument,
  type BusinessProfileView,
  type BusinessSiteAssignmentView,
  type KnowledgeSourceView,
  type NamedBusinessItem,
} from "../api/content-studio-business-profiles.api.js";
import {
  entityLabelOrShort,
  resolveDocumentLabels,
  resolveMediaLabels,
  type ContentStudioEntityLabel,
} from "../api/content-studio-entity-labels.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import {
  fetchContentStudioLanguages,
  type ContentStudioLanguage,
} from "../api/content-studio-languages.js";
import { CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL } from "../modals/business-profile-create.modal.token.js";

type TabId = "overview" | "business" | "brand" | "knowledge";

type KnowledgeFormState = {
  sourceKind: string;
  contentKey: string;
  siteRootKey: string;
  culture: string;
  displayLabel: string;
  manualText: string;
};

const EMPTY_KNOWLEDGE_FORM: KnowledgeFormState = {
  sourceKind: "Manual",
  contentKey: "",
  siteRootKey: "",
  culture: "",
  displayLabel: "",
  manualText: "",
};

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_biForbidden",
  failed: "contentStudio_biFailed",
};

const HEX_COLOR = /^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$/;

function cloneJson<T>(value: T): T {
  return JSON.parse(JSON.stringify(value)) as T;
}

function documentSnapshot(doc: BusinessDocument | BrandDocument): string {
  return JSON.stringify(doc);
}

@customElement("umbfy-content-studio-business-intelligence")
export class ContentStudioBusinessIntelligenceElement extends UmbLitElement {
  @state() private _tab: TabId = "overview";
  @state() private _loading = true;
  @state() private _detailLoading = false;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _message?: string;
  @state() private _validationMessage?: string;
  @state() private _conflict = false;
  @state() private _profiles: BusinessProfileView[] = [];
  @state() private _selectedId = "";
  @state() private _profile?: BusinessProfileView;
  @state() private _displayName = "";
  @state() private _displayNameBaseline = "";
  @state() private _businessDraft: BusinessDocument = emptyBusinessDocument();
  @state() private _brandDraft: BrandDocument = emptyBrandDocument();
  @state() private _businessBaseline = documentSnapshot(emptyBusinessDocument());
  @state() private _brandBaseline = documentSnapshot(emptyBrandDocument());
  @state() private _cultures: BusinessCultureOverrideView[] = [];
  @state() private _knowledge: KnowledgeSourceView[] = [];
  @state() private _knowledgeLoadFailed = false;
  /** Fail closed until /capabilities succeeds. */
  @state() private _canManage = false;
  @state() private _canManageBrand = false;
  @state() private _canManageKnowledge = false;
  @state() private _assignSiteKey = "";
  @state() private _languages: ContentStudioLanguage[] = [];
  @state() private _cultureCode = "";
  @state() private _editingCultureId?: string;
  @state() private _editingCultureRevision?: number | null;
  @state() private _cultureInheritCompany = true;
  @state() private _cultureInheritDescription = true;
  @state() private _cultureInheritMission = true;
  @state() private _cultureInheritBrand = true;
  @state() private _cultureInheritTagline = true;
  @state() private _cultureInheritTone = true;
  @state() private _cultureCompanyOverride = "";
  @state() private _cultureDescriptionOverride = "";
  @state() private _cultureMissionOverride = "";
  @state() private _cultureBrandOverride = "";
  @state() private _cultureTaglineOverride = "";
  @state() private _cultureToneOverride = "";
  @state() private _culturePreviewCode = "";
  @state() private _effectiveBusiness?: BusinessDocument;
  @state() private _effectiveBrand?: BrandDocument;
  @state() private _knowledgeForm: KnowledgeFormState = { ...EMPTY_KNOWLEDGE_FORM };
  @state() private _knowledgeFormOpen = false;
  @state() private _editingKnowledgeId?: string;
  @state() private _editingKnowledgeRevision?: number;
  @state() private _busy = false;
  @state() private _mediaPickerAvailable?: boolean;
  @state() private _documentPickerAvailable?: boolean;
  @state() private _documentLabels: Record<string, ContentStudioEntityLabel> = {};
  @state() private _mediaLabels: Record<string, ContentStudioEntityLabel> = {};

  #listAbort?: AbortController;
  #detailAbort?: AbortController;
  #beforeUnload = (e: BeforeUnloadEvent) => {
    if (this.#isDirty()) {
      e.preventDefault();
      e.returnValue = "";
    }
  };

  override connectedCallback(): void {
    super.connectedCallback();
    window.addEventListener("beforeunload", this.#beforeUnload);
    void this.#bootstrap();
  }

  override disconnectedCallback(): void {
    window.removeEventListener("beforeunload", this.#beforeUnload);
    this.#listAbort?.abort();
    this.#detailAbort?.abort();
    super.disconnectedCallback();
  }

  async #bootstrap(): Promise<void> {
    await Promise.all([this.#loadCapabilities(), this.#loadLanguages(), this.#probePickers()]);
    await this.#loadProfiles();
  }

  async #probePickers(): Promise<void> {
    try {
      await import("@umbraco-cms/backoffice/media");
      this._mediaPickerAvailable = true;
    } catch {
      this._mediaPickerAvailable = false;
    }
    try {
      await import("@umbraco-cms/backoffice/document");
      this._documentPickerAvailable = true;
    } catch {
      this._documentPickerAvailable = false;
    }
  }

  async #loadCapabilities(signal?: AbortSignal): Promise<void> {
    try {
      const caps = await fetchBusinessProfileCapabilities(() => this.#authConfig(), signal);
      this._canManage = !!caps.canManageBusinessProfiles;
      this._canManageBrand = !!caps.canManageBrandGuidelines;
      this._canManageKnowledge = !!caps.canManageKnowledgeSources;
    } catch {
      this._canManage = false;
      this._canManageBrand = false;
      this._canManageKnowledge = false;
    }
  }

  async #loadLanguages(signal?: AbortSignal): Promise<void> {
    this._languages = await fetchContentStudioLanguages(() => this.#authConfig(), signal);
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

  get #readonly(): boolean {
    return this._profile?.status === "Archived";
  }

  #isDisplayNameDirty(): boolean {
    return this._displayName.trim() !== this._displayNameBaseline.trim();
  }

  #isBusinessDirty(): boolean {
    return this.#isDisplayNameDirty() || documentSnapshot(this._businessDraft) !== this._businessBaseline;
  }

  #isBrandDirty(): boolean {
    return documentSnapshot(this._brandDraft) !== this._brandBaseline;
  }

  #isDirty(): boolean {
    return this.#isBusinessDirty() || this.#isBrandDirty();
  }

  #syncBusinessBaseline(): void {
    this._displayNameBaseline = this._displayName;
    this._businessBaseline = documentSnapshot(this._businessDraft);
  }

  #syncBrandBaseline(): void {
    this._brandBaseline = documentSnapshot(this._brandDraft);
  }

  #syncDraftBaselines(): void {
    this.#syncBusinessBaseline();
    this.#syncBrandBaseline();
  }

  #applyProfile(
    profile: BusinessProfileView,
    options?: { preserveBusinessDraft?: boolean; preserveBrandDraft?: boolean },
  ): void {
    this._profile = profile;
    if (!options?.preserveBusinessDraft) {
      this._displayName = profile.displayName;
      this._businessDraft = cloneJson(profile.business ?? emptyBusinessDocument());
    }
    if (!options?.preserveBrandDraft) {
      this._brandDraft = cloneJson(profile.brand ?? emptyBrandDocument());
    }
    this.#ensureDocumentShape();
    if (!options?.preserveBusinessDraft) this.#syncBusinessBaseline();
    if (!options?.preserveBrandDraft) this.#syncBrandBaseline();
    // Always refresh revision/status metadata from server even when preserving drafts.
    this._profile = {
      ...profile,
      business: options?.preserveBusinessDraft ? this._businessDraft : profile.business,
      brand: options?.preserveBrandDraft ? this._brandDraft : profile.brand,
      displayName: options?.preserveBusinessDraft ? this._displayName : profile.displayName,
    };
  }

  #resetProfileScopedUi(): void {
    this._cultures = [];
    this._knowledge = [];
    this._knowledgeLoadFailed = false;
    this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM };
    this._knowledgeFormOpen = false;
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._assignSiteKey = "";
    this.#resetCultureForm();
    this._culturePreviewCode = "";
    this._effectiveBusiness = undefined;
    this._effectiveBrand = undefined;
    this._documentLabels = {};
    this._mediaLabels = {};
    this._validationMessage = undefined;
    this._conflict = false;
    this._message = undefined;
  }

  #resetCultureForm(): void {
    this._cultureCode = "";
    this._editingCultureId = undefined;
    this._editingCultureRevision = null;
    this._cultureInheritCompany = true;
    this._cultureInheritDescription = true;
    this._cultureInheritMission = true;
    this._cultureInheritBrand = true;
    this._cultureInheritTagline = true;
    this._cultureInheritTone = true;
    this._cultureCompanyOverride = "";
    this._cultureDescriptionOverride = "";
    this._cultureMissionOverride = "";
    this._cultureBrandOverride = "";
    this._cultureTaglineOverride = "";
    this._cultureToneOverride = "";
  }

  #ensureDocumentShape(): void {
    const b = this._businessDraft;
    b.company ??= { categories: [], contact: {} };
    b.company.categories ??= [];
    b.company.contact ??= {};
    b.offerings ??= { products: [], services: [], expertise: [] };
    b.offerings.products ??= [];
    b.offerings.services ??= [];
    b.offerings.expertise ??= [];
    b.audiences ??= { targetAudiences: [], industriesServed: [] };
    b.audiences.targetAudiences ??= [];
    b.audiences.industriesServed ??= [];
    b.markets ??= { countries: [], regions: [] };
    b.markets.countries ??= [];
    b.markets.regions ??= [];
    b.positioning ??= { differentiators: [], businessObjectives: [], marketingObjectives: [] };
    b.positioning.differentiators ??= [];
    b.positioning.businessObjectives ??= [];
    b.positioning.marketingObjectives ??= [];
    b.claims ??= { verifiedFacts: [], approvedClaims: [], prohibitedClaims: [] };
    b.claims.verifiedFacts ??= [];
    b.claims.approvedClaims ??= [];
    b.claims.prohibitedClaims ??= [];

    const brand = this._brandDraft;
    brand.identity ??= { logoMediaKeys: [] };
    brand.identity.logoMediaKeys ??= [];
    brand.visual ??= { primaryColors: [], secondaryColors: [] };
    brand.visual.primaryColors ??= [];
    brand.visual.secondaryColors ??= [];
    brand.voice ??= { personality: [], preferredTerminology: [], restrictedTerminology: [] };
    brand.voice.personality ??= [];
    brand.voice.preferredTerminology ??= [];
    brand.voice.restrictedTerminology ??= [];
    brand.guidelines ??= { callsToAction: [], audienceWritingGuidelines: [], exampleApprovedContent: [] };
    brand.guidelines.callsToAction ??= [];
    brand.guidelines.audienceWritingGuidelines ??= [];
    brand.guidelines.exampleApprovedContent ??= [];
  }

  async #loadProfiles(selectId?: string): Promise<void> {
    this.#listAbort?.abort();
    this.#detailAbort?.abort();
    const abort = new AbortController();
    this.#listAbort = abort;
    this._loading = true;
    this._error = undefined;
    this._validationMessage = undefined;
    try {
      await this.#loadCapabilities(abort.signal);
      this._profiles = await fetchBusinessProfiles(() => this.#authConfig(), abort.signal);
      const nextId =
        selectId ??
        (this._selectedId && this._profiles.some((p) => p.id === this._selectedId)
          ? this._selectedId
          : this._profiles[0]?.id ?? "");
      this._selectedId = nextId;
      if (nextId) {
        await this.#loadProfileDetail(nextId);
      } else {
        this._profile = undefined;
        this._displayName = "";
        this._displayNameBaseline = "";
        this._businessDraft = emptyBusinessDocument();
        this._brandDraft = emptyBrandDocument();
        this.#syncDraftBaselines();
        this.#resetProfileScopedUi();
      }
    } catch (e) {
      if (abort.signal.aborted) return;
      this._error = requestErrorKind(e);
      this._profile = undefined;
      this._selectedId = "";
      this._profiles = [];
      this._displayName = "";
      this._displayNameBaseline = "";
      this._businessDraft = emptyBusinessDocument();
      this._brandDraft = emptyBrandDocument();
      this.#syncDraftBaselines();
      this.#resetProfileScopedUi();
    } finally {
      if (!abort.signal.aborted) this._loading = false;
    }
  }

  async #loadProfileDetail(id: string): Promise<void> {
    this.#detailAbort?.abort();
    const abort = new AbortController();
    this.#detailAbort = abort;
    this._detailLoading = true;
    this._conflict = false;
    this._validationMessage = undefined;
    this.#resetProfileScopedUi();
    try {
      const profile = await fetchBusinessProfile(id, () => this.#authConfig(), abort.signal);
      if (abort.signal.aborted) return;
      this.#applyProfile(profile);
      const [cultures] = await Promise.all([
        fetchCultureOverrides(id, () => this.#authConfig(), abort.signal),
        this.#loadKnowledge(id, abort.signal),
      ]);
      if (abort.signal.aborted) return;
      this._cultures = cultures;
      const listIdx = this._profiles.findIndex((p) => p.id === id);
      if (listIdx >= 0) {
        const next = [...this._profiles];
        next[listIdx] = profile;
        this._profiles = next;
      }
      await this.#refreshEntityLabels(abort.signal);
    } catch (e) {
      if (abort.signal.aborted) return;
      this._error = requestErrorKind(e);
    } finally {
      if (!abort.signal.aborted) this._detailLoading = false;
    }
  }

  async #loadKnowledge(profileId: string, signal?: AbortSignal): Promise<void> {
    this._knowledgeLoadFailed = false;
    try {
      this._knowledge = await fetchKnowledgeSources(profileId, () => this.#authConfig(), signal);
      if (!signal?.aborted) await this.#refreshEntityLabels(signal);
    } catch (e) {
      if (signal?.aborted) return;
      if (e instanceof ContentStudioRequestError && e.status === 403) {
        this._knowledge = [];
        this._knowledgeLoadFailed = true;
        return;
      }
      this._knowledge = [];
      this._knowledgeLoadFailed = true;
    }
  }

  async #refreshEntityLabels(signal?: AbortSignal): Promise<void> {
    const documentIds = new Set<string>();
    const mediaIds = new Set<string>();
    for (const assignment of this._profile?.assignments ?? []) {
      if (assignment.siteRootKey) documentIds.add(assignment.siteRootKey);
    }
    if (this._assignSiteKey.trim()) documentIds.add(this._assignSiteKey.trim());
    for (const source of this._knowledge) {
      if (source.siteRootKey) documentIds.add(source.siteRootKey);
      if (source.contentKey) documentIds.add(source.contentKey);
    }
    if (this._knowledgeForm.siteRootKey.trim()) documentIds.add(this._knowledgeForm.siteRootKey.trim());
    if (this._knowledgeForm.contentKey.trim()) documentIds.add(this._knowledgeForm.contentKey.trim());
    for (const key of this._brandDraft.identity?.logoMediaKeys ?? []) {
      if (key) mediaIds.add(key);
    }

    const [documents, media] = await Promise.all([
      resolveDocumentLabels([...documentIds], () => this.#authConfig(), signal),
      resolveMediaLabels([...mediaIds], () => this.#authConfig(), signal),
    ]);
    if (signal?.aborted) return;
    this._documentLabels = documents;
    this._mediaLabels = media;
  }

  #labelDocument(id: string): string {
    return entityLabelOrShort(this._documentLabels, id);
  }

  #labelMedia(id: string): string {
    return entityLabelOrShort(this._mediaLabels, id);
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

  async #confirmDiscard(): Promise<boolean> {
    if (!this.#isDirty()) return true;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biUnsaved"),
      this.localize.term("contentStudio_biDiscard"),
      this.localize.term("contentStudio_biDiscard"),
      "warning",
    );
    return ok;
  }

  #handleMutateError(e: unknown, _area: "business" | "brand" | "knowledge"): void {
    this._validationMessage = undefined;
    if (e instanceof ContentStudioRequestError) {
      if (e.status === 403) {
        void this.#loadCapabilities();
        this._message = this.localize.term("contentStudio_biForbidden");
        return;
      }
      if (e.status === 409) {
        // Keep drafts; do not auto-reload. Offer Reload / Keep editing in the banner.
        this._conflict = true;
        this._message = undefined;
        return;
      }
      if (e.status === 400) {
        this._validationMessage = formatContentStudioValidationError(
          e,
          this.localize.term("contentStudio_biFailed"),
        );
        return;
      }
    }
    this._error = requestErrorKind(e);
  }

  async #reloadAfterConflict(): Promise<void> {
    if (!(await this.#confirmDiscard())) return;
    this._conflict = false;
    await this.#loadProfiles(this._selectedId);
  }

  #keepEditingAfterConflict(): void {
    this._conflict = false;
    this._message = this.localize.term("contentStudio_biConflictKeepHint");
  }

  async #onProfileSelect(e: Event): Promise<void> {
    const value = (e.target as HTMLSelectElement).value;
    if (!value || value === this._selectedId) return;
    if (!(await this.#confirmDiscard())) {
      (e.target as HTMLSelectElement).value = this._selectedId;
      this.requestUpdate();
      return;
    }
    this._selectedId = value;
    await this.#loadProfileDetail(value);
  }

  async #createProfile(): Promise<void> {
    if (!this._canManage || this._busy) return;
    if (!(await this.#confirmDiscard())) return;
    let displayName = "";
    try {
      const value = await umbOpenModal(this, CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL, { data: {} });
      displayName = value?.displayName?.trim() ?? "";
    } catch {
      return;
    }
    if (!displayName) return;

    this._busy = true;
    this._message = undefined;
    this._validationMessage = undefined;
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
      this._message = this.localize.term("contentStudio_biSaved");
      await this.#loadProfiles(created.id);
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  async #activateProfile(): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    if (this.#isDirty()) {
      this._message = this.localize.term("contentStudio_biUnsaved");
      return;
    }
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biActivate"),
      this.localize.term("contentStudio_biStatus"),
      this.localize.term("contentStudio_biActivate"),
      "warning",
    );
    if (!ok) return;
    this._busy = true;
    try {
      const updated = await updateBusinessProfile(
        this._profile.id,
        {
          displayName: this._profile.displayName,
          status: "Active",
          business: this._businessDraft,
          expectedRevision: this._profile.revision,
        },
        () => this.#authConfig(),
      );
      this.#applyProfile(updated);
      this._message = this.localize.term("contentStudio_biSaved");
      await this.#loadProfiles(updated.id);
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  async #archiveProfile(): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biArchive"),
      this.localize.term("contentStudio_biReplaceConfirm"),
      this.localize.term("contentStudio_biArchive"),
    );
    if (!ok) return;
    this._busy = true;
    try {
      const updated = await archiveBusinessProfile(this._profile.id, this._profile.revision, () => this.#authConfig());
      this.#applyProfile(updated);
      this._message = this.localize.term("contentStudio_biSaved");
      await this.#loadProfiles(updated.id);
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  async #saveBusiness(): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    if (!this.#isBusinessDirty()) return;
    this._busy = true;
    this._message = undefined;
    this._validationMessage = undefined;
    this._conflict = false;
    const preserveBrand = this.#isBrandDirty();
    try {
      const updated = await updateBusinessProfile(
        this._profile.id,
        {
          displayName: this._displayName.trim() || this._profile.displayName,
          status: this._profile.status,
          business: this._businessDraft,
          expectedRevision: this._profile.revision,
        },
        () => this.#authConfig(),
      );
      this.#applyProfile(updated, { preserveBrandDraft: preserveBrand });
      this._message = this.localize.term("contentStudio_biSaved");
      const listIdx = this._profiles.findIndex((p) => p.id === updated.id);
      if (listIdx >= 0) {
        const next = [...this._profiles];
        next[listIdx] = { ...updated, brand: preserveBrand ? this._brandDraft : updated.brand };
        this._profiles = next;
      }
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  async #saveBrand(): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManageBrand || this._busy) return;
    if (!this.#isBrandDirty()) return;
    this._busy = true;
    this._message = undefined;
    this._validationMessage = undefined;
    this._conflict = false;
    const preserveBusiness = this.#isBusinessDirty();
    try {
      const updated = await updateBrandDocument(
        this._profile.id,
        { brand: this._brandDraft, expectedRevision: this._profile.revision },
        () => this.#authConfig(),
      );
      this.#applyProfile(updated, { preserveBusinessDraft: preserveBusiness });
      this._message = this.localize.term("contentStudio_biSaved");
      const listIdx = this._profiles.findIndex((p) => p.id === updated.id);
      if (listIdx >= 0) {
        const next = [...this._profiles];
        next[listIdx] = {
          ...updated,
          business: preserveBusiness ? this._businessDraft : updated.business,
          displayName: preserveBusiness ? this._displayName : updated.displayName,
        };
        this._profiles = next;
      }
      await this.#refreshEntityLabels();
    } catch (e) {
      this.#handleMutateError(e, "brand");
    } finally {
      this._busy = false;
    }
  }

  #findSiteAssignment(siteRootKey: string): BusinessSiteAssignmentView | undefined {
    for (const profile of this._profiles) {
      const hit = profile.assignments?.find((a) => a.siteRootKey === siteRootKey);
      if (hit) return hit;
    }
    return undefined;
  }

  async #assignSite(): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    const siteRootKey = this._assignSiteKey.trim();
    if (!siteRootKey) return;

    const existing = this.#findSiteAssignment(siteRootKey);
    if (existing && existing.profileId !== this._profile.id) {
      const ok = await this.#confirm(
        this.localize.term("contentStudio_biAssign"),
        this.localize.term("contentStudio_biReplaceConfirm"),
        this.localize.term("contentStudio_biAssign"),
        "warning",
      );
      if (!ok) return;
    } else if (existing && existing.profileId === this._profile.id) {
      this._message = this.localize.term("contentStudio_biConfigured");
      return;
    }

    this._busy = true;
    try {
      await assignBusinessProfileSite(
        this._profile.id,
        {
          siteRootKey,
          expectedExistingAssignmentRevision: existing?.revision ?? null,
        },
        () => this.#authConfig(),
      );
      this._assignSiteKey = "";
      this._message = this.localize.term("contentStudio_biSaved");
      await this.#loadProfiles(this._profile.id);
    } catch (e) {
      if (e instanceof ContentStudioRequestError && e.status === 400 && existing) {
        this._message = this.localize.term("contentStudio_biReplaceConfirm");
      } else {
        this.#handleMutateError(e, "business");
      }
    } finally {
      this._busy = false;
    }
  }

  async #unassignSite(assignment: BusinessSiteAssignmentView): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biUnassign"),
      this.localize.term("contentStudio_biAssignments"),
      this.localize.term("contentStudio_biUnassign"),
      "warning",
    );
    if (!ok) return;
    this._busy = true;
    try {
      await unassignBusinessProfileSite(assignment.id, assignment.revision, () => this.#authConfig());
      this._message = this.localize.term("contentStudio_biSaved");
      await this.#loadProfiles(this._profile.id);
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  #startCultureEdit(override?: BusinessCultureOverrideView): void {
    if (override) {
      this._editingCultureId = override.id;
      this._editingCultureRevision = override.revision;
      this._cultureCode = override.culture;
      const companyName = override.business?.company?.companyName?.trim() ?? "";
      const description = override.business?.company?.description?.trim() ?? "";
      const mission = override.business?.company?.mission?.trim() ?? "";
      const brandName = override.brand?.identity?.brandName?.trim() ?? "";
      const tagline = override.brand?.identity?.tagline?.trim() ?? "";
      const tone = override.brand?.voice?.toneOfVoice?.trim() ?? "";
      this._cultureInheritCompany = !companyName;
      this._cultureInheritDescription = !description;
      this._cultureInheritMission = !mission;
      this._cultureInheritBrand = !brandName;
      this._cultureInheritTagline = !tagline;
      this._cultureInheritTone = !tone;
      this._cultureCompanyOverride = companyName;
      this._cultureDescriptionOverride = description;
      this._cultureMissionOverride = mission;
      this._cultureBrandOverride = brandName;
      this._cultureTaglineOverride = tagline;
      this._cultureToneOverride = tone;
      this._culturePreviewCode = override.culture;
    } else {
      this.#resetCultureForm();
    }
  }

  #restoreCultureInheritance(): void {
    this._cultureInheritCompany = true;
    this._cultureInheritDescription = true;
    this._cultureInheritMission = true;
    this._cultureInheritBrand = true;
    this._cultureInheritTagline = true;
    this._cultureInheritTone = true;
    this._cultureCompanyOverride = "";
    this._cultureDescriptionOverride = "";
    this._cultureMissionOverride = "";
    this._cultureBrandOverride = "";
    this._cultureTaglineOverride = "";
    this._cultureToneOverride = "";
  }

  #buildCultureBusinessOverlay(existing?: BusinessCultureOverrideView): BusinessDocument | null {
    const business: BusinessDocument = existing?.business
      ? (JSON.parse(JSON.stringify(existing.business)) as BusinessDocument)
      : { company: { categories: [], contact: {} } };
    business.company ??= { categories: [], contact: {} };

    if (this._cultureInheritCompany) delete business.company.companyName;
    else business.company.companyName = this._cultureCompanyOverride.trim() || null;

    if (this._cultureInheritDescription) delete business.company.description;
    else business.company.description = this._cultureDescriptionOverride.trim() || null;

    if (this._cultureInheritMission) delete business.company.mission;
    else business.company.mission = this._cultureMissionOverride.trim() || null;

    const company = business.company;
    const hasCompanyOverride = Boolean(
      company.companyName?.trim() ||
        company.description?.trim() ||
        company.mission?.trim() ||
        company.legalName?.trim() ||
        company.industry?.trim() ||
        company.vision?.trim() ||
        (company.categories?.length ?? 0) > 0 ||
        company.contact?.email?.trim() ||
        company.contact?.phone?.trim() ||
        company.contact?.websiteUrl?.trim() ||
        company.contact?.address?.trim(),
    );
    const hasOtherBusiness =
      (business.offerings?.products?.length ?? 0) > 0 ||
      (business.offerings?.services?.length ?? 0) > 0 ||
      (business.offerings?.expertise?.length ?? 0) > 0 ||
      (business.audiences?.targetAudiences?.length ?? 0) > 0 ||
      (business.audiences?.industriesServed?.length ?? 0) > 0 ||
      (business.markets?.countries?.length ?? 0) > 0 ||
      (business.markets?.regions?.length ?? 0) > 0 ||
      (business.positioning?.differentiators?.length ?? 0) > 0 ||
      (business.positioning?.businessObjectives?.length ?? 0) > 0 ||
      (business.positioning?.marketingObjectives?.length ?? 0) > 0 ||
      (business.claims?.verifiedFacts?.length ?? 0) > 0 ||
      (business.claims?.approvedClaims?.length ?? 0) > 0 ||
      (business.claims?.prohibitedClaims?.length ?? 0) > 0;

    return hasCompanyOverride || hasOtherBusiness ? business : null;
  }

  #buildCultureBrandOverlay(existing?: BusinessCultureOverrideView): BrandDocument | null {
    const brand: BrandDocument = existing?.brand
      ? (JSON.parse(JSON.stringify(existing.brand)) as BrandDocument)
      : { identity: { logoMediaKeys: [] }, visual: {}, voice: {}, guidelines: {} };
    brand.identity ??= { logoMediaKeys: [] };
    brand.voice ??= {};

    if (this._cultureInheritBrand) delete brand.identity.brandName;
    else brand.identity.brandName = this._cultureBrandOverride.trim() || null;

    if (this._cultureInheritTagline) delete brand.identity.tagline;
    else brand.identity.tagline = this._cultureTaglineOverride.trim() || null;

    if (this._cultureInheritTone) delete brand.voice.toneOfVoice;
    else brand.voice.toneOfVoice = this._cultureToneOverride.trim() || null;

    const hasIdentity =
      Boolean(brand.identity.brandName?.trim() || brand.identity.tagline?.trim()) ||
      (brand.identity.logoMediaKeys?.length ?? 0) > 0;
    const hasVoice =
      Boolean(brand.voice.toneOfVoice?.trim() || brand.voice.writingStyle?.trim()) ||
      (brand.voice.personality?.length ?? 0) > 0 ||
      (brand.voice.preferredTerminology?.length ?? 0) > 0 ||
      (brand.voice.restrictedTerminology?.length ?? 0) > 0;
    const hasVisual =
      (brand.visual?.primaryColors?.length ?? 0) > 0 ||
      (brand.visual?.secondaryColors?.length ?? 0) > 0 ||
      Boolean(brand.visual?.typographyGuidelines?.trim());
    const hasGuidelines =
      Boolean(brand.guidelines?.contentLengthPreferences?.trim() || brand.guidelines?.seoGuidelines?.trim()) ||
      (brand.guidelines?.callsToAction?.length ?? 0) > 0 ||
      (brand.guidelines?.audienceWritingGuidelines?.length ?? 0) > 0 ||
      (brand.guidelines?.exampleApprovedContent?.length ?? 0) > 0;

    return hasIdentity || hasVoice || hasVisual || hasGuidelines ? brand : null;
  }

  async #upsertCulture(): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    const culture = this._cultureCode.trim();
    if (!culture) return;
    const existing =
      this._cultures.find((c) => c.id === this._editingCultureId) ??
      this._cultures.find((c) => c.culture === culture);

    const business = this.#buildCultureBusinessOverlay(existing);
    const brand = this.#buildCultureBrandOverlay(existing);

    this._busy = true;
    this._validationMessage = undefined;
    try {
      await upsertCultureOverride(
        this._profile.id,
        {
          culture,
          business,
          brand,
          expectedRevision: existing?.revision ?? this._editingCultureRevision ?? null,
        },
        () => this.#authConfig(),
      );
      this.#resetCultureForm();
      this._message = this.localize.term("contentStudio_biSaved");
      this._cultures = await fetchCultureOverrides(this._profile.id, () => this.#authConfig());
      this._culturePreviewCode = culture;
      await this.#loadEffectivePreview();
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  async #deleteCulture(override: BusinessCultureOverrideView): Promise<void> {
    if (!this._profile || this.#readonly || !this._canManage || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biRestoreInheritance"),
      this.localize.term("contentStudio_biDiscard"),
      this.localize.term("contentStudio_biRestoreInheritance"),
    );
    if (!ok) return;
    this._busy = true;
    try {
      await deleteCultureOverride(override.id, override.revision, () => this.#authConfig());
      if (this._editingCultureId === override.id) this.#resetCultureForm();
      this._cultures = await fetchCultureOverrides(this._profile.id, () => this.#authConfig());
      this._message = this.localize.term("contentStudio_biSaved");
    } catch (e) {
      this.#handleMutateError(e, "business");
    } finally {
      this._busy = false;
    }
  }

  async #loadEffectivePreview(): Promise<void> {
    if (!this._profile) return;
    const culture = this._culturePreviewCode.trim() || this._cultureCode.trim() || undefined;
    try {
      const [business, brand] = await Promise.all([
        fetchEffectiveBusiness(this._profile.id, culture, () => this.#authConfig()),
        fetchEffectiveBrand(this._profile.id, culture, () => this.#authConfig()),
      ]);
      this._effectiveBusiness = business;
      this._effectiveBrand = brand;
    } catch {
      this._effectiveBusiness = undefined;
      this._effectiveBrand = undefined;
    }
  }

  async #pickMedia(): Promise<string | undefined> {
    if (this._mediaPickerAvailable === false) return undefined;
    try {
      const { UMB_MEDIA_PICKER_MODAL } = await import("@umbraco-cms/backoffice/media");
      const value = await umbOpenModal(this, UMB_MEDIA_PICKER_MODAL, {
        data: {
          multiple: false,
        },
      });
      return (value as { selection?: string[] } | undefined)?.selection?.[0];
    } catch {
      return undefined;
    }
  }

  async #pickDocumentKey(): Promise<string | undefined> {
    if (this._documentPickerAvailable === false) return undefined;
    try {
      const { UMB_DOCUMENT_PICKER_MODAL } = await import("@umbraco-cms/backoffice/document");
      const value = await umbOpenModal(this, UMB_DOCUMENT_PICKER_MODAL, {
        data: {
          multiple: false,
        },
      });
      return (value as { selection?: string[] } | undefined)?.selection?.[0];
    } catch {
      return undefined;
    }
  }

  async #addLogoKey(): Promise<void> {
    if (this.#readonly) return;
    const picked = await this.#pickMedia();
    if (!picked) return;
    this.#ensureDocumentShape();
    if (!this._brandDraft.identity!.logoMediaKeys!.includes(picked)) {
      this._brandDraft.identity!.logoMediaKeys = [...this._brandDraft.identity!.logoMediaKeys!, picked];
      this.requestUpdate();
      void this.#refreshEntityLabels();
    }
  }

  #removeLogoKey(key: string): void {
    if (this.#readonly) return;
    this._brandDraft.identity!.logoMediaKeys = this._brandDraft.identity!.logoMediaKeys!.filter((k) => k !== key);
  }

  #startKnowledgeRegister(kind: "Manual" | "ContentNode"): void {
    this._editingKnowledgeId = undefined;
    this._editingKnowledgeRevision = undefined;
    this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM, sourceKind: kind };
    this._knowledgeFormOpen = true;
  }

  #startKnowledgeEdit(source: KnowledgeSourceView): void {
    this._editingKnowledgeId = source.id;
    this._editingKnowledgeRevision = source.revision;
    this._knowledgeForm = {
      sourceKind: source.sourceKind,
      contentKey: source.contentKey ?? "",
      siteRootKey: source.siteRootKey,
      culture: source.culture,
      displayLabel: source.displayLabel ?? "",
      manualText: source.manualText ?? "",
    };
    this._knowledgeFormOpen = true;
  }

  async #saveKnowledge(): Promise<void> {
    if (!this._profile || !this._canManageKnowledge || this._busy) return;
    const form = this._knowledgeForm;
    const payload = {
      sourceKind: form.sourceKind,
      contentKey: form.sourceKind === "ContentNode" ? form.contentKey.trim() || null : null,
      siteRootKey: form.siteRootKey.trim(),
      culture: form.culture.trim() || null,
      displayLabel: form.displayLabel.trim() || null,
      manualText: form.sourceKind === "Manual" ? form.manualText : null,
      expectedRevision: this._editingKnowledgeRevision ?? null,
    };
    if (!payload.siteRootKey) return;

    this._busy = true;
    try {
      if (this._editingKnowledgeId) {
        await updateKnowledgeSource(this._editingKnowledgeId, payload, () => this.#authConfig());
      } else {
        await registerKnowledgeSource(this._profile.id, payload, () => this.#authConfig());
      }
      this._knowledgeForm = { ...EMPTY_KNOWLEDGE_FORM };
      this._editingKnowledgeId = undefined;
      this._knowledgeFormOpen = false;
      this._message = this.localize.term("contentStudio_biSaved");
      await this.#loadKnowledge(this._profile.id);
    } catch (e) {
      this.#handleMutateError(e, "knowledge");
    } finally {
      this._busy = false;
    }
  }

  async #deleteKnowledge(source: KnowledgeSourceView): Promise<void> {
    if (!this._canManageKnowledge || this._busy) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biKnowledgeEmpty"),
      this.localize.term("contentStudio_biDiscard"),
      this.localize.term("contentStudio_biOverride"),
    );
    if (!ok) return;
    this._busy = true;
    try {
      await deleteKnowledgeSource(source.id, source.revision, () => this.#authConfig());
      if (this._profile) await this.#loadKnowledge(this._profile.id);
    } catch (e) {
      this.#handleMutateError(e, "knowledge");
    } finally {
      this._busy = false;
    }
  }

  async #registerContentNode(): Promise<void> {
    const key = await this.#pickDocumentKey();
    if (key) {
      this._knowledgeForm = { ...this._knowledgeForm, contentKey: key, sourceKind: "ContentNode" };
      void this.#refreshEntityLabels();
    }
  }

  async #pickKnowledgeSiteRoot(): Promise<void> {
    const key = await this.#pickDocumentKey();
    if (key) {
      this._knowledgeForm = { ...this._knowledgeForm, siteRootKey: key };
      void this.#refreshEntityLabels();
    }
  }

  async #pickAssignSite(): Promise<void> {
    const key = await this.#pickDocumentKey();
    if (key) {
      this._assignSiteKey = key;
      void this.#refreshEntityLabels();
    }
  }

  #selectTab(tab: TabId): void {
    if (this._tab === tab) return;
    this._tab = tab;
    if (tab === "knowledge" && this._profile) void this.#loadKnowledge(this._profile.id);
  }

  #businessChanged(patch: (doc: BusinessDocument) => void): void {
    if (this.#readonly) return;
    patch(this._businessDraft);
    this.#ensureDocumentShape();
    this.requestUpdate();
  }

  #brandChanged(patch: (doc: BrandDocument) => void): void {
    if (this.#readonly) return;
    patch(this._brandDraft);
    this.#ensureDocumentShape();
    this.requestUpdate();
  }

  override render() {
    return html`
      <header class="header">
        <h1>${this.localize.term("contentStudio_biTitle")}</h1>
        <p class="tagline">${this.localize.term("contentStudio_biTagline")}</p>
      </header>

      ${this.#renderToolbar()}

      <uui-tab-group class="tabs" aria-label=${this.localize.term("contentStudio_biDashboardLabel")}>
        ${this.#tabButton("overview", "contentStudio_biTabOverview")}
        ${this.#tabButton("business", "contentStudio_biTabBusiness")}
        ${this.#tabButton("brand", "contentStudio_biTabBrand")}
        ${this.#tabButton("knowledge", "contentStudio_biTabKnowledge")}
      </uui-tab-group>

      ${this.#renderStatusBanner()} ${this.#renderBody()}
    `;
  }

  #tabButton(id: TabId, labelKey: string) {
    const selected = this._tab === id;
    return html`<uui-tab
      label=${this.localize.term(labelKey)}
      ?active=${selected}
      @click=${() => this.#selectTab(id)}
      >${this.localize.term(labelKey)}</uui-tab
    >`;
  }

  #renderToolbar() {
    const options = this._profiles.map((p) => ({
      name: `${p.displayName} (${p.status})`,
      value: p.id,
      selected: p.id === this._selectedId,
    }));
    return html`
      <uui-box class="toolbar">
        <div class="row">
          <uui-form-layout-item class="grow">
            <uui-label slot="label" for="bi-profile">${this.localize.term("contentStudio_biSelectProfile")}</uui-label>
            <uui-select
              id="bi-profile"
              label=${this.localize.term("contentStudio_biSelectProfile")}
              .options=${options}
              @change=${(e: Event) => void this.#onProfileSelect(e)}
            ></uui-select>
          </uui-form-layout-item>
          ${this._canManage
            ? html`<div class="actions">
                <uui-button look="primary" .disabled=${this._busy} @click=${() => void this.#createProfile()}
                  >${this.localize.term("contentStudio_biCreate")}</uui-button
                >
                ${this._profile?.status === "Draft"
                  ? html`<uui-button look="secondary" .disabled=${this._busy || this.#readonly} @click=${() => void this.#activateProfile()}
                      >${this.localize.term("contentStudio_biActivate")}</uui-button
                    >`
                  : nothing}
                ${this._profile && this._profile.status !== "Archived"
                  ? html`<uui-button
                      look="secondary"
                      color="danger"
                      .disabled=${this._busy}
                      @click=${() => void this.#archiveProfile()}
                      >${this.localize.term("contentStudio_biArchive")}</uui-button
                    >`
                  : nothing}
              </div>`
            : nothing}
        </div>
        ${this.#readonly
          ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biArchivedReadonly")}</p>`
          : nothing}
        ${this.#isDirty() ? html`<p class="warn" role="status">${this.localize.term("contentStudio_biUnsaved")}</p>` : nothing}
      </uui-box>
    `;
  }

  #renderStatusBanner() {
    if (this._validationMessage) {
      return html`<p class="error validation" role="alert">${this._validationMessage}</p>`;
    }
    if (this._conflict) {
      return html`<div class="conflict" role="alert">
        <p class="error">${this.localize.term("contentStudio_biConflict")}</p>
        <p class="meta">${this.localize.term("contentStudio_biConflictKeepHint")}</p>
        <div class="actions">
          <uui-button look="primary" @click=${() => void this.#reloadAfterConflict()}
            >${this.localize.term("contentStudio_biReloadServer")}</uui-button
          >
          <uui-button look="secondary" @click=${() => this.#keepEditingAfterConflict()}
            >${this.localize.term("contentStudio_biKeepEditing")}</uui-button
          >
        </div>
      </div>`;
    }
    if (this._message) {
      return html`<p class="ok" role="status">${this._message}</p>`;
    }
    return nothing;
  }

  #renderBody() {
    if (this._loading) {
      return html`<div class="status" role="status">
        <uui-loader-circle aria-hidden="true"></uui-loader-circle>
        <span>${this.localize.term("contentStudio_biLoading")}</span>
      </div>`;
    }
    if (this._error && !this._profile) {
      return html`<div class="status" role="alert">
        <span>${this.localize.term(ERROR_TERMS[this._error])}</span>
        <uui-button look="secondary" @click=${() => void this.#loadProfiles()}
          >${this.localize.term("contentStudio_biRetry")}</uui-button
        >
      </div>`;
    }
    if (!this._profiles.length) {
      return html`<uui-box>
        <div class="empty" role="status">
          <p>${this.localize.term("contentStudio_biEmpty")}</p>
          <p class="meta">${this.localize.term("contentStudio_biOnboarding")}</p>
          ${this._canManage
            ? html`<uui-button look="primary" @click=${() => void this.#createProfile()}
                >${this.localize.term("contentStudio_biCreate")}</uui-button
              >`
            : nothing}
        </div>
      </uui-box>`;
    }
    if (this._detailLoading && !this._profile) {
      return html`<div class="status" role="status">${this.localize.term("contentStudio_biLoading")}</div>`;
    }

    switch (this._tab) {
      case "overview":
        return this.#renderOverview();
      case "business":
        return this.#renderBusiness();
      case "brand":
        return this.#renderBrand();
      default:
        return this.#renderKnowledge();
    }
  }

  #renderOverview() {
    const profile = this._profile;
    if (!profile) return nothing;
    const completeness = profileCompleteness(profile);
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biTabOverview")}>
        <p class="meta">
          ${this.localize.term("contentStudio_biStatus")}: <strong>${profile.status}</strong> · rev ${profile.revision}
        </p>

        <section>
          <h3>${this.localize.term("contentStudio_biCompleteness")}</h3>
          <div class="two-col">
            <div>
              <h4>${this.localize.term("contentStudio_biConfigured")}</h4>
              ${completeness.filled.length
                ? html`<ul>
                    ${completeness.filled.map((item) => html`<li>${item}</li>`)}
                  </ul>`
                : html`<p class="meta">${this.localize.term("contentStudio_biNoneConfigured")}</p>`}
            </div>
            <div>
              <h4>${this.localize.term("contentStudio_biMissing")}</h4>
              ${completeness.missing.length
                ? html`<ul>
                    ${completeness.missing.map((item) => html`<li>${item}</li>`)}
                  </ul>`
                : html`<p class="ok">${this.localize.term("contentStudio_biAllConfigured")}</p>`}
            </div>
          </div>
        </section>

        <section>
          <h3>${this.localize.term("contentStudio_biAssignments")}</h3>
          <p class="meta">${this.localize.term("contentStudio_biSharedHint")}</p>
          ${profile.assignments.length
            ? html`<ul class="list">
                ${profile.assignments.map(
                  (a) => html`<li class="row">
                    <span
                      ><strong>${this.#labelDocument(a.siteRootKey)}</strong>
                      <span class="meta"> · <code>${a.siteRootKey}</code></span></span
                    >
                    ${this._canManage && !this.#readonly
                      ? html`<uui-button look="secondary" .disabled=${this._busy} @click=${() => void this.#unassignSite(a)}
                          >${this.localize.term("contentStudio_biUnassign")}</uui-button
                        >`
                      : nothing}
                  </li>`,
                )}
              </ul>`
            : html`<p class="meta">${this.localize.term("contentStudio_biEmpty")}</p>`}

          ${this._canManage && !this.#readonly
            ? html`<div class="row assign">
                <uui-form-layout-item class="grow">
                  <uui-label slot="label" for="bi-site">${this.localize.term("contentStudio_biAssignments")}</uui-label>
                  <div class="row">
                    ${this._documentPickerAvailable
                      ? html`<uui-button look="secondary" @click=${() => void this.#pickAssignSite()}
                          >${this.localize.term("contentStudio_biPickWebsite")}</uui-button
                        >`
                      : html`<uui-input
                          id="bi-site"
                          class="grow"
                          label=${this.localize.term("contentStudio_biSiteRootKey")}
                          .value=${this._assignSiteKey}
                          @input=${(e: Event) => {
                            this._assignSiteKey = (e.target as HTMLInputElement).value;
                          }}
                        ></uui-input>`}
                  </div>
                  ${this._assignSiteKey
                    ? html`<span class="meta"
                        >${this.localize.term("contentStudio_biSelectedEntity")}:
                        ${this.#labelDocument(this._assignSiteKey)}</span
                      >`
                    : nothing}
                </uui-form-layout-item>
                <uui-button look="primary" .disabled=${this._busy || !this._assignSiteKey} @click=${() => void this.#assignSite()}
                  >${this.localize.term("contentStudio_biAssign")}</uui-button
                >
              </div>`
            : nothing}
        </section>

        <section>
          <h3>${this.localize.term("contentStudio_biTabKnowledge")}</h3>
          <p class="meta">${this.localize.term("contentStudio_biNotAnalysed")}</p>
          <p>
            ${this._knowledgeLoadFailed && !this._knowledge.length
              ? this.localize.term("contentStudio_biForbidden")
              : String(this._knowledge.length)}
          </p>
        </section>

        <section>
          <h3>${this.localize.term("contentStudio_biCultures")}</h3>
          <p>${this._cultures.length}</p>
        </section>

        <section class="quick">
          <h3>${this.localize.term("contentStudio_biDashboardLabel")}</h3>
          <div class="actions">
            <uui-button look="secondary" @click=${() => this.#selectTab("business")}
              >${this.localize.term("contentStudio_biTabBusiness")}</uui-button
            >
            <uui-button look="secondary" @click=${() => this.#selectTab("brand")}
              >${this.localize.term("contentStudio_biTabBrand")}</uui-button
            >
            <uui-button look="secondary" @click=${() => this.#selectTab("knowledge")}
              >${this.localize.term("contentStudio_biTabKnowledge")}</uui-button
            >
          </div>
        </section>
      </uui-box>
    `;
  }

  #renderBusiness() {
    const company = this._businessDraft.company!;
    const offerings = this._businessDraft.offerings!;
    const audiences = this._businessDraft.audiences!;
    const markets = this._businessDraft.markets!;
    const positioning = this._businessDraft.positioning!;
    const claims = this._businessDraft.claims!;
    const ro = this.#readonly;

    return html`
      <uui-box headline=${this.localize.term("contentStudio_biTabBusiness")}>
        ${this._canManage && !ro
          ? html`<div class="actions end">
              <uui-button look="primary" .disabled=${this._busy || !this.#isBusinessDirty()} @click=${() => void this.#saveBusiness()}
                >${this.localize.term("contentStudio_biSaveBusiness")}</uui-button
              >
            </div>`
          : nothing}

        <uui-form-layout-item>
          <uui-label slot="label" for="bi-display">${this.localize.term("contentStudio_biFieldDisplayName")}</uui-label>
          <uui-input
            id="bi-display"
            label=${this.localize.term("contentStudio_biFieldDisplayName")}
            .value=${this._displayName}
            ?readonly=${ro || !this._canManage}
            @input=${(e: Event) => {
              this._displayName = (e.target as HTMLInputElement).value;
              this.requestUpdate();
            }}
          ></uui-input>
        </uui-form-layout-item>

        <h3>${this.localize.term("contentStudio_biFieldCompany")}</h3>
        ${this.#textField("bi-co-name", "contentStudio_biFieldCompanyName", company.companyName ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.companyName = v;
          }),
        )}
        ${this.#textField("bi-co-legal", "contentStudio_biFieldLegalName", company.legalName ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.legalName = v;
          }),
        )}
        ${this.#textField("bi-co-industry", "contentStudio_biFieldIndustry", company.industry ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.industry = v;
          }),
        )}
        ${this.#textareaField("bi-co-desc", "contentStudio_biFieldDescription", company.description ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.description = v;
          }),
        )}
        ${this.#textField("bi-co-mission", "contentStudio_biFieldMission", company.mission ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.mission = v;
          }),
        )}
        ${this.#textField("bi-co-vision", "contentStudio_biFieldVision", company.vision ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.vision = v;
          }),
        )}

        <h4>${this.localize.term("contentStudio_biFieldContact")}</h4>
        ${this.#textField("bi-co-email", "contentStudio_biFieldEmail", company.contact?.email ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.contact!.email = v;
          }),
        )}
        ${this.#textField("bi-co-phone", "contentStudio_biFieldPhone", company.contact?.phone ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.contact!.phone = v;
          }),
        )}
        ${this.#textField("bi-co-web", "contentStudio_biFieldWebsite", company.contact?.websiteUrl ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.contact!.websiteUrl = v;
          }),
        )}
        ${this.#textField("bi-co-address", "contentStudio_biFieldAddress", company.contact?.address ?? "", (v) =>
          this.#businessChanged((d) => {
            d.company!.contact!.address = v;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldProducts")}</h3>
        ${this.#namedItems(offerings.products ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.offerings!.products = items;
          }),
        )}
        <h3>${this.localize.term("contentStudio_biFieldServices")}</h3>
        ${this.#namedItems(offerings.services ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.offerings!.services = items;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldExpertise")}</h3>
        ${this.#stringList(offerings.expertise ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.offerings!.expertise = items;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldAudiences")}</h3>
        ${this.#namedItems(audiences.targetAudiences ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.audiences!.targetAudiences = items;
          }),
        )}
        ${this.#stringList(audiences.industriesServed ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.audiences!.industriesServed = items;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldMarkets")}</h3>
        ${this.#stringList(markets.countries ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.markets!.countries = items;
          }),
        )}
        ${this.#stringList(markets.regions ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.markets!.regions = items;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldObjectives")}</h3>
        ${this.#stringList(positioning.businessObjectives ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.positioning!.businessObjectives = items;
          }),
        )}
        ${this.#stringList(positioning.marketingObjectives ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.positioning!.marketingObjectives = items;
          }),
        )}
        ${this.#stringList(positioning.differentiators ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.positioning!.differentiators = items;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldClaims")}</h3>
        ${this.#claimList(
          this.localize.term("contentStudio_biFieldVerified"),
          claims.verifiedFacts ?? [],
          ro,
          (items) =>
            this.#businessChanged((d) => {
              d.claims!.verifiedFacts = items;
            }),
        )}
        ${this.#claimList(this.localize.term("contentStudio_biFieldApproved"), claims.approvedClaims ?? [], ro, (items) =>
          this.#businessChanged((d) => {
            d.claims!.approvedClaims = items;
          }),
        )}
        ${this.#claimList(
          this.localize.term("contentStudio_biFieldProhibited"),
          claims.prohibitedClaims ?? [],
          ro,
          (items) =>
            this.#businessChanged((d) => {
              d.claims!.prohibitedClaims = items;
            }),
        )}

        ${this.#renderCultureSection()}
      </uui-box>
    `;
  }

  #renderCultureFieldToggle(options: {
    inherit: boolean;
    label: string;
    value: string;
    multiline?: boolean;
    onInherit: (checked: boolean) => void;
    onInput: (value: string) => void;
  }) {
    return html`
      <label class="check">
        <uui-checkbox
          .checked=${options.inherit}
          @change=${(e: Event) => options.onInherit((e.target as HTMLInputElement).checked)}
          >${this.localize.term("contentStudio_biInherited")} — ${options.label}</uui-checkbox
        >
      </label>
      ${options.inherit
        ? nothing
        : html`<uui-form-layout-item>
            <uui-label slot="label">${options.label}</uui-label>
            ${options.multiline
              ? html`<uui-textarea
                  label=${options.label}
                  .value=${options.value}
                  @input=${(e: Event) => options.onInput((e.target as HTMLTextAreaElement).value)}
                ></uui-textarea>`
              : html`<uui-input
                  label=${options.label}
                  .value=${options.value}
                  @input=${(e: Event) => options.onInput((e.target as HTMLInputElement).value)}
                ></uui-input>`}
          </uui-form-layout-item>`}
    `;
  }

  #renderCultureSection() {
    const ro = this.#readonly;
    const languageOptions = this._languages.length
      ? this._languages
      : this._cultureCode
        ? [{ isoCode: this._cultureCode, name: this._cultureCode }]
        : [];

    return html`
      <section class="culture-block">
        <h3>${this.localize.term("contentStudio_biCultures")}</h3>
        <p class="meta">${this.localize.term("contentStudio_biInherited")}</p>
        ${this._cultures.length
          ? html`<ul class="list">
              ${this._cultures.map(
                (c) => html`<li class="row">
                  <span>
                    <strong>${c.culture}</strong>
                    ${c.business?.company?.companyName
                      ? html`<span class="meta">
                          · ${this.localize.term("contentStudio_biOverride")}:
                          ${c.business.company.companyName}</span
                        >`
                      : nothing}
                    ${c.business?.company?.description
                      ? html`<span class="meta">
                          · ${this.localize.term("contentStudio_biFieldDescription")}</span
                        >`
                      : nothing}
                    ${c.business?.company?.mission
                      ? html`<span class="meta"> · ${this.localize.term("contentStudio_biFieldMission")}</span>`
                      : nothing}
                    ${c.brand?.identity?.brandName
                      ? html`<span class="meta"> · ${c.brand.identity.brandName}</span>`
                      : nothing}
                    ${c.brand?.identity?.tagline
                      ? html`<span class="meta"> · ${this.localize.term("contentStudio_biFieldTagline")}</span>`
                      : nothing}
                    ${c.brand?.voice?.toneOfVoice
                      ? html`<span class="meta"> · ${this.localize.term("contentStudio_biFieldTone")}</span>`
                      : nothing}
                    ${!c.business?.company?.companyName &&
                    !c.business?.company?.description &&
                    !c.business?.company?.mission &&
                    !c.brand?.identity?.brandName &&
                    !c.brand?.identity?.tagline &&
                    !c.brand?.voice?.toneOfVoice
                      ? html`<span class="meta"> · ${this.localize.term("contentStudio_biInherited")}</span>`
                      : nothing}
                  </span>
                  ${this._canManage && !ro
                    ? html`<div class="actions">
                        <uui-button look="secondary" @click=${() => this.#startCultureEdit(c)}
                          >${this.localize.term("contentStudio_biEditCulture")}</uui-button
                        >
                        <uui-button look="secondary" .disabled=${this._busy} @click=${() => void this.#deleteCulture(c)}
                          >${this.localize.term("contentStudio_biRestoreInheritance")}</uui-button
                        >
                      </div>`
                    : nothing}
                </li>`,
              )}
            </ul>`
          : html`<p class="meta">${this.localize.term("contentStudio_biEmpty")}</p>`}

        ${this._canManage && !ro
          ? html`<div class="culture-form">
              <uui-form-layout-item>
                <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
                ${languageOptions.length
                  ? html`<select
                      .value=${this._cultureCode}
                      @change=${(e: Event) => {
                        this._cultureCode = (e.target as HTMLSelectElement).value;
                        this._culturePreviewCode = this._cultureCode;
                      }}
                    >
                      <option value="">${this.localize.term("contentStudio_biLanguage")}</option>
                      ${languageOptions.map(
                        (lang) => html`<option value=${lang.isoCode} ?selected=${lang.isoCode === this._cultureCode}>
                          ${lang.name} (${lang.isoCode})
                        </option>`,
                      )}
                    </select>`
                  : html`<uui-input
                      label=${this.localize.term("contentStudio_biLanguage")}
                      placeholder="en-US"
                      .value=${this._cultureCode}
                      @input=${(e: Event) => {
                        this._cultureCode = (e.target as HTMLInputElement).value;
                        this._culturePreviewCode = this._cultureCode;
                      }}
                    ></uui-input>`}
              </uui-form-layout-item>

              ${this.#renderCultureFieldToggle({
                inherit: this._cultureInheritCompany,
                label: this.localize.term("contentStudio_biFieldCompanyName"),
                value: this._cultureCompanyOverride,
                onInherit: (checked) => {
                  this._cultureInheritCompany = checked;
                  if (checked) this._cultureCompanyOverride = "";
                },
                onInput: (value) => {
                  this._cultureCompanyOverride = value;
                },
              })}
              ${this.#renderCultureFieldToggle({
                inherit: this._cultureInheritDescription,
                label: this.localize.term("contentStudio_biFieldDescription"),
                value: this._cultureDescriptionOverride,
                multiline: true,
                onInherit: (checked) => {
                  this._cultureInheritDescription = checked;
                  if (checked) this._cultureDescriptionOverride = "";
                },
                onInput: (value) => {
                  this._cultureDescriptionOverride = value;
                },
              })}
              ${this.#renderCultureFieldToggle({
                inherit: this._cultureInheritMission,
                label: this.localize.term("contentStudio_biFieldMission"),
                value: this._cultureMissionOverride,
                multiline: true,
                onInherit: (checked) => {
                  this._cultureInheritMission = checked;
                  if (checked) this._cultureMissionOverride = "";
                },
                onInput: (value) => {
                  this._cultureMissionOverride = value;
                },
              })}
              ${this.#renderCultureFieldToggle({
                inherit: this._cultureInheritBrand,
                label: this.localize.term("contentStudio_biFieldBrandName"),
                value: this._cultureBrandOverride,
                onInherit: (checked) => {
                  this._cultureInheritBrand = checked;
                  if (checked) this._cultureBrandOverride = "";
                },
                onInput: (value) => {
                  this._cultureBrandOverride = value;
                },
              })}
              ${this.#renderCultureFieldToggle({
                inherit: this._cultureInheritTagline,
                label: this.localize.term("contentStudio_biFieldTagline"),
                value: this._cultureTaglineOverride,
                onInherit: (checked) => {
                  this._cultureInheritTagline = checked;
                  if (checked) this._cultureTaglineOverride = "";
                },
                onInput: (value) => {
                  this._cultureTaglineOverride = value;
                },
              })}
              ${this.#renderCultureFieldToggle({
                inherit: this._cultureInheritTone,
                label: this.localize.term("contentStudio_biFieldTone"),
                value: this._cultureToneOverride,
                multiline: true,
                onInherit: (checked) => {
                  this._cultureInheritTone = checked;
                  if (checked) this._cultureToneOverride = "";
                },
                onInput: (value) => {
                  this._cultureToneOverride = value;
                },
              })}

              <div class="actions">
                <uui-button look="secondary" @click=${() => this.#restoreCultureInheritance()}
                  >${this.localize.term("contentStudio_biRestoreInheritance")}</uui-button
                >
                <uui-button look="primary" .disabled=${this._busy || !this._cultureCode.trim()} @click=${() => void this.#upsertCulture()}
                  >${this._editingCultureId
                    ? this.localize.term("contentStudio_biEditCulture")
                    : this.localize.term("contentStudio_biAddCulture")}</uui-button
                >
              </div>
            </div>`
          : nothing}

        <div class="preview-row row">
          <uui-form-layout-item class="grow">
            <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
            ${this._languages.length
              ? html`<select
                  .value=${this._culturePreviewCode}
                  @change=${(e: Event) => {
                    this._culturePreviewCode = (e.target as HTMLSelectElement).value;
                  }}
                >
                  <option value="">${this.localize.term("contentStudio_biInherited")}</option>
                  ${this._languages.map(
                    (lang) => html`<option value=${lang.isoCode} ?selected=${lang.isoCode === this._culturePreviewCode}>
                      ${lang.name} (${lang.isoCode})
                    </option>`,
                  )}
                </select>`
              : html`<uui-input
                  label=${this.localize.term("contentStudio_biLanguage")}
                  placeholder="en-US"
                  .value=${this._culturePreviewCode}
                  @input=${(e: Event) => {
                    this._culturePreviewCode = (e.target as HTMLInputElement).value;
                  }}
                ></uui-input>`}
          </uui-form-layout-item>
          <uui-button look="secondary" @click=${() => void this.#loadEffectivePreview()}
            >${this.localize.term("contentStudio_biConfigured")}</uui-button
          >
        </div>
        ${this._effectiveBusiness || this._effectiveBrand
          ? html`<div class="effective-preview" role="status">
              <p>
                <strong>${this.localize.term("contentStudio_biFieldCompanyName")}:</strong>
                ${this._effectiveBusiness?.company?.companyName ?? this.localize.term("contentStudio_biInherited")}
              </p>
              <p>
                <strong>${this.localize.term("contentStudio_biFieldDescription")}:</strong>
                ${this._effectiveBusiness?.company?.description ?? this.localize.term("contentStudio_biInherited")}
              </p>
              <p>
                <strong>${this.localize.term("contentStudio_biFieldMission")}:</strong>
                ${this._effectiveBusiness?.company?.mission ?? this.localize.term("contentStudio_biInherited")}
              </p>
              <p>
                <strong>${this.localize.term("contentStudio_biFieldBrandName")}:</strong>
                ${this._effectiveBrand?.identity?.brandName ?? this.localize.term("contentStudio_biInherited")}
              </p>
              <p>
                <strong>${this.localize.term("contentStudio_biFieldTagline")}:</strong>
                ${this._effectiveBrand?.identity?.tagline ?? this.localize.term("contentStudio_biInherited")}
              </p>
              <p>
                <strong>${this.localize.term("contentStudio_biFieldTone")}:</strong>
                ${this._effectiveBrand?.voice?.toneOfVoice ?? this.localize.term("contentStudio_biInherited")}
              </p>
            </div>`
          : nothing}
      </section>
    `;
  }

  #renderBrand() {
    const identity = this._brandDraft.identity!;
    const visual = this._brandDraft.visual!;
    const voice = this._brandDraft.voice!;
    const guidelines = this._brandDraft.guidelines!;
    const ro = this.#readonly;

    return html`
      <uui-box headline=${this.localize.term("contentStudio_biTabBrand")}>
        ${this._canManageBrand && !ro
          ? html`<div class="actions end">
              <uui-button look="primary" .disabled=${this._busy || !this.#isBrandDirty()} @click=${() => void this.#saveBrand()}
                >${this.localize.term("contentStudio_biSaveBrand")}</uui-button
              >
            </div>`
          : nothing}

        ${this.#textField("bi-brand-name", "contentStudio_biFieldBrandName", identity.brandName ?? "", (v) =>
          this.#brandChanged((d) => {
            d.identity!.brandName = v;
          }),
        )}
        ${this.#textField("bi-brand-tag", "contentStudio_biFieldTagline", identity.tagline ?? "", (v) =>
          this.#brandChanged((d) => {
            d.identity!.tagline = v;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldLogo")}</h3>
        <ul class="list">
          ${(identity.logoMediaKeys ?? []).map(
            (key) => html`<li class="row">
              <span
                ><strong>${this.#labelMedia(key)}</strong>
                <span class="meta"> · <code>${key}</code></span></span
              >
              ${!ro && this._canManageBrand
                ? html`<uui-button look="secondary" @click=${() => this.#removeLogoKey(key)}
                    >${this.localize.term("contentStudio_biDiscard")}</uui-button
                  >`
                : nothing}
            </li>`,
          )}
        </ul>
        ${!ro && this._canManageBrand
          ? html`<div class="row">
              ${this._mediaPickerAvailable
                ? html`<uui-button look="secondary" @click=${() => void this.#addLogoKey()}
                    >${this.localize.term("contentStudio_biPickLogo")}</uui-button
                  >`
                : html`<uui-form-layout-item class="grow">
                    <uui-label slot="label">${this.localize.term("contentStudio_biFieldMediaKey")}</uui-label>
                    <uui-input
                      id="bi-logo-manual"
                      label=${this.localize.term("contentStudio_biFieldMediaKey")}
                      @keydown=${(e: KeyboardEvent) => {
                        if (e.key === "Enter") {
                          const input = e.target as HTMLInputElement;
                          const val = input.value.trim();
                          if (val && !identity.logoMediaKeys!.includes(val)) {
                            identity.logoMediaKeys = [...identity.logoMediaKeys!, val];
                            input.value = "";
                            this.requestUpdate();
                          }
                        }
                      }}
                    ></uui-input>
                  </uui-form-layout-item>`}
            </div>`
          : nothing}

        <h3>${this.localize.term("contentStudio_biFieldColors")}</h3>
        ${this.#colorList("contentStudio_biFieldPrimaryColors", visual.primaryColors ?? [], ro, (colors) =>
          this.#brandChanged((d) => {
            d.visual!.primaryColors = colors;
          }),
        )}
        ${this.#colorList("contentStudio_biFieldSecondaryColors", visual.secondaryColors ?? [], ro, (colors) =>
          this.#brandChanged((d) => {
            d.visual!.secondaryColors = colors;
          }),
        )}
        ${this.#textareaField("bi-typo", "contentStudio_biFieldTypography", visual.typographyGuidelines ?? "", (v) =>
          this.#brandChanged((d) => {
            d.visual!.typographyGuidelines = v;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldVoice")}</h3>
        ${this.#stringList(voice.personality ?? [], ro, (items) =>
          this.#brandChanged((d) => {
            d.voice!.personality = items;
          }),
        )}
        ${this.#textField("bi-tone", "contentStudio_biFieldTone", voice.toneOfVoice ?? "", (v) =>
          this.#brandChanged((d) => {
            d.voice!.toneOfVoice = v;
          }),
        )}
        ${this.#textareaField("bi-style", "contentStudio_biFieldWritingStyle", voice.writingStyle ?? "", (v) =>
          this.#brandChanged((d) => {
            d.voice!.writingStyle = v;
          }),
        )}
        <h4>${this.localize.term("contentStudio_biFieldPreferredTerms")}</h4>
        ${this.#stringList(voice.preferredTerminology ?? [], ro, (items) =>
          this.#brandChanged((d) => {
            d.voice!.preferredTerminology = items;
          }),
        )}
        <h4>${this.localize.term("contentStudio_biFieldRestrictedTerms")}</h4>
        ${this.#stringList(voice.restrictedTerminology ?? [], ro, (items) =>
          this.#brandChanged((d) => {
            d.voice!.restrictedTerminology = items;
          }),
        )}

        <h3>${this.localize.term("contentStudio_biFieldSeo")}</h3>
        ${this.#textareaField("bi-seo", "contentStudio_biFieldSeo", guidelines.seoGuidelines ?? "", (v) =>
          this.#brandChanged((d) => {
            d.guidelines!.seoGuidelines = v;
          }),
        )}
        ${this.#stringList(guidelines.callsToAction ?? [], ro, (items) =>
          this.#brandChanged((d) => {
            d.guidelines!.callsToAction = items;
          }),
        )}
        ${this.#textareaField(
          "bi-len",
          "contentStudio_biFieldContentLength",
          guidelines.contentLengthPreferences ?? "",
          (v) =>
            this.#brandChanged((d) => {
              d.guidelines!.contentLengthPreferences = v;
            }),
        )}
        <h4>${this.localize.term("contentStudio_biFieldExamples")}</h4>
        ${this.#stringList(guidelines.exampleApprovedContent ?? [], ro, (items) =>
          this.#brandChanged((d) => {
            d.guidelines!.exampleApprovedContent = items;
          }),
        )}
        <h4>${this.localize.term("contentStudio_biFieldAudienceGuidelines")}</h4>
        ${this.#namedItems(guidelines.audienceWritingGuidelines ?? [], ro, (items) =>
          this.#brandChanged((d) => {
            d.guidelines!.audienceWritingGuidelines = items;
          }),
        )}
      </uui-box>
    `;
  }

  #renderKnowledge() {
    const ro = this.#readonly;
    return html`
      <uui-box headline=${this.localize.term("contentStudio_biTabKnowledge")}>
        <p class="meta" role="status">${this.localize.term("contentStudio_biNotAnalysed")}</p>

        ${this._canManageKnowledge && !ro
          ? html`<div class="actions">
              <uui-button look="secondary" @click=${() => this.#startKnowledgeRegister("Manual")}
                >${this.localize.term("contentStudio_biRegisterManual")}</uui-button
              >
              <uui-button look="secondary" @click=${() => this.#startKnowledgeRegister("ContentNode")}
                >${this.localize.term("contentStudio_biRegisterContent")}</uui-button
              >
            </div>`
          : nothing}

        ${this._knowledgeFormOpen ? html`${this.#renderKnowledgeForm()}` : nothing}

        ${!this._knowledge.length
          ? html`<p class="empty" role="status">${this.localize.term("contentStudio_biKnowledgeEmpty")}</p>`
          : html`<table class="table">
              <thead>
                <tr>
                  <th>${this.localize.term("contentStudio_biFieldKind")}</th>
                  <th>${this.localize.term("contentStudio_biSiteRootKey")}</th>
                  <th>${this.localize.term("contentStudio_biAddCulture")}</th>
                  <th>${this.localize.term("contentStudio_biStatus")}</th>
                  <th>${this.localize.term("contentStudio_biFieldLabel")}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                ${this._knowledge.map(
                  (s) => html`<tr>
                    <td>${s.sourceKind}</td>
                    <td>
                      <strong>${this.#labelDocument(s.siteRootKey)}</strong>
                      <div class="meta"><code>${s.siteRootKey}</code></div>
                    </td>
                    <td>${s.culture || "—"}</td>
                    <td>${s.status}</td>
                    <td>
                      ${s.displayLabel ?? "—"}
                      ${s.contentAccessible === false
                        ? html`<div class="warn" role="status">
                            ${this.localize.term("contentStudio_biContentInaccessible")}
                          </div>`
                        : nothing}
                      ${s.contentKey
                        ? html`<div class="meta">${this.#labelDocument(s.contentKey)}</div>`
                        : nothing}
                    </td>
                    <td>
                      ${this._canManageKnowledge && !ro
                        ? html`${s.contentAccessible !== false
                              ? html`<uui-button look="secondary" @click=${() => this.#startKnowledgeEdit(s)}
                                  >${this.localize.term("contentStudio_biOverride")}</uui-button
                                >`
                              : nothing}
                            <uui-button look="secondary" color="danger" .disabled=${this._busy} @click=${() => void this.#deleteKnowledge(s)}
                              >${this.localize.term("contentStudio_biDiscard")}</uui-button
                            >`
                        : nothing}
                    </td>
                  </tr>`,
                )}
              </tbody>
            </table>`}
      </uui-box>
    `;
  }

  #renderKnowledgeForm() {
    const form = this._knowledgeForm;
  const ro = this.#readonly;
    return html`
      <section class="knowledge-form">
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biFieldKind")}</uui-label>
          <uui-input label=${this.localize.term("contentStudio_biFieldKind")} .value=${form.sourceKind} readonly></uui-input>
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biAssignments")}</uui-label>
          <div class="row">
            ${this._documentPickerAvailable && !ro
              ? html`<uui-button look="secondary" @click=${() => void this.#pickKnowledgeSiteRoot()}
                  >${this.localize.term("contentStudio_biPickWebsite")}</uui-button
                >`
              : html`<uui-input
                  class="grow"
                  label=${this.localize.term("contentStudio_biSiteRootKey")}
                  .value=${form.siteRootKey}
                  ?readonly=${ro}
                  @input=${(e: Event) => {
                    this._knowledgeForm = { ...form, siteRootKey: (e.target as HTMLInputElement).value };
                  }}
                ></uui-input>`}
          </div>
          ${form.siteRootKey
            ? html`<span class="meta"
                >${this.localize.term("contentStudio_biSelectedEntity")}: ${this.#labelDocument(form.siteRootKey)}</span
              >`
            : nothing}
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biLanguage")}</uui-label>
          ${this._languages.length
            ? html`<select
                .value=${form.culture}
                ?disabled=${ro}
                @change=${(e: Event) => {
                  this._knowledgeForm = { ...form, culture: (e.target as HTMLSelectElement).value };
                }}
              >
                <option value=""></option>
                ${this._languages.map(
                  (lang) => html`<option value=${lang.isoCode} ?selected=${lang.isoCode === form.culture}>
                    ${lang.name} (${lang.isoCode})
                  </option>`,
                )}
              </select>`
            : html`<uui-input
                label=${this.localize.term("contentStudio_biLanguage")}
                .value=${form.culture}
                ?readonly=${ro}
                @input=${(e: Event) => {
                  this._knowledgeForm = { ...form, culture: (e.target as HTMLInputElement).value };
                }}
              ></uui-input>`}
        </uui-form-layout-item>
        <uui-form-layout-item>
          <uui-label slot="label">${this.localize.term("contentStudio_biFieldLabel")}</uui-label>
          <uui-input
            label=${this.localize.term("contentStudio_biFieldLabel")}
            .value=${form.displayLabel}
            ?readonly=${ro}
            @input=${(e: Event) => {
              this._knowledgeForm = { ...form, displayLabel: (e.target as HTMLInputElement).value };
            }}
          ></uui-input>
        </uui-form-layout-item>
        ${form.sourceKind === "ContentNode"
          ? html`<uui-form-layout-item>
              <uui-label slot="label">${this.localize.term("contentStudio_biRegisterContent")}</uui-label>
              <div class="row">
                ${this._documentPickerAvailable && !ro
                  ? html`<uui-button look="secondary" @click=${() => void this.#registerContentNode()}
                      >${this.localize.term("contentStudio_biPickContent")}</uui-button
                    >`
                  : html`<uui-input
                      class="grow"
                      label=${this.localize.term("contentStudio_biRegisterContent")}
                      .value=${form.contentKey}
                      ?readonly=${ro}
                      @input=${(e: Event) => {
                        this._knowledgeForm = { ...form, contentKey: (e.target as HTMLInputElement).value };
                      }}
                    ></uui-input>`}
              </div>
              ${form.contentKey
                ? html`<span class="meta"
                    >${this.localize.term("contentStudio_biSelectedEntity")}:
                    ${this.#labelDocument(form.contentKey)}</span
                  >`
                : nothing}
            </uui-form-layout-item>`
          : html`<uui-form-layout-item>
              <uui-label slot="label">${this.localize.term("contentStudio_biRegisterManual")}</uui-label>
              <uui-textarea
                label=${this.localize.term("contentStudio_biRegisterManual")}
                .value=${form.manualText}
                ?readonly=${ro}
                @input=${(e: Event) => {
                  this._knowledgeForm = { ...form, manualText: (e.target as HTMLTextAreaElement).value };
                }}
              ></uui-textarea>
            </uui-form-layout-item>`}
        ${this._canManageKnowledge && !ro
          ? html`<uui-button look="primary" .disabled=${this._busy} @click=${() => void this.#saveKnowledge()}
              >${this.localize.term("contentStudio_biSaveKnowledge")}</uui-button
            >`
          : nothing}
      </section>
    `;
  }

  #textField(id: string, term: string, value: string, onChange: (v: string) => void) {
    const ro = this.#readonly;
    return html`<uui-form-layout-item>
      <uui-label slot="label" for=${id}>${this.localize.term(term)}</uui-label>
      <uui-input
        id=${id}
        label=${this.localize.term(term)}
        .value=${value}
        ?readonly=${ro}
        @input=${(e: Event) => onChange((e.target as HTMLInputElement).value)}
      ></uui-input>
    </uui-form-layout-item>`;
  }

  #textareaField(id: string, term: string, value: string, onChange: (v: string) => void) {
    const ro = this.#readonly;
    return html`<uui-form-layout-item>
      <uui-label slot="label" for=${id}>${this.localize.term(term)}</uui-label>
      <uui-textarea
        id=${id}
        label=${this.localize.term(term)}
        .value=${value}
        ?readonly=${ro}
        @input=${(e: Event) => onChange((e.target as HTMLTextAreaElement).value)}
      ></uui-textarea>
    </uui-form-layout-item>`;
  }

  #stringList(items: string[], readonly: boolean, onChange: (items: string[]) => void) {
    return html`
      <ul class="chips">
        ${items.map(
          (item, index) => html`<li>
            ${item}
            ${!readonly
              ? html`<uui-button look="secondary" @click=${() => onChange(items.filter((_, i) => i !== index))}
                  >×</uui-button
                >`
              : nothing}
          </li>`,
        )}
      </ul>
      ${!readonly
        ? html`<uui-input
            label="add"
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter") {
                const val = (e.target as HTMLInputElement).value.trim();
                if (val) {
                  onChange([...items, val]);
                  (e.target as HTMLInputElement).value = "";
                }
              }
            }}
          ></uui-input>`
        : nothing}
    `;
  }

  #namedItems(items: NamedBusinessItem[], readonly: boolean, onChange: (items: NamedBusinessItem[]) => void) {
    return html`
      <ul class="list">
        ${items.map(
          (item, index) => html`<li>
            <strong>${item.name ?? ""}</strong> — ${item.description ?? ""}
            ${!readonly
              ? html`<uui-button look="secondary" @click=${() => onChange(items.filter((_, i) => i !== index))}
                  >${this.localize.term("contentStudio_biDiscard")}</uui-button
                >`
              : nothing}
          </li>`,
        )}
      </ul>
      ${!readonly
        ? html`<div class="row">
            <uui-input
              class="grow"
              label="name"
              id="named-name-${items.length}"
              @keydown=${(e: KeyboardEvent) => {
                if (e.key === "Enter") {
                  const name = (e.target as HTMLInputElement).value.trim();
                  const descInput = this.shadowRoot?.querySelector(`#named-desc-${items.length}`) as HTMLInputElement;
                  const description = descInput?.value.trim() ?? "";
                  if (name) {
                    onChange([...items, { name, description }]);
                    (e.target as HTMLInputElement).value = "";
                    if (descInput) descInput.value = "";
                  }
                }
              }}
            ></uui-input>
            <uui-input class="grow" label="description" id="named-desc-${items.length}"></uui-input>
          </div>`
        : nothing}
    `;
  }

  #claimList(title: string, items: BusinessClaimItem[], readonly: boolean, onChange: (items: BusinessClaimItem[]) => void) {
    return html`
      <h4>${title}</h4>
      <ul class="list">
        ${items.map(
          (item, index) => html`<li>
            ${item.text ?? ""} ${item.notes ? html`<span class="meta">(${item.notes})</span>` : nothing}
            ${!readonly
              ? html`<uui-button look="secondary" @click=${() => onChange(items.filter((_, i) => i !== index))}
                  >×</uui-button
                >`
              : nothing}
          </li>`,
        )}
      </ul>
      ${!readonly
        ? html`<div class="row">
            <uui-input
              class="grow"
              label="claim"
              @keydown=${(e: KeyboardEvent) => {
                if (e.key === "Enter") {
                  const text = (e.target as HTMLInputElement).value.trim();
                  if (text) {
                    onChange([...items, { text }]);
                    (e.target as HTMLInputElement).value = "";
                  }
                }
              }}
            ></uui-input>
          </div>`
        : nothing}
    `;
  }

  #colorList(term: string, colors: string[], readonly: boolean, onChange: (colors: string[]) => void) {
    return html`
      <h4>${this.localize.term(term)}</h4>
      <ul class="colors">
        ${colors.map(
          (color, index) => html`<li>
            <span
              class="swatch"
              style=${`background:${HEX_COLOR.test(color) ? color : "transparent"};border:1px solid var(--uui-color-border)`}
              aria-hidden="true"
            ></span>
            <code>${color}</code>
            ${!readonly
              ? html`<uui-button look="secondary" @click=${() => onChange(colors.filter((_, i) => i !== index))}
                  >×</uui-button
                >`
              : nothing}
          </li>`,
        )}
      </ul>
      ${!readonly
        ? html`<uui-input
            label="color"
            placeholder="#RGB or #RRGGBB"
            @keydown=${(e: KeyboardEvent) => {
              if (e.key === "Enter") {
                const val = (e.target as HTMLInputElement).value.trim();
                if (HEX_COLOR.test(val)) {
                  onChange([...colors, val]);
                  (e.target as HTMLInputElement).value = "";
                }
              }
            }}
          ></uui-input>`
        : nothing}
    `;
  }

  static override styles = css`
    :host {
      display: block;
      padding: var(--uui-size-layout-1);
    }
    .header h1 {
      margin: 0;
    }
    .tagline {
      color: var(--uui-color-text-alt);
      margin: var(--uui-size-space-2) 0 var(--uui-size-space-4);
    }
    .tabs {
      margin-bottom: var(--uui-size-space-4);
    }
    .toolbar {
      margin-bottom: var(--uui-size-space-4);
    }
    .row {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-3);
      align-items: end;
    }
    .row.end,
    .actions.end {
      justify-content: flex-end;
    }
    .grow {
      flex: 1;
      min-width: 12rem;
    }
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
    }
    .two-col {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      gap: var(--uui-size-space-4);
    }
    .meta {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .status {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-4);
    }
    .empty {
      padding: var(--uui-size-space-4) 0;
    }
    .list {
      list-style: none;
      padding: 0;
      margin: 0 0 var(--uui-size-space-3);
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
    }
    .chips {
      list-style: none;
      padding: 0;
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-bottom: var(--uui-size-space-2);
    }
    .chips li {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-1);
      background: var(--uui-color-surface-alt);
      padding: var(--uui-size-space-1) var(--uui-size-space-2);
      border-radius: var(--uui-border-radius);
    }
    .colors li {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-2);
    }
    .swatch {
      width: 1.25rem;
      height: 1.25rem;
      border-radius: var(--uui-border-radius);
      display: inline-block;
    }
    .table {
      width: 100%;
      border-collapse: collapse;
    }
    .table th,
    .table td {
      text-align: left;
      padding: var(--uui-size-space-2);
      border-bottom: 1px solid var(--uui-color-border);
      vertical-align: top;
    }
    .culture-form {
      display: grid;
      gap: var(--uui-size-space-3);
      margin: var(--uui-size-space-3) 0;
    }
    .culture-block {
      margin-top: var(--uui-size-space-5);
      border-top: 1px solid var(--uui-color-divider);
      padding-top: var(--uui-size-space-4);
    }
    .effective-preview {
      margin-top: var(--uui-size-space-3);
      padding: var(--uui-size-space-3);
      background: var(--uui-color-surface-alt);
      border-radius: var(--uui-border-radius);
    }
    .knowledge-form {
      margin: var(--uui-size-space-4) 0;
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
    }
    .error,
    .warn {
      color: var(--uui-color-danger);
    }
    .validation {
      white-space: pre-wrap;
    }
    .conflict {
      margin: var(--uui-size-space-3) 0;
      padding: var(--uui-size-space-3);
      border: 1px solid var(--uui-color-danger);
      border-radius: var(--uui-border-radius);
    }
    .check {
      display: block;
    }
    select {
      width: 100%;
      min-height: var(--uui-size-11);
    }
    .preview-row {
      margin-top: var(--uui-size-space-3);
    }
    .ok {
      color: var(--uui-color-positive);
    }
    section {
      margin: var(--uui-size-space-4) 0;
    }
    h3,
    h4 {
      margin: var(--uui-size-space-4) 0 var(--uui-size-space-2);
    }
  `;
}

export default ContentStudioBusinessIntelligenceElement;
export { ContentStudioBusinessIntelligenceElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-business-intelligence": ContentStudioBusinessIntelligenceElement;
  }
}