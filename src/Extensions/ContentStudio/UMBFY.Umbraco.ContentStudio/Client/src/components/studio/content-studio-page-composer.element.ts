import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { CONTENT_STUDIO_AI_CONNECTORS_HREF, CONTENT_STUDIO_SECTION_PATH } from "../../constants.js";
import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchAiChoices, type AiChoices, type AiJobModel } from "../../api/content-studio-ai-models.api.js";
import {
  fetchScopedComponentIntelligence,
  type ScopedComponentIntelligenceCatalogue,
} from "../../api/content-studio-component-intelligence.api.js";
import {
  approvePagePlan,
  cancelPagePlanJob,
  estimatePagePlan,
  fetchPagePlan,
  fetchPagePlanCapabilities,
  startPagePlan,
  validatePagePlanEdit,
  type PagePlanCapabilities,
  type PagePlanDocument,
  type PagePlanEstimateRequest,
  type PagePlanSection,
  type PagePlanView,
} from "../../api/content-studio-page-plans.api.js";
import { createJobIdempotencyKey, type GenerationJobView } from "../../api/content-studio-jobs.api.js";
import { pollGenerationJobUntilTerminal } from "../../api/job-polling.js";
import {
  formatContentStudioValidationError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "../../api/content-studio-http.js";
import {
  CONTENT_STUDIO_STUDIO_CONTEXT,
  type ContentStudioStudioContext,
  type StudioSnapshot,
} from "../../context/content-studio-studio.context.js";
import { resolveDocumentLabels } from "../../api/content-studio-entity-labels.js";
import { defaultModel, modelsFor, noModelTerm } from "./ai-model-choice.js";
import "./content-studio-ai-model-select.element.js";
import { EMPTY_GUID } from "./content-studio-ai-workspace.helpers.js";
import { normalizeBusinessProfileStatus } from "./studio-ai-eligibility.js";
import { DestinationRequestGate, studioScopeKey } from "./studio-destination.shared.js";
import "./content-studio-page-content.element.js";
import { contentStudioPageStyles, pageHeader } from "../../ui/page.js";
import { contentStudioSelectStyles, selectOptions } from "../../ui/select.js";
import "../plan/content-studio-plan.element.js";

const ERROR_TERMS: Record<ContentStudioRequestErrorKind, string> = {
  unauthorized: "contentStudio_statusUnauthorized",
  forbidden: "contentStudio_statusForbidden",
  failed: "contentStudio_statusFailed",
};

/** Only an active profile may be sent to AI, so the choice is not offered for any other. */
function hasActiveProfile(snap: StudioSnapshot): boolean {
  return normalizeBusinessProfileStatus(snap.assignedProfile?.status) === "Active";
}

/** One wording for each state a reviewer can meet. */
function planStateTerm(state: string): string {
  if (state === "approved") return "contentStudio_pageComposerStateApproved";
  return state === "stale" ? "contentStudio_pageComposerStateStale" : "contentStudio_pageComposerStateReview";
}

@customElement("umbfy-content-studio-page-composer")
export class ContentStudioPageComposerElement extends UmbLitElement {
  /** Opens an existing plan, without the form to start a new one. */
  @property({ attribute: false })
  proposalId = "";

  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _pageName = "";

  @state()
  private _objective = "";

  @state()
  private _audience = "";

  @state()
  private _brief = "";

  @state()
  private _parentOrDocumentKey = "";

  @state()
  private _parentOrDocumentName = "";

  @state()
  private _documentTypeKey = "";

  @state()
  private _propertyTypeKey = "";

  @state()
  private _model?: AiJobModel;

  @state()
  private _includeBusinessContext = false;

  @state()
  private _choices?: AiChoices;

  @state()
  private _scoped?: ScopedComponentIntelligenceCatalogue;

  /** Kept apart from the catalogue, so another page type can be chosen after one is refused. */
  @state()
  private _documentTypeChoices: ScopedComponentIntelligenceCatalogue["allowedChildDocumentTypes"] = [];

  @state()
  private _compositionChoices: ScopedComponentIntelligenceCatalogue["compositionProperties"] = [];

  @state()
  private _capabilities?: PagePlanCapabilities;

  @state()
  private _busy = false;

  @state()
  private _cancelling = false;

  @state()
  private _error?: string;

  @state()
  private _errorKind?: ContentStudioRequestErrorKind;

  @state()
  private _job?: GenerationJobView;

  @state()
  private _planView?: PagePlanView;

  @state()
  private _pendingEstimate?: { estimatedUsage: number; requiresConfirmation: boolean; confirmationBound: string };

  @state()
  private _estimateConfirmed = false;

  private _pendingRequest?: PagePlanEstimateRequest;
  #confirmationEpoch = 0;

  #studio?: ContentStudioStudioContext;
  #gate = new DestinationRequestGate();
  #lastScopeKey = "";

  override connectedCallback() {
    super.connectedCallback();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      this.#studio = ctx;
      if (!ctx) return;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        if (snapshot.loading || this.proposalId) return;
        const scopeKey = studioScopeKey(snapshot);
        if (scopeKey !== this.#lastScopeKey) {
          this.#gate.abort();
          this.#lastScopeKey = scopeKey;
          this._busy = false;
          this._cancelling = false;
          this._scoped = undefined;
          this._documentTypeChoices = [];
          this._compositionChoices = [];
          this._choices = undefined;
          this._model = undefined;
          this._planView = undefined;
          this._job = undefined;
          this._error = undefined;
          // Most new pages sit directly under the website, so start there. Another page can be chosen.
          this._parentOrDocumentKey = snapshot.selectedSiteRootKey ?? "";
          this._parentOrDocumentName =
            snapshot.websites.find((website) => website.key === snapshot.selectedSiteRootKey)?.name ?? "";
          this._documentTypeKey = "";
          this._propertyTypeKey = "";
          this.#invalidatePendingConfirmation();
          void this.#bootstrap();
        } else if (!this._busy && !this._choices && snapshot.selectedSiteRootKey) {
          void this.#bootstrap();
        }
      });
    });
  }

  protected override willUpdate(changed: PropertyValues<this>) {
    if (changed.has("proposalId") && this.proposalId) void this.#open(this.proposalId);
  }

  /** Brings the next thing to do into view, because it appears below a long form. */
  protected override updated(changed: PropertyValues<this>) {
    const before = (changed as Map<PropertyKey, unknown>).get("_planView") as PagePlanView | undefined;
    if (!(changed as Map<PropertyKey, unknown>).has("_planView") || !this._planView || this.proposalId) return;
    const approved = this._planView.plan?.lifecycleState === "approved";
    if (before && (before.plan?.lifecycleState === "approved") === approved) return;
    this.renderRoot
      .querySelector(approved ? "umbfy-content-studio-page-content" : '[data-testid="cs-page-composer-plan"]')
      ?.scrollIntoView({ block: "start" });
  }

  async #open(proposalId: string) {
    const req = this.#gate.begin();
    this._busy = true;
    this._error = undefined;
    this._errorKind = undefined;
    this._planView = undefined;
    try {
      const view = await fetchPagePlan(proposalId, () => this.#authConfig(), req.signal);
      if (req.isCurrent()) this._planView = view;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._errorKind = requestErrorKind(error);
      this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  #invalidatePendingConfirmation() {
    this._pendingEstimate = undefined;
    this._pendingRequest = undefined;
    this._estimateConfirmed = false;
    this.#confirmationEpoch++;
  }

  override disconnectedCallback() {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return {
      token: () => auth.getLatestToken(),
      credentials: "include",
    };
  }

  async #bootstrap() {
    const snap = this._snapshot;
    if (!snap?.selectedSiteRootKey) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busy = true;
    try {
      const [choices, capabilities] = await Promise.all([
        fetchAiChoices(snap.selectedSiteRootKey, () => this.#authConfig(), req.signal),
        fetchPagePlanCapabilities(() => this.#authConfig(), req.signal),
      ]);
      if (!req.isCurrent()) return;
      this._choices = choices;
      this._model = defaultModel(choices, "page");
      this._capabilities = capabilities;
      await this.#refreshScoped(req);
    } catch (error) {
      if (!req.isCurrent()) return;
      this._errorKind = requestErrorKind(error);
      this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  async #pickParentOrDocument() {
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busy = true;
    try {
      const { UMB_DOCUMENT_PICKER_MODAL } = await import("@umbraco-cms/backoffice/document");
      const value = await umbOpenModal(this, UMB_DOCUMENT_PICKER_MODAL, {
        data: { multiple: false },
      });
      if (!req.isCurrent()) return;
      const selection = (value as { selection?: string[] } | undefined)?.selection?.filter(Boolean) ?? [];
      const key = selection[0] ?? "";
      if (key === this._parentOrDocumentKey) return;
      this._parentOrDocumentKey = key;
      this._parentOrDocumentName = "";
      this._scoped = undefined;
      this._documentTypeChoices = [];
      this._compositionChoices = [];
      this._job = undefined;
      this._planView = undefined;
      this.#invalidatePendingConfirmation();
      this._documentTypeKey = "";
      this._propertyTypeKey = "";
      if (key) {
        const labels = await resolveDocumentLabels([key], () => this.#authConfig(), req.signal);
        if (!req.isCurrent()) return;
        this._parentOrDocumentName = labels[key]?.name ?? key.substring(0, 8);
      }
      await this.#refreshScoped(req);
    } catch (error) {
      if (req.isCurrent() && error instanceof Error)
        this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  async #reloadScope() {
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busy = true;
    this._scoped = undefined;
    this._planView = undefined;
    this._job = undefined;
    this._error = undefined;
    try {
      await this.#refreshScoped(req);
    } catch (error) {
      if (req.isCurrent())
        this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  async #refreshScoped(req: ReturnType<DestinationRequestGate["begin"]>) {
    const snap = this._snapshot;
    if (!snap?.selectedSiteRootKey) {
      this._scoped = undefined;
      return;
    }
    const scoped = await fetchScopedComponentIntelligence(
      {
        siteRootKey: snap.selectedSiteRootKey,
        culture: snap.selectedCulture || undefined,
        parentDocumentKey: this._parentOrDocumentKey || undefined,
        targetDocumentTypeKey: this._documentTypeKey || undefined,
        targetPropertyTypeKey: this._propertyTypeKey || undefined,
      },
      () => this.#authConfig(),
      req.signal,
    );
    if (!req.isCurrent()) return;
    this._scoped = scoped;
    this._documentTypeChoices = scoped.allowedChildDocumentTypes ?? [];
    // A property-scoped catalogue must not collapse the property picker to one option.
    if (!this._propertyTypeKey) this._compositionChoices = scoped.compositionProperties ?? [];
    if (!this._documentTypeKey && scoped.allowedChildDocumentTypes?.length) {
      this._documentTypeKey = scoped.allowedChildDocumentTypes[0]?.key ?? "";
      if (this._documentTypeKey) {
        await this.#refreshScoped(req);
        return;
      }
    }
    if (!this._propertyTypeKey && scoped.compositionProperties?.length) {
      this._propertyTypeKey = scoped.compositionProperties[0]?.propertyTypeKey ?? "";
      if (this._propertyTypeKey) await this.#refreshScoped(req);
    }
  }

  async #generate(options?: { useConfirmedEstimate?: boolean }) {
    const snap = this._snapshot;
    if (!snap?.selectedSiteRootKey || !this._model || !this._documentTypeKey) return;
    this._busy = true;
    this._error = undefined;
    this._errorKind = undefined;
    this._planView = undefined;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    try {
      await this.#refreshScoped(req);
      if (!req.isCurrent()) return;
      const estimateBody: PagePlanEstimateRequest = {
        pageName: this._pageName.trim() || undefined,
        schemaFingerprint: this._scoped?.schemaFingerprint,
        siteRootKey: snap.selectedSiteRootKey,
        culture: snap.selectedCulture || undefined,
        intentKind: "new-page",
        parentDocumentKey: this._parentOrDocumentKey || undefined,
        targetDocumentTypeKey: this._documentTypeKey,
        targetPropertyTypeKey: this._propertyTypeKey || undefined,
        providerConnectionId: this._model.connectionId,
        modelId: this._model.modelId,
        includeBusinessContext: this._includeBusinessContext && hasActiveProfile(snap),
        brief: this._brief.trim() || undefined,
        pageObjective: this._objective.trim() || undefined,
        targetAudience: this._audience.trim() || undefined,
      };

      // A confirmed estimate must apply to the exact immutable request snapshot.
      const epoch = this.#confirmationEpoch;
      let estimate = options?.useConfirmedEstimate ? this._pendingEstimate : undefined;
      let submittedRequest: PagePlanEstimateRequest = Object.freeze({ ...estimateBody });
      if (options?.useConfirmedEstimate) {
        if (!estimate || !this._pendingRequest || JSON.stringify(this._pendingRequest) !== JSON.stringify(estimateBody)) {
          this.#invalidatePendingConfirmation();
          throw new Error("Page plan inputs changed. Request and confirm a fresh estimate.");
        }
        submittedRequest = this._pendingRequest;
      }
      if (!estimate) {
        estimate = await estimatePagePlan(submittedRequest, () => this.#authConfig(), req.signal);
        if (!req.isCurrent() || epoch !== this.#confirmationEpoch) return;
        this._pendingEstimate = estimate;
        this._pendingRequest = submittedRequest;
        this._estimateConfirmed = false;
        if (estimate.requiresConfirmation) {
          this._busy = false;
          return;
        }
      } else if (estimate.requiresConfirmation && !this._estimateConfirmed) {
        this._busy = false;
        return;
      }

      if (epoch !== this.#confirmationEpoch) return;
      const job = await startPagePlan(
        {
          ...submittedRequest,
          idempotencyKey: createJobIdempotencyKey(),
          confirmationBound: estimate.requiresConfirmation ? estimate.confirmationBound : undefined,
        },
        () => this.#authConfig(),
        req.signal,
      );
      if (!req.isCurrent()) return;
      this._job = job;
      this.#invalidatePendingConfirmation();
      const terminal = await pollGenerationJobUntilTerminal(
        () => this.#authConfig(),
        job.id,
        { signal: req.signal, onUpdate: (update) => { if (req.isCurrent()) this._job = update; } },
      );
      if (!req.isCurrent()) return;
      this._job = terminal;
      if (terminal.proposalId && terminal.proposalId !== EMPTY_GUID) {
        const view = await fetchPagePlan(terminal.proposalId, () => this.#authConfig(), req.signal);
        if (req.isCurrent()) this._planView = view;
      } else if (terminal.failureMessage) {
        this._error = terminal.failureMessage;
      }
    } catch (error) {
      if (!req.isCurrent()) return;
      this._errorKind = requestErrorKind(error);
      this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  async #cancel() {
    if (!this._job?.id || this._cancelling) return;
    const id = this._job.id;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busy = true;
    this._cancelling = true;
    try {
      const job = await cancelPagePlanJob(id, () => this.#authConfig(), req.signal);
      if (!req.isCurrent()) return;
      this._job = job;
      const terminal = await pollGenerationJobUntilTerminal(
        () => this.#authConfig(), id,
        { signal: req.signal, onUpdate: (update) => { if (req.isCurrent()) this._job = update; } },
      );
      if (!req.isCurrent()) return;
      this._job = terminal;
      // A job may complete before the cancellation request wins. Show only its authorized current-scope proposal.
      if (terminal.proposalId && terminal.proposalId !== EMPTY_GUID) {
        const view = await fetchPagePlan(terminal.proposalId, () => this.#authConfig(), req.signal);
        if (req.isCurrent()) this._planView = view;
      }
    } catch (error) {
      if (req.isCurrent())
        this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) {
        this._busy = false;
        this._cancelling = false;
      }
    }
  }

  async #removeSection(clientTempId: string) {
    const plan = this._planView?.plan;
    if (!plan || !this._planView) return;
    const sections = plan.sections
      .filter((s) => s.clientTempId !== clientTempId)
      .map((s, index) => ({ ...s, sortOrder: index }));
    await this.#persistEdit(sections);
  }

  async #moveSection(clientTempId: string, delta: number) {
    const plan = this._planView?.plan;
    if (!plan || !this._planView) return;
    const sections = [...plan.sections].sort((a, b) => a.sortOrder - b.sortOrder);
    const index = sections.findIndex((s) => s.clientTempId === clientTempId);
    const target = index + delta;
    if (index < 0 || target < 0 || target >= sections.length) return;
    const swap = sections[index]!;
    sections[index] = sections[target]!;
    sections[target] = swap;
    await this.#persistEdit(sections.map((s, i) => ({ ...s, sortOrder: i })));
  }

  async #persistEdit(sections: PagePlanSection[]) {
    const current = this._planView;
    if (!current || this._busy) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busy = true;
    this._error = undefined;
    try {
      const view = await validatePagePlanEdit(
        current.proposalId, sections, current.proposalRevision,
        () => this.#authConfig(), req.signal,
      );
      if (req.isCurrent()) this._planView = view;
    } catch (error) {
      if (req.isCurrent())
        this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_pageComposerEditFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  async #approve() {
    const current = this._planView;
    if (!current || this._busy) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    this._busy = true;
    this._error = undefined;
    try {
      const view = await approvePagePlan(
        current.proposalId, current.proposalRevision,
        () => this.#authConfig(), req.signal,
      );
      if (req.isCurrent()) this._planView = view;
    } catch (error) {
      if (req.isCurrent())
        this._error = formatContentStudioValidationError(error, this.localize.term("contentStudio_pageComposerApproveFailed"));
    } finally {
      if (this.#gate.currentSeq === req.seq) this._busy = false;
    }
  }

  #renderContextPreview(scoped?: ScopedComponentIntelligenceCatalogue) {
    if (!scoped) return nothing;
    return html`
      <div class="preview" data-testid="cs-page-composer-context">
        <p>
          <strong>${this.localize.term("contentStudio_pageComposerComponents")}:</strong>
          ${scoped.allowedComponents.filter((block) => block.aiMayUse !== false).length}
        </p>
      </div>
    `;
  }

  #renderSections(plan: PagePlanDocument) {
    const sections = [...plan.sections].sort((a, b) => a.sortOrder - b.sortOrder);
    return html`
      <div class="sections" data-testid="cs-page-composer-sections">
        ${sections.map(
          (section, index) => html`
            <uui-box
              class="section-card"
              data-testid=${`cs-page-composer-section-${section.clientTempId}`}
              headline=${section.contentElementTypeName || section.purpose}
            >
              <p>${section.purpose}</p>
              <p class="muted">${section.selectionRationale || ""}</p>
              ${section.unresolvedRequirements?.length
                ? html`<ul class="warnings">
                    ${section.unresolvedRequirements.map((r) => html`<li>${r}</li>`)}
                  </ul>`
                : nothing}
              <div class="section-actions">
                <uui-button
                  look="secondary"
                  data-testid="cs-page-composer-section-up"
                  label=${this.localize.term("contentStudio_pageComposerMoveUp")}
                  ?disabled=${index === 0}
                  @click=${() => void this.#moveSection(section.clientTempId, -1)}
                  >↑</uui-button
                >
                <uui-button
                  look="secondary"
                  data-testid="cs-page-composer-section-down"
                  label=${this.localize.term("contentStudio_pageComposerMoveDown")}
                  ?disabled=${index === sections.length - 1}
                  @click=${() => void this.#moveSection(section.clientTempId, 1)}
                  >↓</uui-button
                >
                <uui-button
                  look="secondary"
                  color="danger"
                  data-testid="cs-page-composer-section-remove"
                  ?disabled=${this._busy}
                  @click=${() => void this.#removeSection(section.clientTempId)}
                  >${this.localize.term("contentStudio_pageComposerRemoveSection")}</uui-button
                >
              </div>
            </uui-box>
          `,
        )}
      </div>
    `;
  }

  /** Progress, errors and the plan itself: the same for a new plan and for one that is opened again. */
  #renderResult() {
    return html`
        ${this._busy ? html`<uui-loader data-testid="cs-page-composer-progress"></uui-loader>` : nothing}
        ${this._error
          ? html`<uui-box data-testid="cs-page-composer-error">
              <p role="alert">
                ${this._errorKind ? this.localize.term(ERROR_TERMS[this._errorKind]) : this._error}
              </p>
              ${this._errorKind ? html`<p class="muted">${this._error}</p>` : nothing}
            </uui-box>`
          : nothing}

        ${this._planView?.plan
          ? html`
              <uui-box
                headline=${this.localize.term("contentStudio_pageComposerPlan")}
                data-testid="cs-page-composer-plan"
              >
                <p>
                  <strong>${this.localize.term("contentStudio_pageComposerLifecycle")}:</strong>
                  ${this.localize.term(planStateTerm(this._planView.plan.lifecycleState))}
                </p>
                <p>${this._planView.plan.pageObjective}</p>
                <p class="muted">${this._planView.plan.seoIntent}</p>
                ${this._planView.plan.unresolvedRequirements?.length
                  ? html`<details data-testid="cs-page-composer-unresolved">
                      <summary>${this.localize.term("contentStudio_pageComposerOpenPoints")} (${this._planView.plan.unresolvedRequirements.length})</summary>
                      <ul class="warnings">
                        ${this._planView.plan.unresolvedRequirements.map((r) => html`<li>${r}</li>`)}
                      </ul>
                    </details>`
                  : nothing}
                ${this._planView.plan.validationWarnings?.length
                  ? html`<ul class="warnings" data-testid="cs-page-composer-warnings">
                      ${this._planView.plan.validationWarnings.map((w) => html`<li>${w}</li>`)}
                    </ul>`
                  : nothing}
                ${this._planView.plan.lifecycleState === "approved"
                  ? html`<details>
                      <summary>
                        ${this.localize.term("contentStudio_pageComposerSections")} (${this._planView.plan.sections.length})
                      </summary>
                      ${this.#renderSections(this._planView.plan)}
                    </details>`
                  : this.#renderSections(this._planView.plan)}
                ${this._planView.plan.lifecycleState === "approved"
                  ? nothing
                  : html`<p class="muted" data-testid="cs-page-composer-no-write">
                        ${this.localize.term("contentStudio_pageComposerNoContentWrite")}
                      </p>
                      <div class="actions">
                        <uui-button
                          look="primary"
                          data-testid="cs-page-composer-approve"
                          ?disabled=${this._busy}
                          @click=${() => void this.#approve()}
                          >${this.localize.term("contentStudio_pageComposerApprove")}</uui-button
                        >
                      </div>`}
              </uui-box>
              ${this._planView.plan.lifecycleState === "approved"
                ? html`<umbfy-content-studio-page-content
                    .planProposalId=${this._planView.proposalId}
                    .planRevision=${this._planView.proposalRevision}
                  ></umbfy-content-studio-page-content>`
                : nothing}
            `
          : nothing}
    `;
  }

  override render() {
    if (this.proposalId) return html`<div class="page" data-testid="cs-page-composer">${this.#renderResult()}</div>`;
    const snap = this._snapshot;
    if (!snap?.selectedSiteRootKey) {
      return html`<uui-box data-testid="cs-page-composer">
        <p>${this.localize.term("contentStudio_aiWorkspaceNeedsWebsite")}</p>
      </uui-box>`;
    }

    const docTypeOptions = this._documentTypeChoices.map((d) => ({
      name: d.name,
      value: d.key,
      selected: d.key === this._documentTypeKey,
    }));
    const propertyOptions = this._compositionChoices.map((p) => ({
      name: p.propertyName || p.propertyAlias,
      value: p.propertyTypeKey,
      selected: p.propertyTypeKey === this._propertyTypeKey,
    }));

    const header = pageHeader(
      this.localize.term("contentStudio_pageComposerTitle"),
      this.localize.term("contentStudio_pageComposerTagline"),
    );
    if (this._capabilities && this._choices && !this._model) {
      return html`
        <div class="page" data-testid="cs-page-composer">
          ${header}
          <uui-box data-testid="cs-page-composer-needs-ai">
            ${this._choices.blocked === "consent"
              ? html`<p>${this.localize.term(noModelTerm(this._choices))}</p>
                  <uui-button
                    look="primary"
                    href=${CONTENT_STUDIO_AI_CONNECTORS_HREF}
                    label=${this.localize.term("contentStudio_aiOpenConnectors")}
                  ></uui-button>`
              : html`<p>${this.localize.term("contentStudio_pageComposerNeedsAi")}</p>
                  <uui-button look="primary" color="positive" href=${`${CONTENT_STUDIO_SECTION_PATH}/view/onboarding`}
                    >${this.localize.term("contentStudio_studioConnectAi")}</uui-button
                  >`}
          </uui-box>
        </div>
      `;
    }

    return html`
      <div class="page" data-testid="cs-page-composer">
        ${header}
        <umbfy-content-studio-plan topic="pages"></umbfy-content-studio-plan>

        <uui-box headline=${this.localize.term("contentStudio_pageComposerBrief")}>
          <uui-form-layout-item>
            <uui-label slot="label" for="cs-pc-name">${this.localize.term("contentStudio_pageComposerPageName")}</uui-label>
            <uui-input
              id="cs-pc-name"
              data-testid="cs-page-composer-page-name"
              ?disabled=${this._busy}
              .value=${this._pageName}
              @input=${(e: Event) => {
                this._pageName = (e.target as HTMLInputElement).value;
                this.#invalidatePendingConfirmation();
              }}
            ></uui-input>
          </uui-form-layout-item>

          <uui-form-layout-item>
            <uui-label slot="label" for="cs-pc-objective">${this.localize.term("contentStudio_pageComposerObjective")}</uui-label>
            <uui-textarea
              id="cs-pc-objective"
              data-testid="cs-page-composer-objective"
              ?disabled=${this._busy}
              .value=${this._objective}
              @input=${(e: Event) => {
                this._objective = (e.target as HTMLTextAreaElement).value;
                this.#invalidatePendingConfirmation();
              }}
            ></uui-textarea>
          </uui-form-layout-item>

          <uui-form-layout-item>
            <uui-label slot="label" for="cs-pc-brief">${this.localize.term("contentStudio_pageComposerBriefLabel")}</uui-label>
            <uui-textarea
              id="cs-pc-brief"
              data-testid="cs-page-composer-brief"
              ?disabled=${this._busy}
              rows="5"
              .value=${this._brief}
              @input=${(e: Event) => {
                this._brief = (e.target as HTMLTextAreaElement).value;
                this.#invalidatePendingConfirmation();
              }}
            ></uui-textarea>
          </uui-form-layout-item>

          <uui-form-layout-item>
            <uui-label slot="label" for="cs-pc-audience">${this.localize.term("contentStudio_pageComposerAudience")}</uui-label>
            <uui-input
              id="cs-pc-audience"
              data-testid="cs-page-composer-audience"
              ?disabled=${this._busy}
              .value=${this._audience}
              @input=${(e: Event) => {
                this._audience = (e.target as HTMLInputElement).value;
                this.#invalidatePendingConfirmation();
              }}
            ></uui-input>
          </uui-form-layout-item>
        </uui-box>

        <uui-box headline=${this.localize.term("contentStudio_pageComposerPlace")}>
          <uui-form-layout-item>
            <uui-label slot="label">${this.localize.term("contentStudio_pageComposerParent")}</uui-label>
            <div class="place">
              <strong data-testid="cs-page-composer-document-key"
                >${this._parentOrDocumentName || this._parentOrDocumentKey || "—"}</strong
              >
              <uui-button
                look="secondary"
                compact
                data-testid="cs-page-composer-pick-document"
                ?disabled=${this._busy}
                @click=${() => void this.#pickParentOrDocument()}
                >${this.localize.term("contentStudio_pageComposerPickDocument")}</uui-button
              >
            </div>
          </uui-form-layout-item>

          ${docTypeOptions.length
            ? html`<uui-form-layout-item>
                <uui-label slot="label" for="cs-pc-doctype">${this.localize.term("contentStudio_pageComposerDocumentType")}</uui-label>
                <select
                  id="cs-pc-doctype"
                  data-testid="cs-page-composer-doctype"
                  ?disabled=${this._busy}
                  @change=${(e: Event) => {
                    this._documentTypeKey = (e.target as HTMLSelectElement).value;
                    this._propertyTypeKey = "";
                    this._compositionChoices = [];
                    this.#invalidatePendingConfirmation();
                    void this.#reloadScope();
                  }}
                >${selectOptions(docTypeOptions)}</select>
              </uui-form-layout-item>`
            : html`<p class="muted" data-testid="cs-page-composer-needs-parent">
                ${this.localize.term(
                  this._parentOrDocumentKey && !this._busy
                    ? "contentStudio_pageComposerNoChildTypes"
                    : "contentStudio_pageComposerNeedsParent",
                )}
              </p>`}

          ${propertyOptions.length > 1
            ? html`<uui-form-layout-item>
                <uui-label slot="label" for="cs-pc-property">${this.localize.term("contentStudio_pageComposerProperty")}</uui-label>
                <select
                  id="cs-pc-property"
                  data-testid="cs-page-composer-property"
                  ?disabled=${this._busy}
                  @change=${(e: Event) => {
                    this._propertyTypeKey = (e.target as HTMLSelectElement).value;
                    this.#invalidatePendingConfirmation();
                    void this.#reloadScope();
                  }}
                >${selectOptions(propertyOptions)}</select>
              </uui-form-layout-item>`
            : nothing}

          <umbfy-content-studio-ai-model-select
            .models=${modelsFor(this._choices, "page")}
            .order=${this._choices?.tasks.page ?? []}
            .value=${this._model}
            ?disabled=${this._busy}
            @umbfy-ai-model-change=${(e: CustomEvent<AiJobModel>) => {
              this._model = e.detail;
              this.#invalidatePendingConfirmation();
            }}
          ></umbfy-content-studio-ai-model-select>

          ${hasActiveProfile(snap)
            ? html`<uui-form-layout-item>
                <uui-checkbox
                  data-testid="cs-page-composer-business-context"
                  ?disabled=${this._busy}
                  .checked=${this._includeBusinessContext}
                  @change=${(e: Event) => {
                    this._includeBusinessContext = (e.target as HTMLInputElement).checked;
                    this.#invalidatePendingConfirmation();
                  }}
                  label=${this.localize.term("contentStudio_pageComposerIncludeBusinessContext")}
                  >${this.localize.term("contentStudio_pageComposerIncludeBusinessContext")}</uui-checkbox
                >
                <p class="muted">${this.localize.term("contentStudio_pageComposerBusinessContextHint")}</p>
              </uui-form-layout-item>`
            : nothing}

          ${this.#renderContextPreview(this._scoped)}

          ${this._pendingEstimate && this._pendingEstimate.requiresConfirmation && !this._estimateConfirmed
            ? html`
                <uui-box data-testid="cs-page-composer-estimate">
                  <p>
                    <strong>${this.localize.term("contentStudio_pageComposerEstimateLabel")}:</strong>
                    ${this._pendingEstimate.estimatedUsage} tokens
                  </p>
                  <p class="muted">${this.localize.term("contentStudio_pageComposerEstimateHint")}</p>
                  <div class="actions">
                    <uui-button
                      look="primary"
                      data-testid="cs-page-composer-confirm-estimate"
                      ?disabled=${this._busy}
                      @click=${() => {
                        this._estimateConfirmed = true;
                        void this.#generate({ useConfirmedEstimate: true });
                      }}
                      >${this.localize.term("contentStudio_pageComposerConfirmEstimate")}</uui-button
                    >
                  </div>
                </uui-box>
              `
            : nothing}

          <div class="actions">
            <uui-button
              look="primary"
              color="positive"
              data-testid="cs-page-composer-generate"
              ?disabled=${this._busy || !this._model || !this._documentTypeKey || !this._parentOrDocumentKey}
              @click=${() => {
                this.#invalidatePendingConfirmation();
                void this.#generate();
              }}
              >${this.localize.term("contentStudio_pageComposerGenerate")}</uui-button
            >
            ${this._job && (this._job.state === "Queued" || this._job.state === "Running")
              ? html`<uui-button look="secondary" data-testid="cs-page-composer-cancel" ?disabled=${this._cancelling} @click=${() => void this.#cancel()}
                  >${this.localize.term("contentStudio_aiStudioCancel")}</uui-button
                >`
              : nothing}
          </div>
        </uui-box>

        ${this.#renderResult()}
      </div>
    `;
  }

  static override styles = [
    UmbTextStyles,
    contentStudioPageStyles,
    contentStudioSelectStyles,
    css`
      .page {
        max-width: 60rem;
      }
      .place {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
      }
      uui-input,
      uui-textarea {
        width: 100%;
      }
      .actions,
      .section-actions {
        display: flex;
        gap: var(--uui-size-space-3);
        flex-wrap: wrap;
        margin-top: var(--uui-size-space-3);
      }
      umbfy-content-studio-page-content,
      [data-testid="cs-page-composer-plan"] {
        scroll-margin-top: var(--uui-size-space-4);
      }
      summary {
        cursor: pointer;
      }
      .sections {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }
      .warnings {
        margin: var(--uui-size-space-2) 0 0;
        padding-left: 1.2rem;
      }
      .preview {
        margin-top: var(--uui-size-space-3);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-page-composer": ContentStudioPageComposerElement;
  }
}
