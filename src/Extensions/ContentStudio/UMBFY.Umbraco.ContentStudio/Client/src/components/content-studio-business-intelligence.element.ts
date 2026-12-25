import { css, customElement, html, nothing, property, query, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal, UMB_CONFIRM_MODAL, UMB_DISCARD_CHANGES_MODAL } from "@umbraco-cms/backoffice/modal";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../context/content-studio-studio.context.js";
import {
  archiveBusinessProfile,
  assignBusinessProfileSite,
  createBusinessProfile,
  deleteCultureOverride,
  emptyBrandDocument,
  emptyBusinessDocument,
  fetchBusinessProfile,
  fetchBusinessProfileCapabilities,
  fetchBusinessProfiles,
  fetchCultureOverrides,
  unassignBusinessProfileSite,
  updateBrandDocument,
  updateBusinessProfile,
  upsertCultureOverride,
  type BusinessCultureOverrideView,
  type BusinessProfileCapabilitiesView,
  type BusinessProfileView,
} from "../api/content-studio-business-profiles.api.js";
import {
  ContentStudioRequestError,
  formatContentStudioValidationError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../api/content-studio-http.js";
import { fetchContentStudioLanguages, type ContentStudioLanguage } from "../api/content-studio-languages.js";
import { fetchAuthorizedWebsiteRoots } from "../api/content-studio-websites.api.js";
import { CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL } from "../modals/business-profile-create.modal.token.js";
import { emptyCapabilities } from "../context/studio-bootstrap.js";
import { contentStudioPageStyles, pageHeader } from "../ui/page.js";
import { contentStudioSelectStyles, selectOptions } from "../ui/select.js";
import {
  changedDocuments,
  filledCount,
  languageDocuments,
  PROFILE_ESSENTIALS,
  PROFILE_STEPS,
  readValue,
  startingDocuments,
  tidyDocuments,
  writeValue,
  type ProfileDocuments,
  type ProfileField,
  type ProfileFormStep,
  type ProfileStepId,
} from "./business/business-profile-steps.js";
import { checkProfile, stepStatus, type ProfileProblem } from "./business/business-profile-checks.js";
import type { ContentStudioProfileFieldElement } from "./business/content-studio-profile-field.element.js";
import type { ProfileStepGoDetail, ProfileStepRow } from "./business/content-studio-profile-step-list.element.js";
import type {
  ContentStudioProfileLanguagesElement,
  ProfileLanguageSaveDetail,
} from "./business/content-studio-profile-languages.element.js";
import type { BiKnowledgeNotifyDetail } from "./content-studio-bi-knowledge.element.js";
import type { BiDiscoveryNotifyDetail } from "./discovery/discovery-types.js";
import "./business/content-studio-profile-field.element.js";
import "./business/content-studio-profile-languages.element.js";
import "./business/content-studio-profile-step-list.element.js";
import "./content-studio-bi-knowledge.element.js";
import "./discovery/content-studio-bi-discovery.element.js";
import "./plan/content-studio-plan.element.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_biForbidden",
  failed: "contentStudio_biFailed",
};

type Website = { key: string; name: string };
type NavStep = { id: ProfileStepId; title: string; number?: number; count?: { filled: number; total: number } };
type Notice = { tone: "good" | "bad"; text: string };

function essentialLabel(path: string): string {
  return PROFILE_ESSENTIALS.find((e) => e.paths.includes(path))?.label ?? "";
}

/** Who the business is and how it sounds: the profile AI reads before it writes anything for a website. */
@customElement("umbfy-content-studio-business-intelligence")
export class ContentStudioBusinessIntelligenceElement extends UmbLitElement {
  /** `business` inside the Content Studio section, where knowledge has its own page and the website is chosen on top. */
  @property({ type: String })
  studioSurface: "" | "business" = "";

  @state() private _step: ProfileStepId = "overview";
  @state() private _loading = true;
  @state() private _busy = false;
  @state() private _error?: ContentStudioRequestErrorKind;
  @state() private _notice?: Notice;
  @state() private _conflict = false;
  @state() private _can: BusinessProfileCapabilitiesView = emptyCapabilities();
  @state() private _profiles: BusinessProfileView[] = [];
  @state() private _profile?: BusinessProfileView;
  @state() private _draft: ProfileDocuments = { business: emptyBusinessDocument(), brand: emptyBrandDocument() };
  @state() private _name = "";
  @state() private _versions: BusinessCultureOverrideView[] = [];
  @state() private _languages: ContentStudioLanguage[] = [];
  @state() private _websites: Website[] = [];
  @state() private _site?: Website;
  /** Steps the person has been through. Only there the form says at once what is missing. */
  @state() private _checked: ReadonlySet<ProfileStepId> = new Set();

  @query("umbfy-content-studio-profile-languages") private _languageForm?: ContentStudioProfileLanguagesElement;

  #studio?: ContentStudioStudioContext;
  #preferred?: string;
  #load?: AbortController;
  #mayLeave = false;

  override connectedCallback(): void {
    super.connectedCallback();
    window.addEventListener("beforeunload", this.#onUnload);
    window.addEventListener("willchangestate", this.#onLeave);
    if (this.studioSurface === "business") {
      this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (studio) => {
        this.#studio = studio;
        if (studio) this.observe(studio.snapshot, (snapshot) => void this.#onStudio(snapshot), "studio");
      });
    }
    void this.#start();
  }

  override disconnectedCallback(): void {
    window.removeEventListener("beforeunload", this.#onUnload);
    window.removeEventListener("willchangestate", this.#onLeave);
    this.#load?.abort();
    super.disconnectedCallback();
  }

  #onUnload = (e: BeforeUnloadEvent) => {
    if (!this.#dirty) return;
    e.preventDefault();
    e.returnValue = "";
  };

  /** The same question Umbraco asks on a document, because leaving this page would lose the answers. */
  #onLeave = async (e: Event) => {
    if (this.#mayLeave || !this.#dirty) return;
    const url = (e as CustomEvent<{ url?: string }>).detail?.url;
    if (!url) return;
    e.preventDefault();
    try {
      await umbOpenModal(this, UMB_DISCARD_CHANGES_MODAL);
    } catch {
      return;
    }
    this.#mayLeave = true;
    history.pushState({}, "", url);
  };

  #auth = async (): Promise<ContentStudioAuthConfig> => {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    const openApi = auth?.getOpenApiConfiguration?.();
    return {
      base: openApi?.base ?? "",
      token: openApi?.token ?? (async () => undefined),
      credentials: openApi?.credentials ?? "include",
    };
  };

  #term(key: string, ...values: (string | number)[]): string {
    return this.localize.term(`contentStudio_${key}`, ...values);
  }

  // ---- Loading -------------------------------------------------------------------------------------------------------

  async #start(): Promise<void> {
    const [languages, websites] = await Promise.all([
      fetchContentStudioLanguages(this.#auth).catch(() => []),
      fetchAuthorizedWebsiteRoots(this.#auth).catch(() => ({ websites: [] as Website[] })),
    ]);
    this._languages = languages;
    this._websites = websites.websites;
    await this.#reload();
  }

  /** Another website was chosen on top of the screen: show the profile that website uses. */
  async #onStudio(snapshot: StudioSnapshot): Promise<void> {
    if (snapshot.loading) return;
    const site = snapshot.selectedWebsite;
    const changed = site?.key !== this._site?.key;
    this._site = site;
    this.#preferred = snapshot.assignedProfile?.id;
    if (!changed || this._loading || !this.#preferred || this.#preferred === this._profile?.id) return;
    if (await this.#mayDiscard()) await this.#reload(this.#preferred);
  }

  async #reload(id?: string): Promise<void> {
    this.#load?.abort();
    const load = new AbortController();
    this.#load = load;
    this._loading = true;
    this._error = undefined;
    this._conflict = false;
    try {
      const [can, profiles] = await Promise.all([
        fetchBusinessProfileCapabilities(this.#auth, load.signal).catch(() => emptyCapabilities()),
        fetchBusinessProfiles(this.#auth, load.signal),
      ]);
      if (load.signal.aborted) return;
      this._can = can;
      this._profiles = profiles;
      const wanted = [id, this._profile?.id, this.#preferred].find((key) => key && profiles.some((p) => p.id === key));
      const next = wanted ?? profiles.find((p) => p.status !== "Archived")?.id ?? profiles[0]?.id;
      if (next) await this.#open(next, load.signal);
      else this._profile = undefined;
    } catch (error) {
      if (load.signal.aborted) return;
      this._error = requestErrorKind(error);
      this._profile = undefined;
      this._profiles = [];
    } finally {
      if (!load.signal.aborted) this._loading = false;
    }
  }

  async #open(id: string, signal?: AbortSignal): Promise<void> {
    const [profile, versions] = await Promise.all([
      fetchBusinessProfile(id, this.#auth, signal),
      fetchCultureOverrides(id, this.#auth, signal).catch(() => []),
    ]);
    if (signal?.aborted) return;
    if (this._profile?.id !== id) this._checked = new Set();
    this._versions = versions;
    this.#show(profile);
  }

  /** Shows what the server has. Answers that are not saved yet stay when only the other half was stored. */
  #show(profile: BusinessProfileView, keep: { business?: boolean; brand?: boolean; name?: boolean } = {}): void {
    this._profile = profile;
    this._profiles = this._profiles.map((p) => (p.id === profile.id ? profile : p));
    this._draft = {
      business: keep.business ? this._draft.business : profile.business,
      brand: keep.brand ? this._draft.brand : profile.brand,
    };
    if (!keep.name) this._name = profile.displayName;
  }

  // ---- Changes -------------------------------------------------------------------------------------------------------

  get #saved(): ProfileDocuments {
    return {
      business: this._profile?.business ?? emptyBusinessDocument(),
      brand: this._profile?.brand ?? emptyBrandDocument(),
    };
  }

  get #nameChanged(): boolean {
    return !!this._profile && this._name.trim() !== this._profile.displayName;
  }

  get #formDirty(): boolean {
    if (!this._profile) return false;
    // A row without a name is not a change that can be stored, but leaving would lose it all the same.
    return this.#nameChanged || changedDocuments(this.#saved, this._draft).size > 0 || this.#problems.some((p) => p.text === "bpCheckRow");
  }

  get #problems(): ProfileProblem[] {
    return checkProfile(this._draft);
  }

  get #dirty(): boolean {
    return this.#formDirty || !!this._languageForm?.dirty;
  }

  get #archived(): boolean {
    return this._profile?.status === "Archived";
  }

  #canEdit(document: string): boolean {
    return !this.#archived && (document === "brand" ? this._can.canManageBrandGuidelines : this._can.canManageBusinessProfiles);
  }

  #say(term: string, tone: Notice["tone"] = "good"): void {
    this._notice = { tone, text: this.#term(term) };
  }

  #failed(error: unknown): void {
    if (error instanceof ContentStudioRequestError && error.status === 409) {
      this._conflict = true;
      this._notice = undefined;
      return;
    }
    const text =
      error instanceof ContentStudioRequestError && error.status === 400
        ? formatContentStudioValidationError(error, this.#term("biFailed"))
        : this.localize.term(ERROR_TERMS[requestErrorKind(error)]);
    this._notice = { tone: "bad", text };
  }

  async #run(work: (profile: BusinessProfileView) => Promise<void>): Promise<boolean> {
    if (!this._profile || this._busy) return false;
    this._busy = true;
    this._notice = undefined;
    this._conflict = false;
    try {
      await work(this._profile);
      return true;
    } catch (error) {
      this.#failed(error);
      return false;
    } finally {
      this._busy = false;
    }
  }

  async #confirm(headline: string, content: string, confirmLabel: string, color: "danger" | "warning" = "warning"): Promise<boolean> {
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: { headline, content, confirmLabel, color } });
      return true;
    } catch {
      return false;
    }
  }

  async #mayDiscard(): Promise<boolean> {
    return !this.#dirty || this.#confirm(this.#term("biUnsaved"), this.#term("bpDiscardBody"), this.#term("biDiscard"));
  }

  async #save(): Promise<boolean> {
    if (!this.#formDirty) return true;
    if (!this._name.trim()) {
      this._step = "overview";
      this.#say("biDisplayNameRequired", "bad");
      return false;
    }
    const wrong = this.#problems.filter((p) => p.level === "error" && this.#canEdit(p.path.split(".")[0]));
    if (wrong.length) {
      const here = wrong.find((p) => p.step === this._step) ?? wrong[0];
      await this.#goTo(here.step, here.path);
      this.#say("bpCheckFixFirst", "bad");
      return false;
    }
    const done = await this.#run(async () => {
      const changed = changedDocuments(this.#saved, this._draft);
      const tidy = tidyDocuments(this._draft);
      if (changed.has("business") || this.#nameChanged) {
        const profile = this._profile!;
        const stored = await updateBusinessProfile(
          profile.id,
          { displayName: this._name.trim(), status: profile.status, business: tidy.business, expectedRevision: profile.revision },
          this.#auth,
        );
        this.#show(stored, { brand: changed.has("brand") });
      }
      if (changed.has("brand")) {
        const profile = this._profile!;
        this.#show(await updateBrandDocument(profile.id, { brand: tidy.brand, expectedRevision: profile.revision }, this.#auth));
      }
      this.#say("biSaved");
    });
    if (done) void this.#studio?.refresh();
    return done;
  }

  #undo(): void {
    if (this._profile) this.#show(this._profile);
    this._notice = undefined;
  }

  async #setStatus(status: "Active" | "Draft"): Promise<void> {
    if (!(await this.#save())) return;
    const missing = this.#problems.filter((p) => p.level === "missing").map((p) => this.#term(essentialLabel(p.path)));
    if (status === "Active" && missing.length) {
      const body = this.#term("bpUseIncompleteBody", missing.join(", "));
      if (!(await this.#confirm(this.#term("bpUseIncompleteTitle"), body, this.#term("bpDraftButton")))) return;
    }
    const done = await this.#run(async (profile) => {
      this.#show(
        await updateBusinessProfile(
          profile.id,
          { displayName: profile.displayName, status, business: profile.business, expectedRevision: profile.revision },
          this.#auth,
        ),
      );
      if (status === "Draft") this.#say("bpPausedDone");
      // Without a website AI cannot use the profile: the page then asks for one instead.
      else if (profile.assignments.length > 0) this.#say("bpActiveDone");
    });
    if (done) void this.#studio?.refresh();
  }

  async #create(): Promise<void> {
    if (this._busy || !(await this.#mayDiscard())) return;
    const site = this._site && !this.#profileOf(this._site.key) ? this._site : undefined;
    let name = "";
    try {
      const value = await umbOpenModal(this, CONTENT_STUDIO_BUSINESS_PROFILE_CREATE_MODAL, { data: { displayName: site?.name } });
      name = value?.displayName?.trim() ?? "";
    } catch {
      return;
    }
    if (!name) return;
    this._busy = true;
    this._notice = undefined;
    let created: BusinessProfileView | undefined;
    try {
      created = await createBusinessProfile({ displayName: name, status: "Draft", ...startingDocuments(name) }, this.#auth);
      if (site) await assignBusinessProfileSite(created.id, { siteRootKey: site.key }, this.#auth);
      this.#say("bpCreated");
    } catch (error) {
      this.#failed(error);
    } finally {
      this._busy = false;
    }
    if (!created) return;
    this._step = "overview";
    const notice = this._notice;
    await this.#reload(created.id);
    this._notice = notice;
    void this.#studio?.refresh();
  }

  async #archive(): Promise<void> {
    const name = this._profile?.displayName ?? "";
    if (!(await this.#confirm(this.#term("bpArchiveTitle", name), this.#term("bpArchiveBody"), this.#term("biArchive"), "danger"))) return;
    const done = await this.#run(async (profile) => {
      await archiveBusinessProfile(profile.id, profile.revision, this.#auth);
    });
    if (!done) return;
    await this.#reload(this._profile?.id);
    this.#say("bpArchived");
    void this.#studio?.refresh();
  }

  // ---- Websites ------------------------------------------------------------------------------------------------------

  #profileOf(siteKey: string): BusinessProfileView | undefined {
    return this._profiles.find((p) => p.assignments.some((a) => a.siteRootKey === siteKey));
  }

  async #useFor(site: Website, use: boolean): Promise<void> {
    const other = this.#profileOf(site.key);
    if (use && other && other.id !== this._profile?.id) {
      const body = this.#term("bpWebsiteReplaceBody", site.name, other.displayName, this._profile?.displayName ?? "");
      if (!(await this.#confirm(this.#term("bpWebsiteReplaceTitle"), body, this.#term("bpWebsiteUse")))) {
        this.requestUpdate();
        return;
      }
    }
    const existing = other?.assignments.find((a) => a.siteRootKey === site.key);
    const done = await this.#run(async (profile) => {
      if (use) {
        await assignBusinessProfileSite(
          profile.id,
          { siteRootKey: site.key, expectedExistingAssignmentRevision: existing?.revision ?? null },
          this.#auth,
        );
      } else if (existing) {
        await unassignBusinessProfileSite(existing.id, existing.revision, this.#auth);
      }
      // Only who uses the profile changed, so answers that are not saved yet stay.
      this._profiles = await fetchBusinessProfiles(this.#auth);
      const fresh = this._profiles.find((p) => p.id === profile.id);
      if (fresh) this._profile = { ...profile, assignments: fresh.assignments, revision: fresh.revision };
      this.#say("biSaved");
    });
    this.requestUpdate();
    if (done) void this.#studio?.refresh();
  }

  // ---- Languages -----------------------------------------------------------------------------------------------------

  async #saveLanguage({ culture, values }: ProfileLanguageSaveDetail): Promise<void> {
    const version = this._versions.find((v) => v.culture === culture);
    const documents = languageDocuments(version, values);
    await this.#run(async (profile) => {
      if (documents) {
        await upsertCultureOverride(profile.id, { culture, ...documents, expectedRevision: version?.revision ?? null }, this.#auth);
      } else if (version) {
        await deleteCultureOverride(version.id, version.revision, this.#auth);
      }
      this._versions = await fetchCultureOverrides(profile.id, this.#auth);
      this._languageForm?.close();
      this.#say("biSaved");
    });
  }

  async #resetLanguage(culture: string): Promise<void> {
    const version = this._versions.find((v) => v.culture === culture);
    if (!version) return;
    if (!(await this.#confirm(this.#term("bpLanguageResetTitle"), this.#term("bpLanguageResetBody"), this.#term("bpLanguageReset")))) return;
    await this.#run(async (profile) => {
      await deleteCultureOverride(version.id, version.revision, this.#auth);
      this._versions = await fetchCultureOverrides(profile.id, this.#auth);
      this._languageForm?.close();
      this.#say("biSaved");
    });
  }

  // ---- Child screens -------------------------------------------------------------------------------------------------

  #onChildNotice(detail: BiDiscoveryNotifyDetail | BiKnowledgeNotifyDetail | undefined): void {
    if (!detail) return;
    this._notice = undefined;
    if (detail.kind === "conflict") this._conflict = true;
    else if (detail.kind === "message") this._notice = detail.text ? { tone: "good", text: detail.text } : undefined;
    else this._notice = { tone: "bad", text: detail.text ?? this.#term(detail.kind === "forbidden" ? "biForbidden" : "biFailed") };
  }

  /** AI suggestions were added on the server, so the form must show them and know the new version of the profile. */
  async #onSuggestionsAdded(): Promise<void> {
    if (!this._profile) return;
    await this.#open(this._profile.id).catch((error) => this.#failed(error));
    void this.#studio?.refresh();
  }

  /** Opens a step, and brings the person to one answer when a path is given. */
  async #goTo(step: ProfileStepId, path?: string): Promise<void> {
    if (step !== this._step) {
      // AI adds its suggestions to the stored profile. Open answers would then clash with them, so they are saved first.
      if (step === "ai" && !(await this.#save())) return;
      if (this._languageForm?.dirty) {
        if (!(await this.#mayDiscard())) return;
        this._languageForm.close();
      }
      this._checked = new Set([...this._checked, this._step]);
      this._step = step;
      this._notice = undefined;
    }
    if (path) this._checked = new Set([...this._checked, step]);
    await this.updateComplete;
    if (!path) return this.scrollIntoView({ block: "start" });
    const fields = [...this.renderRoot.querySelectorAll<ContentStudioProfileFieldElement>("umbfy-content-studio-profile-field")];
    await fields.find((f) => f.field?.path === path)?.focusAnswer();
  }

  /** The two last steps are done on the overview itself. */
  #onStepGo({ id, path }: ProfileStepGoDetail): void {
    if (id === "use") void this.#setStatus("Active");
    else if (id === "website") this.renderRoot.querySelector("#websites")?.scrollIntoView({ block: "center" });
    else void this.#goTo(id, path);
  }

  // ---- Screen --------------------------------------------------------------------------------------------------------

  #steps(): NavStep[] {
    return [
      { id: "overview", title: this.#term("bpStepOverview") },
      ...(this.#showsAi ? [{ id: "ai" as const, title: this.#term("bpStepAi") }] : []),
      ...PROFILE_STEPS.map((step, index) => ({
        id: step.id,
        title: this.#term(step.title),
        number: index + 1,
        count: filledCount(this._draft, step),
      })),
      { id: "languages", number: PROFILE_STEPS.length + 1, title: this.#term("bpStepLanguages") },
      ...(this.studioSurface ? [] : [{ id: "knowledge" as const, title: this.#term("biTabKnowledge") }]),
    ];
  }

  get #showsAi(): boolean {
    return !this.#archived && (this._can.canRunBusinessDiscovery || this._can.canReviewBusinessSuggestions);
  }

  override render() {
    return html`<div class="page" data-testid=${this.studioSurface ? "cs-business-brand" : "cs-bi-legacy"}>
      ${pageHeader(this.#term("navBusinessBrand"), this.#term("bpIntro"), this.#renderPicker())}
      <umbfy-content-studio-plan topic="brand-voice"></umbfy-content-studio-plan>
      ${this.#renderNotices()} ${this.#renderBody()}
    </div>`;
  }

  #renderPicker() {
    if (!this._profiles.length) return nothing;
    return html`<div class="picker">
      ${this._profiles.length > 1
        ? html`<label>
            <span>${this.#term("bpProfile")}</span>
            <select
              @change=${async (e: Event) => {
                const select = e.target as HTMLSelectElement;
                const id = select.value;
                if (await this.#mayDiscard()) await this.#reload(id);
                else select.value = this._profile?.id ?? "";
              }}
            >
              ${selectOptions(
                this._profiles.map((p) => ({
                  name: p.status === "Archived" ? this.#term("bpProfileArchived", p.displayName) : p.displayName,
                  value: p.id,
                  selected: p.id === this._profile?.id,
                })),
              )}
            </select>
          </label>`
        : nothing}
      ${this._can.canManageBusinessProfiles
        ? html`<uui-button look="secondary" data-testid="cs-profile-new" label=${this.#term("bpNewProfile")} ?disabled=${this._busy} @click=${() => void this.#create()}></uui-button>`
        : nothing}
    </div>`;
  }

  #renderNotices() {
    if (this._conflict) {
      return html`<div class="callout bad" role="alert">
        <div>
          <strong>${this.#term("bpConflictTitle")}</strong>
          <p>${this.#term("bpConflictBody")}</p>
        </div>
        <uui-button look="primary" label=${this.#term("bpConflictReload")} @click=${() => void this.#reload(this._profile?.id)}></uui-button>
      </div>`;
    }
    // A step says it in the bar with the Save button, which stays in view.
    if (!this._notice || PROFILE_STEPS.some((s) => s.id === this._step)) return nothing;
    return html`<p class="callout ${this._notice.tone}" role=${this._notice.tone === "bad" ? "alert" : "status"}>
      ${this._notice.text}
    </p>`;
  }

  #renderBody() {
    if (this._loading && !this._profile) return html`<uui-loader aria-label=${this.#term("biLoading")}></uui-loader>`;
    if (this._error && !this._profile) {
      return html`<uui-box>
        <p role="alert">${this.localize.term(ERROR_TERMS[this._error])}</p>
        <uui-button look="secondary" label=${this.#term("biRetry")} @click=${() => void this.#reload()}></uui-button>
      </uui-box>`;
    }
    if (!this._profile) return this.#renderEmpty();
    return html`<div class="layout">
      ${this.#renderSteps()}
      <div class="content" data-testid=${`cs-profile-step-${this._step}`}>${this.#renderStep(this._profile)}</div>
    </div>`;
  }

  #renderEmpty() {
    return html`<uui-box>
      <div class="empty">
        <h2>${this.#term("bpEmptyTitle")}</h2>
        <p>${this.#term("bpEmptyBody")}</p>
        <ol>
          <li>${this.#term("bpEmptyStep1")}</li>
          <li>${this.#term("bpEmptyStep2")}</li>
          <li>${this.#term("bpEmptyStep3")}</li>
        </ol>
        ${this._can.canManageBusinessProfiles
          ? html`<uui-button
              look="primary"
              color="positive"
              data-testid="cs-profile-create"
              label=${this.#term("biCreate")}
              ?disabled=${this._busy}
              @click=${() => void this.#create()}
            ></uui-button>`
          : html`<p class="muted">${this.#term("bpEmptyNoRight")}</p>`}
      </div>
    </uui-box>`;
  }

  /** Every step of the profile up to the moment AI uses it, with what is still missing in each. */
  #rows(profile: BusinessProfileView): ProfileStepRow[] {
    const problems = this.#problems;
    const website = profile.assignments.length > 0;
    const active = profile.status === "Active";
    const languages = this._versions.length;
    return [
      ...PROFILE_STEPS.map((step) => {
        const status = stepStatus(step, this._draft, problems);
        return {
          id: step.id,
          title: step.title,
          about: `${step.title}About`,
          status,
          needed: step.id !== "facts",
          count: filledCount(this._draft, step),
          problems: problems.filter((p) => p.step === step.id && p.level !== "advice"),
        };
      }),
      {
        id: "languages" as const,
        title: "bpStepLanguages",
        about: "bpStepLanguagesAbout",
        status: languages ? ("done" as const) : ("optional" as const),
        notNeeded: this._languages.length < 2,
      },
      {
        id: "website" as const,
        title: "bpStepWebsite",
        about: "bpStepWebsiteAbout",
        status: website ? ("done" as const) : ("todo" as const),
        needed: true,
        hint: website ? undefined : "bpStepWebsiteMissing",
        action: website ? undefined : "bpChoose",
        locked: !this._can.canManageBusinessProfiles,
      },
      {
        id: "use" as const,
        title: "bpStepUse",
        about: "bpStepUseAbout",
        status: active ? ("done" as const) : ("todo" as const),
        needed: true,
        hint: active ? undefined : "bpStepUseMissing",
        action: active ? undefined : "bpDraftButton",
        locked: active || !this._can.canManageBusinessProfiles,
      },
    ];
  }

  /** Not only a colour: a tick, a sign or the number of the step, with words for a screen reader. */
  #renderMark(step: NavStep) {
    if (step.id === "ai") return html`<uui-icon name="icon-wand"></uui-icon>`;
    if (!step.number) return nothing;
    const form = PROFILE_STEPS.find((s) => s.id === step.id);
    const status = form ? stepStatus(form, this._draft, this.#problems) : this._versions.length ? "done" : "optional";
    if (status === "optional" || this.#archived) return html`<span class="mark">${step.number}</span>`;
    const icon = status === "done" ? "icon-check" : "icon-alert";
    const text = this.#term(status === "done" ? "bpStatusDone" : status === "todo" ? "bpStatusTodo" : "bpStatusProblem");
    return html`<span class="mark ${status}" title=${text}><uui-icon name=${icon} label=${text}></uui-icon></span>`;
  }

  #renderSteps() {
    return html`<nav aria-label=${this.#term("bpSteps")}>
      ${this.#steps().map(
        ({ id, title, number, count }) => html`<button
          type="button"
          class=${id === "ai" ? "ai" : ""}
          aria-current=${id === this._step ? "step" : "false"}
          data-testid=${`cs-profile-nav-${id}`}
          @click=${() => void this.#goTo(id)}
        >
          ${this.#renderMark({ id, title, number })}
          <span class="nav-title">${title}</span>
          ${count
            ? html`<span class="count ${count.filled ? "some" : ""}" title=${this.#term("bpCount", count.filled, count.total)}
                >${count.filled}/${count.total}</span
              >`
            : nothing}
        </button>`,
      )}
    </nav>`;
  }

  #renderStep(profile: BusinessProfileView) {
    if (this._step === "overview") return this.#renderOverview(profile);
    if (this._step === "languages") return this.#renderLanguages();
    if (this._step === "ai") return this.#renderAi(profile);
    if (this._step === "knowledge") return this.#renderKnowledge(profile);
    const step = PROFILE_STEPS.find((s) => s.id === this._step);
    return step ? this.#renderForm(step) : nothing;
  }

  #renderForm(step: ProfileFormStep) {
    const editable = this.#canEdit(step.id === "brand" || step.id === "tone" ? "brand" : "business");
    const problems = this.#problems;
    const number = PROFILE_STEPS.indexOf(step) + 1;
    return html`<uui-box>
        <div class="step-head" slot="headline">
          <span class="muted">${this.#term("bpStepNumber", number)}</span>
          <h2>${this.#term(step.title)}</h2>
        </div>
        <p class="intro">${this.#term(step.intro)}</p>
        ${editable
          ? html`<details class="compare" ?open=${filledCount(this.#saved, step).filled === 0}>
              <summary>${this.#term("bpCompareTitle")}</summary>
              <div>
                <figure>
                  <figcaption>${this.#term("bpCompareWithout")}</figcaption>
                  <blockquote>${this.#term(step.without)}</blockquote>
                </figure>
                <figure class="better">
                  <figcaption>${this.#term("bpCompareWith")}</figcaption>
                  <blockquote>${this.#term(step.with)}</blockquote>
                </figure>
              </div>
            </details>`
          : nothing}
        ${editable ? nothing : html`<p class="callout">${this.#term(this.#archived ? "bpArchivedHint" : "bpReadonlyHint")}</p>`}
        ${step.groups.map(
          (group) => html`<section>
            ${group.title ? html`<h3>${this.#term(group.title)}</h3>` : nothing}
            ${group.intro ? html`<p class="muted">${this.#term(group.intro)}</p>` : nothing}
            <div class="fields">${group.fields.map((field) => this.#renderField(step, field, problems, !editable))}</div>
          </section>`,
        )}
      </uui-box>
      ${this.#renderSaveBar(step.id)}`;
  }

  #renderField(step: ProfileFormStep, field: ProfileField, problems: ProfileProblem[], readonly: boolean) {
    return html`<umbfy-content-studio-profile-field
      .field=${field}
      .value=${readValue(this._draft, field.path)}
      .readonly=${readonly}
      .problems=${problems.filter((p) => p.path === field.path)}
      .checked=${this._checked.has(step.id)}
      @profile-field-change=${(e: CustomEvent<{ path: string; value: unknown }>) => {
        this._draft = writeValue(this._draft, e.detail.path, e.detail.value);
        this._notice = undefined;
      }}
    ></umbfy-content-studio-profile-field>`;
  }

  #renderSaveBar(current: ProfileStepId) {
    const order = this.#steps().filter((s) => s.id !== "ai");
    const next = order[order.findIndex((s) => s.id === current) + 1];
    const dirty = this.#formDirty;
    return html`<div class="save-bar">
      <span class="says ${this._notice?.tone ?? ""}" role=${this._notice?.tone === "bad" ? "alert" : "status"}
        >${this._notice?.text ?? this.#term(dirty ? "biUnsaved" : "bpAllSaved")}</span
      >
      <div class="buttons">
        ${dirty
          ? html`<uui-button look="secondary" label=${this.#term("bpUndo")} ?disabled=${this._busy} @click=${() => this.#undo()}></uui-button>`
          : nothing}
        ${next
          ? html`<uui-button
              look="secondary"
              label=${this.#term("bpNext", next.title)}
              ?disabled=${this._busy}
              @click=${() => void this.#goTo(next.id)}
            ></uui-button>`
          : nothing}
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-profile-save"
          label=${this.#term("bpSave")}
          ?disabled=${this._busy || !dirty}
          .state=${this._busy ? "waiting" : undefined}
          @click=${() => void this.#save()}
        ></uui-button>
      </div>
    </div>`;
  }

  #renderOverview(profile: BusinessProfileView) {
    const rows = this.#rows(profile);
    const open = rows.some((r) => r.status === "todo");
    return html`${this.#renderUse(profile, rows)}
      ${this.#showsAi && open && rows.some((r) => r.count && r.status === "todo")
        ? html`<div class="callout ai">
            <div>
              <strong>${this.#term("bpAiTitle")}</strong>
              <p>${this.#term("bpAiBody")}</p>
            </div>
            <uui-button look="secondary" label=${this.#term("bpAiStart")} @click=${() => void this.#goTo("ai")}></uui-button>
          </div>`
        : nothing}
      <uui-box headline=${this.#term("bpStepsTitle")}>
        <umbfy-content-studio-profile-step-list
          .rows=${rows}
          .readonly=${this.#archived}
          .busy=${this._busy}
          @profile-step-go=${(e: CustomEvent<ProfileStepGoDetail>) => this.#onStepGo(e.detail)}
        ></umbfy-content-studio-profile-step-list>
      </uui-box>
      ${this.#renderWebsites(profile)} ${this.#renderSettings(profile)} ${this.#nameChanged ? this.#renderSaveBar("overview") : nothing}`;
  }

  /** AI only reads a profile that is switched on and used by a website. Nobody can guess that, so it is said on top, with the next thing to do. */
  #renderUse(profile: BusinessProfileView, rows: ProfileStepRow[]) {
    if (profile.status === "Archived") return html`<p class="callout">${this.#term("bpArchivedHint")}</p>`;
    const active = profile.status === "Active";
    const website = profile.assignments.length > 0;
    const next = rows.find((r) => (r.status === "problem" || r.status === "todo") && !r.locked);
    const last = next?.id === "use";
    return html`<div class="callout ${active && website ? "good" : "warn"}">
      <div>
        <strong>${this.#term(!active ? "bpDraftTitle" : website ? "bpActiveTitle" : "bpNoWebsiteTitle")}</strong>
        <p>${this.#term(!active ? "bpDraftBody" : website ? "bpActiveBody" : "bpNoWebsiteBody")}</p>
      </div>
      ${next
        ? html`<uui-button
            look="primary"
            color=${last ? "positive" : "default"}
            data-testid=${last ? "cs-profile-activate" : "cs-profile-next"}
            label=${last ? this.#term("bpDraftButton") : this.#term("bpNextUp", this.#term(next.title))}
            ?disabled=${this._busy}
            @click=${() => this.#onStepGo({ id: next.id, path: next.problems?.[0]?.path })}
          ></uui-button>`
        : nothing}
    </div>`;
  }

  #renderWebsites(profile: BusinessProfileView) {
    const manage = this._can.canManageBusinessProfiles && !this.#archived;
    return html`<uui-box id="websites" headline=${this.#term("bpWebsitesTitle")}>
      <p class="intro">${this.#term("bpWebsitesIntro")}</p>
      ${this._websites.length
        ? html`<ul class="websites">
            ${this._websites.map((site) => {
              const owner = this.#profileOf(site.key);
              const mine = profile.assignments.some((a) => a.siteRootKey === site.key);
              return html`<li>
                <uui-toggle
                  label=${site.name}
                  .checked=${mine}
                  ?disabled=${!manage || this._busy}
                  @change=${(e: Event) => void this.#useFor(site, (e.target as HTMLInputElement).checked)}
                ></uui-toggle>
                <span class="muted"
                  >${mine
                    ? this.#term("bpWebsiteThis")
                    : owner
                      ? this.#term("bpWebsiteOther", owner.displayName)
                      : this.#term("bpWebsiteNone")}</span
                >
              </li>`;
            })}
          </ul>`
        : html`<p class="muted">${this.#term("bpWebsitesEmpty")}</p>`}
    </uui-box>`;
  }

  #renderSettings(profile: BusinessProfileView) {
    if (!this._can.canManageBusinessProfiles || this.#archived) return nothing;
    return html`<details>
      <summary>${this.#term("bpSettings")}</summary>
      <uui-box>
        <label class="setting">
          <span>
            <strong>${this.#term("bpProfileName")}</strong>
            <span class="muted">${this.#term("bpProfileNameHelp")}</span>
          </span>
          <uui-input
            label=${this.#term("bpProfileName")}
            maxlength="200"
            .value=${this._name}
            @input=${(e: Event) => (this._name = (e.target as HTMLInputElement).value)}
          ></uui-input>
        </label>
        ${profile.status === "Active"
          ? html`<div class="setting">
              <span>
                <strong>${this.#term("bpPause")}</strong>
                <span class="muted">${this.#term("bpPauseHelp")}</span>
              </span>
              <uui-button look="secondary" label=${this.#term("bpPause")} ?disabled=${this._busy} @click=${() => void this.#setStatus("Draft")}></uui-button>
            </div>`
          : nothing}
        <div class="setting">
          <span>
            <strong>${this.#term("bpArchive")}</strong>
            <span class="muted">${this.#term("bpArchiveHelp")}</span>
          </span>
          <uui-button
            look="secondary"
            color="danger"
            label=${this.#term("biArchive")}
            ?disabled=${this._busy || this.#dirty}
            @click=${() => void this.#archive()}
          ></uui-button>
        </div>
      </uui-box>
    </details>`;
  }

  #renderLanguages() {
    return html`<uui-box headline=${this.#term("bpStepLanguages")}>
      <p class="intro">${this.#term("bpLanguagesIntro")}</p>
      <umbfy-content-studio-profile-languages
        .documents=${this._draft}
        .versions=${this._versions}
        .languages=${this._languages}
        .readonly=${!this.#canEdit("business")}
        .busy=${this._busy}
        @profile-language-save=${(e: CustomEvent<ProfileLanguageSaveDetail>) => void this.#saveLanguage(e.detail)}
        @profile-language-reset=${(e: CustomEvent<{ culture: string }>) => void this.#resetLanguage(e.detail.culture)}
      ></umbfy-content-studio-profile-languages>
    </uui-box>`;
  }

  #renderAi(profile: BusinessProfileView) {
    const selected = profile.assignments.find((a) => a.siteRootKey === this._site?.key) ?? profile.assignments[0];
    if (!selected) {
      return html`<uui-box headline=${this.#term("bpStepAi")}>
        <p>${this.#term("bpAiNeedsWebsite")}</p>
        <uui-button look="primary" label=${this.#term("bpAiChooseWebsite")} @click=${() => void this.#goTo("overview")}></uui-button>
      </uui-box>`;
    }
    return html`<umbfy-content-studio-bi-discovery
      .profileId=${profile.id}
      .profileRevision=${profile.revision}
      .siteRootKey=${selected.siteRootKey}
      .siteName=${this._websites.find((w) => w.key === selected.siteRootKey)?.name ?? ""}
      .language=${this._languages.find((l) => l.isDefault)?.isoCode ?? ""}
      .canRun=${this._can.canRunBusinessDiscovery}
      .canReview=${this._can.canReviewBusinessSuggestions}
      .canRead=${this._can.canManageKnowledgeSources}
      @umbfy-bi-discovery-notify=${(e: CustomEvent<BiDiscoveryNotifyDetail>) => this.#onChildNotice(e.detail)}
      @umbfy-bi-discovery-applied=${() => void this.#onSuggestionsAdded()}
    ></umbfy-content-studio-bi-discovery>`;
  }

  #renderKnowledge(profile: BusinessProfileView) {
    return html`<umbfy-content-studio-bi-knowledge
      .profileId=${profile.id}
      .canManage=${this._can.canManageKnowledgeSources}
      .readonly=${this.#archived}
      .active=${true}
      .documentPickerAvailable=${true}
      .languages=${this._languages}
      .assignments=${profile.assignments}
      @umbfy-bi-knowledge-notify=${(e: CustomEvent<BiKnowledgeNotifyDetail>) => this.#onChildNotice(e.detail)}
    ></umbfy-content-studio-bi-knowledge>`;
  }

  static override styles = [
    contentStudioPageStyles,
    contentStudioSelectStyles,
    css`
      .picker {
        display: flex;
        flex-wrap: wrap;
        align-items: end;
        gap: var(--uui-size-space-3);
      }

      .picker label {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        min-width: 14rem;
        font-size: var(--uui-type-small-size);
        font-weight: 600;
      }

      .layout {
        display: grid;
        grid-template-columns: 15rem minmax(0, 1fr);
        align-items: start;
        gap: var(--uui-size-space-5);
      }

      nav {
        position: sticky;
        top: var(--uui-size-space-4);
        display: flex;
        flex-direction: column;
        gap: 2px;
      }

      nav button {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-2);
        padding: var(--uui-size-space-3) var(--uui-size-space-4);
        border: 0;
        border-radius: var(--uui-border-radius);
        background: none;
        color: var(--uui-color-text);
        font: inherit;
        text-align: left;
        cursor: pointer;
      }

      nav button .nav-title {
        flex: 1;
      }

      nav button:hover {
        background: var(--uui-color-surface-emphasis, #edecf5);
      }

      nav button[aria-current="step"] {
        background: var(--uui-color-current, #f5c1bc);
        color: var(--uui-color-current-contrast, #1b264f);
        font-weight: 700;
      }

      nav button.ai:not([aria-current="step"]) {
        color: var(--uui-color-interactive);
      }

      nav button:focus-visible,
      summary:focus-visible {
        outline: 2px solid var(--uui-color-focus);
        outline-offset: -2px;
      }

      .mark {
        display: inline-flex;
        flex: none;
        align-items: center;
        justify-content: center;
        width: 20px;
        height: 20px;
        border: 1px solid var(--uui-color-border-emphasis);
        border-radius: 50%;
        font-size: 11px;
        font-weight: 600;
      }

      .mark.done {
        border-color: var(--uui-color-positive);
        background: var(--uui-color-positive);
        color: var(--uui-color-positive-contrast);
      }

      .mark.todo,
      .mark.problem {
        border: 0;
        color: var(--uui-color-warning-standalone, #a17700);
        font-size: 16px;
      }

      .mark.problem {
        color: var(--uui-color-danger);
      }

      .step-head {
        display: flex;
        flex-direction: column;
        gap: 2px;
      }

      .compare {
        margin-bottom: var(--uui-size-space-4);
      }

      .compare summary {
        width: fit-content;
        color: var(--uui-color-interactive);
      }

      .compare > div {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(16rem, 1fr));
        gap: var(--uui-size-space-4);
        margin-top: var(--uui-size-space-2);
      }

      figure {
        margin: 0;
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
      }

      figure.better {
        border-color: var(--uui-color-positive);
      }

      figcaption {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
        font-weight: 600;
      }

      blockquote {
        margin: var(--uui-size-space-2) 0 0;
      }

      .count {
        color: var(--uui-color-text-alt);
        font-size: 12px;
        font-variant-numeric: tabular-nums;
        font-weight: 400;
      }

      .count.some {
        color: inherit;
        font-weight: 700;
      }

      @media (max-width: 1100px) {
        .layout {
          grid-template-columns: minmax(0, 1fr);
        }

        nav {
          position: static;
          flex-flow: row wrap;
        }

        nav button {
          padding: var(--uui-size-space-2) var(--uui-size-space-3);
          border: 1px solid var(--uui-color-border);
        }
      }

      .content {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
        min-width: 0;
      }

      .intro {
        max-width: 48rem;
        margin: 0 0 var(--uui-size-space-4);
      }

      .muted {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      p.muted {
        max-width: 48rem;
        margin: var(--uui-size-space-1) 0 0;
      }

      h2,
      h3 {
        margin: 0;
        font-size: var(--uui-type-h5-size);
      }

      section + section {
        margin-top: var(--uui-size-space-5);
        padding-top: var(--uui-size-space-5);
        border-top: 1px solid var(--uui-color-divider-standalone);
      }

      .fields > * + * {
        border-top: 1px solid var(--uui-color-divider);
      }

      .callout {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-4);
        margin: 0;
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        border: 1px solid var(--uui-color-border);
        border-left-width: 4px;
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        white-space: pre-line;
      }

      .callout > div {
        flex: 1 1 20rem;
        white-space: normal;
      }

      .callout p {
        margin: var(--uui-size-space-1) 0 0;
        color: var(--uui-color-text-alt);
      }

      .callout.good {
        border-left-color: var(--uui-color-positive);
      }

      .callout.warn {
        border-left-color: var(--uui-color-warning-standalone, #a17700);
      }

      .callout.bad {
        border-left-color: var(--uui-color-danger);
      }

      .callout.ai {
        border-left-color: var(--uui-color-interactive);
      }

      .websites {
        margin: var(--uui-size-space-4) 0 0;
        padding: 0;
        list-style: none;
      }

      .websites li {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-3) 0;
        border-top: 1px solid var(--uui-color-divider);
      }

      .websites li {
        justify-content: space-between;
      }

      summary {
        padding: var(--uui-size-space-2) 0;
        font-weight: 600;
        cursor: pointer;
      }

      details uui-box {
        margin-top: var(--uui-size-space-3);
      }

      .setting {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3) var(--uui-size-space-5);
      }

      .setting + .setting {
        margin-top: var(--uui-size-space-4);
        padding-top: var(--uui-size-space-4);
        border-top: 1px solid var(--uui-color-divider);
      }

      .setting > span {
        flex: 1 1 18rem;
      }

      .setting .muted {
        display: block;
      }

      .setting uui-input {
        flex: 0 1 20rem;
      }

      .save-bar {
        position: sticky;
        bottom: 0;
        z-index: 1;
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--uui-size-space-3);
        padding: var(--uui-size-space-3) var(--uui-size-space-5);
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-surface);
        box-shadow: var(--uui-shadow-depth-1);
      }

      .says {
        flex: 1 1 14rem;
        font-size: var(--uui-type-small-size);
        white-space: pre-line;
      }

      .says.bad {
        color: var(--uui-color-danger);
        font-weight: 600;
      }

      .buttons {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .empty {
        max-width: 42rem;
      }

      .empty ol {
        margin: var(--uui-size-space-4) 0 var(--uui-size-space-5);
        padding-left: 1.2rem;
        line-height: 1.8;
      }
    `,
  ];
}

export default ContentStudioBusinessIntelligenceElement;
export { ContentStudioBusinessIntelligenceElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-business-intelligence": ContentStudioBusinessIntelligenceElement;
  }
}
