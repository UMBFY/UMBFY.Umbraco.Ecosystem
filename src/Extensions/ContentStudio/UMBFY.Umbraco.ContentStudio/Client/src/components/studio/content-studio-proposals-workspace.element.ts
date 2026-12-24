import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { umbOpenModal, UMB_CONFIRM_MODAL } from "@umbraco-cms/backoffice/modal";
import {
  applyAcceptedBusinessDiscovery,
  applyBusinessDiscoveryDecisions,
  fetchBusinessDiscoveryProposal,
  fetchBusinessDiscoveryProposals,
  reconcileBusinessDiscoveryApply,
  isBulkAcceptEligibleSuggestion,
  type BusinessDiscoveryProposalSummaryView,
  type BusinessDiscoveryProposalView,
} from "../../api/content-studio-business-discovery.api.js";
import {
  fetchKnowledgeSources,
  type KnowledgeSourceView,
} from "../../api/content-studio-business-profiles.api.js";
import { fetchContentStudioInventoryItem } from "../../api/content-studio-intelligence.api.js";
import {
  resolveDocumentLabels,
  type ContentStudioEntityLabel,
} from "../../api/content-studio-entity-labels.js";
import {
  fetchProposals,
  type ProposalListView,
  type ProposalSummaryView,
} from "../../api/content-studio-proposals.api.js";
import {
  ContentStudioRequestError,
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
import { CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL } from "../../modals/proposal-review.modal.token.js";
import { discoveryProposalStateLabel } from "../discovery/discovery-display.helpers.js";
import type { DiscoveryLocalDecision } from "../discovery/discovery-types.js";
import "../discovery/content-studio-bi-discovery-review.element.js";
import "../discovery/content-studio-bi-discovery-apply-result.element.js";
import {
  contentProposalStateTermKey,
  filterContentProposalsBySearch,
  proposalContentDisplayName,
  resolveProposalContentNames,
  reviewKindTerm,
} from "./content-studio-proposals-workspace.helpers.js";
import {
  DestinationRequestGate,
  STUDIO_PAGE_SIZE,
  resolveCultureSelectionState,
  studioCultureFilterFromSelection,
  studioCultureListQuery,
  studioScopeKey,
} from "./studio-destination.shared.js";
import { contentStudioSelectStyles } from "../../ui/select.js";

type ProposalKind = "content" | "discovery";

type DiscoveryMutationIdentity = {
  siteRootKey: string;
  studioCulture: string;
  studioGeneration: number;
  profileId: string;
  profileRevision: number;
  proposalId: string;
  proposalRevision: number;
  proposalSiteRootKey: string;
  proposalCulture: string;
};

const CONTENT_STATES = [
  "ReadyForReview",
  "PartiallyAccepted",
  "Rejected",
  "Stale",
  "Applied",
] as const;

const DISCOVERY_STATES = [
  "ReadyForReview",
  "PartiallyAccepted",
  "Rejected",
  "Stale",
  "Applied",
] as const;

@customElement("umbfy-content-studio-proposals-workspace")
export class ContentStudioProposalsWorkspaceElement extends UmbLitElement {
  @state()
  private _snapshot?: StudioSnapshot;

  @state()
  private _kind: ProposalKind = "content";

  @state()
  private _loading = true;

  @state()
  private _error?: ContentStudioRequestErrorKind;

  @state()
  private _busy = false;

  /** Monotonic owner for _busy so superseded discovery mutations cannot clear a newer one. */
  #busyOwner = 0;

  @state()
  private _contentState = "ReadyForReview";

  @state()
  private _discoveryState = "ReadyForReview";

  @state()
  private _contentSearch = "";

  @state()
  private _contentSkip = 0;

  @state()
  private _discoverySkip = 0;

  @state()
  private _contentPage?: ProposalListView;

  @state()
  private _discoveryPage?: {
    items: BusinessDiscoveryProposalSummaryView[];
    total: number;
    skip: number;
    take: number;
  };

  @state()
  private _contentNames = new Map<string, string>();

  @state()
  private _discoveryProposal?: BusinessDiscoveryProposalView;

  @state()
  private _discoveryLocalDecisions: Record<string, DiscoveryLocalDecision> = {};

  @state()
  private _discoveryApplyResult?: BusinessDiscoveryProposalView;

  @state()
  private _discoverySources: KnowledgeSourceView[] = [];

  @state()
  private _documentLabels: Record<string, ContentStudioEntityLabel> = {};

  #loadKey = "";
  #studio?: ContentStudioStudioContext;
  #gate = new DestinationRequestGate();

  constructor() {
    super();
    this.consumeContext(CONTENT_STUDIO_STUDIO_CONTEXT, (ctx) => {
      if (!ctx) return;
      this.#studio = ctx;
      this.observe(ctx.snapshot, (snapshot) => {
        this._snapshot = snapshot;
        if (snapshot.loading) return;
        const key = studioScopeKey(snapshot);
        if (key === this.#loadKey) return;
        this.#loadKey = key;
        this._contentSkip = 0;
        this._discoverySkip = 0;
        this.#clearScopeResults();
        this._loading = true;
        void this.#loadActiveKind();
      });
    });
  }

  override disconnectedCallback(): void {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  #clearScopeResults(): void {
    this.#busyOwner += 1;
    this._busy = false;
    this._error = undefined;
    this._contentPage = undefined;
    this._discoveryPage = undefined;
    this._contentNames = new Map();
    this._discoveryProposal = undefined;
    this._discoveryLocalDecisions = {};
    this._discoveryApplyResult = undefined;
    this._discoverySources = [];
    this._documentLabels = {};
  }

  #captureDiscoveryMutationScope(proposal: BusinessDiscoveryProposalView): DiscoveryMutationIdentity | undefined {
    const snap = this._snapshot;
    const profile = snap?.assignedProfile;
    if (!snap?.selectedSiteRootKey || !profile) return undefined;
    return {
      siteRootKey: snap.selectedSiteRootKey,
      studioCulture: snap.selectedCulture ?? "",
      studioGeneration: snap.generation,
      profileId: profile.id,
      profileRevision: profile.revision,
      proposalId: proposal.id,
      proposalRevision: proposal.revision,
      proposalSiteRootKey: proposal.siteRootKey,
      proposalCulture: proposal.culture ?? "",
    };
  }

  #discoveryMutationStillValid(
    req: { isCurrent: () => boolean },
    identity: DiscoveryMutationIdentity,
  ): boolean {
    const snap = this._snapshot;
    const profile = snap?.assignedProfile;
    if (!req.isCurrent() || !snap || !profile) return false;
    if (snap.generation !== identity.studioGeneration) return false;
    if (snap.selectedSiteRootKey !== identity.siteRootKey) return false;
    if ((snap.selectedCulture ?? "") !== identity.studioCulture) return false;
    if (profile.id !== identity.profileId) return false;
    if (profile.revision !== identity.profileRevision) return false;
    const open = this._discoveryProposal;
    if (!open || open.id !== identity.proposalId) return false;
    if (open.siteRootKey !== identity.proposalSiteRootKey) return false;
    return true;
  }

  async #authConfig(): Promise<ContentStudioAuthConfig> {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    const config = auth.getOpenApiConfiguration();
    return {
      base: config.base,
      credentials: config.credentials,
      token: config.token,
    };
  }

  #cultureFilter() {
    const snap = this._snapshot;
    const cultureState = resolveCultureSelectionState(
      snap ?? { culturesFailed: true, cultures: [] },
    );
    return studioCultureFilterFromSelection(cultureState, snap?.selectedCulture);
  }

  #canReviewDiscovery(): boolean {
    return !!this._snapshot?.capabilities.canReviewBusinessSuggestions;
  }

  async #loadActiveKind(): Promise<void> {
    if (this._kind === "content") {
      await this.#loadContent();
    } else {
      await this.#loadDiscovery();
    }
  }

  async #loadContent(): Promise<void> {
    const studio = this.#studio;
    const snap = this._snapshot;
    const req = this.#gate.begin(studio?.createScopeSignal());

    if (snap?.websitesFailed || !snap?.selectedSiteRootKey) {
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    if (resolveCultureSelectionState(snap) === "unresolved") {
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    this._loading = true;
    this._error = undefined;

    try {
      const cultureQuery = studioCultureListQuery(this.#cultureFilter());

      const page = await fetchProposals(
        () => this.#authConfig(),
        {
          siteRootKey: snap.selectedSiteRootKey,
          state: this._contentState,
          ...cultureQuery,
          skip: this._contentSkip,
          take: STUDIO_PAGE_SIZE,
        },
        req.signal,
      );

      if (!req.isCurrent()) return;

      const names = await resolveProposalContentNames(
        page.items.map((p) => p.contentKey),
        async (contentKey) => {
          const item = await fetchContentStudioInventoryItem(
            () => this.#authConfig(),
            contentKey,
            snap.selectedCulture,
            req.signal,
          );
          return item.name;
        },
      );

      if (!req.isCurrent()) return;

      this._contentPage = page;
      this._contentNames = names;
      this._loading = false;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      this._contentPage = undefined;
      this._loading = false;
    }
  }

  async #loadDiscovery(): Promise<void> {
    const studio = this.#studio;
    const snap = this._snapshot;
    const req = this.#gate.begin(studio?.createScopeSignal());

    if (
      snap?.websitesFailed ||
      snap?.profilesFailed ||
      !snap?.selectedSiteRootKey ||
      !snap.assignedProfile
    ) {
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    if (resolveCultureSelectionState(snap) === "unresolved") {
      this.#clearScopeResults();
      this._loading = false;
      return;
    }

    this._loading = true;
    this._error = undefined;

    const profileId = snap.assignedProfile.id;
    const siteRootKey = snap.selectedSiteRootKey;

    try {
      const cultureQuery = studioCultureListQuery(this.#cultureFilter());
      const [page, sources] = await Promise.all([
        fetchBusinessDiscoveryProposals(
          profileId,
          {
            state: this._discoveryState,
            siteRootKey,
            ...cultureQuery,
            skip: this._discoverySkip,
            take: STUDIO_PAGE_SIZE,
          },
          () => this.#authConfig(),
          req.signal,
        ),
        this.#canReviewDiscovery()
          ? fetchKnowledgeSources(profileId, () => this.#authConfig(), req.signal)
          : Promise.resolve([] as KnowledgeSourceView[]),
      ]);

      if (!req.isCurrent()) return;

      // Defense in depth: never render discovery rows from another website.
      const siteScoped = page.items.filter((p) => p.siteRootKey === siteRootKey);

      this._discoveryPage = {
        items: siteScoped,
        total: page.total,
        skip: page.skip,
        take: page.take,
      };
      this._discoverySources = sources;
      await this.#refreshDiscoveryEntityLabels(req, siteRootKey, sources);
      if (!req.isCurrent()) return;
      this._loading = false;
    } catch (error) {
      if (!req.isCurrent()) return;
      this._error = requestErrorKind(error);
      this._discoveryPage = undefined;
      this._loading = false;
    }
  }

  async #refreshDiscoveryEntityLabels(
    req: { signal: AbortSignal; isCurrent: () => boolean },
    siteRootKey: string,
    sources: KnowledgeSourceView[],
  ): Promise<void> {
    const ids = new Set<string>();
    if (siteRootKey) ids.add(siteRootKey);
    for (const s of sources) {
      if (s.contentKey) ids.add(s.contentKey);
      if (s.siteRootKey) ids.add(s.siteRootKey);
    }
    const labels = await resolveDocumentLabels([...ids], () => this.#authConfig(), req.signal);
    if (!req.isCurrent()) return;
    this._documentLabels = labels;
  }

  #onKindChange(kind: ProposalKind): void {
    if (kind === this._kind) return;
    this._kind = kind;
    this._error = undefined;
    this._discoveryProposal = undefined;
    this._discoveryLocalDecisions = {};
    this._discoveryApplyResult = undefined;
    this._contentSkip = 0;
    this._discoverySkip = 0;
    this._loading = true;
    void this.#loadActiveKind();
  }

  #contentRows(): ProposalSummaryView[] {
    const page = this._contentPage;
    if (!page) return [];
    return filterContentProposalsBySearch(page.items, this._contentSearch, this._contentNames);
  }

  async #openContentProposal(proposalId: string): Promise<void> {
    const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
    await modalManager
      ?.open(this, CONTENT_STUDIO_PROPOSAL_REVIEW_MODAL, { data: { proposalId } })
      ?.onSubmit()
      .catch(() => undefined);
    void this.#loadContent();
  }

  async #openDiscoveryProposal(proposalId: string): Promise<void> {
    const snap = this._snapshot;
    const profile = snap?.assignedProfile;
    if (!profile || !snap?.selectedSiteRootKey || !this.#canReviewDiscovery()) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    const busyToken = ++this.#busyOwner;
    const siteRootKey = snap.selectedSiteRootKey;
    const studioGeneration = snap.generation;
    const profileId = profile.id;
    this._busy = true;
    try {
      const proposal = await fetchBusinessDiscoveryProposal(
        profileId,
        proposalId,
        () => this.#authConfig(),
        req.signal,
      );
      if (!req.isCurrent()) return;
      if (this._snapshot?.generation !== studioGeneration) return;
      if (this._snapshot?.selectedSiteRootKey !== siteRootKey) return;
      if (this._snapshot?.assignedProfile?.id !== profileId) return;
      // Never surface a proposal that belongs to another website into the current Studio scope.
      if (proposal.siteRootKey !== siteRootKey) {
        this._error = "failed";
        return;
      }
      this._discoveryProposal = proposal;
      this._discoveryLocalDecisions = {};
      if (proposal.state === "Applied") this._discoveryApplyResult = proposal;
    } catch (e) {
      if (!req.isCurrent()) return;
      this.#handleDiscoveryError(e);
    } finally {
      if (this.#busyOwner === busyToken) this._busy = false;
    }
  }

  #handleDiscoveryError(e: unknown): void {
    if (e instanceof ContentStudioRequestError) {
      if (e.status === 403) {
        this._error = "forbidden";
        return;
      }
      if (e.status === 400) {
        const text = formatContentStudioValidationError(e, this.localize.term("contentStudio_biFailed"));
        this.dispatchEvent(
          new CustomEvent("umbfy-proposals-notify", {
            detail: { text },
            bubbles: true,
            composed: true,
          }),
        );
        return;
      }
    }
    this._error = requestErrorKind(e);
  }

  async #confirm(headline: string, content: string, confirmLabel: string, color: "danger" | "warning" = "danger") {
    try {
      await umbOpenModal(this, UMB_CONFIRM_MODAL, { data: { headline, content, confirmLabel, color } });
      return true;
    } catch {
      return false;
    }
  }

  async #saveDiscoveryDecisions(): Promise<void> {
    const proposal = this._discoveryProposal;
    if (!proposal?.canDecide || this._busy) return;
    const identity = this.#captureDiscoveryMutationScope(proposal);
    if (!identity) return;
    const decisions = Object.entries(this._discoveryLocalDecisions).map(([itemId, d]) => ({
      itemId,
      decision: d.decision,
      editedValue: d.decision === "edit" ? d.editedValue : undefined,
    }));
    if (!decisions.length) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    const busyToken = ++this.#busyOwner;
    this._busy = true;
    try {
      if (!this.#discoveryMutationStillValid(req, identity)) return;
      const updated = await applyBusinessDiscoveryDecisions(
        identity.profileId,
        identity.proposalId,
        { expectedRevision: identity.proposalRevision, decisions },
        () => this.#authConfig(),
        req.signal,
      );
      if (!this.#discoveryMutationStillValid(req, identity)) return;
      if (updated.siteRootKey !== identity.siteRootKey) return;
      this._discoveryProposal = updated;
      this._discoveryLocalDecisions = {};
      await this.#loadDiscovery();
    } catch (e) {
      if (!req.isCurrent()) return;
      this.#handleDiscoveryError(e);
    } finally {
      if (this.#busyOwner === busyToken) this._busy = false;
    }
  }

  #bulkAcceptDiscovery(): void {
    const proposal = this._discoveryProposal;
    if (!proposal) return;
    const next = { ...this._discoveryLocalDecisions };
    for (const s of proposal.suggestions) {
      if (isBulkAcceptEligibleSuggestion(s) && !next[s.id]) {
        next[s.id] = { decision: "accept" };
      }
    }
    this._discoveryLocalDecisions = next;
  }

  async #applyDiscoveryAccepted(): Promise<void> {
    const proposal = this._discoveryProposal;
    if (!proposal?.canDecide || this._busy) return;
    const identity = this.#captureDiscoveryMutationScope(proposal);
    if (!identity) return;
    const ok = await this.#confirm(
      this.localize.term("contentStudio_biDiscoveryApplyTitle"),
      this.localize.term("contentStudio_biDiscoveryApplyBody"),
      this.localize.term("contentStudio_biDiscoveryApplyAccepted"),
      "warning",
    );
    if (!ok) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    const busyToken = ++this.#busyOwner;
    this._busy = true;
    try {
      // Re-validate after confirmation — Studio website/culture/profile must not have drifted.
      if (!this.#discoveryMutationStillValid(req, identity)) return;
      const applied = await applyAcceptedBusinessDiscovery(
        identity.profileId,
        identity.proposalId,
        {
          expectedRevision: identity.proposalRevision,
          expectedProfileRevision: identity.profileRevision,
        },
        () => this.#authConfig(),
        req.signal,
      );
      if (!this.#discoveryMutationStillValid(req, identity)) return;
      if (applied.siteRootKey !== identity.siteRootKey) return;
      this._discoveryProposal = applied;
      this._discoveryApplyResult = applied;
      await this.#loadDiscovery();
    } catch (e) {
      if (!req.isCurrent()) return;
      this.#handleDiscoveryError(e);
    } finally {
      if (this.#busyOwner === busyToken) this._busy = false;
    }
  }

  #onDiscoveryChildEvent(e: Event): void {
    const type = e.type;
    const detail = (e as CustomEvent).detail as Record<string, unknown> | undefined;
    switch (type) {
      case "umbfy-bi-discovery-load-proposal":
        void this.#openDiscoveryProposal(String(detail?.proposalId ?? ""));
        break;
      case "umbfy-bi-discovery-decision":
        if (detail?.itemId && detail?.decision) {
          const itemId = String(detail.itemId);
          const decision = String(detail.decision) as DiscoveryLocalDecision["decision"];
          const existing = this._discoveryLocalDecisions[itemId];
          this._discoveryLocalDecisions = {
            ...this._discoveryLocalDecisions,
            [itemId]: {
              decision,
              editedValue: decision === "edit" ? existing?.editedValue : undefined,
            },
          };
        }
        break;
      case "umbfy-bi-discovery-edit-value":
        if (detail?.itemId) {
          const itemId = String(detail.itemId);
          this._discoveryLocalDecisions = {
            ...this._discoveryLocalDecisions,
            [itemId]: { decision: "edit", editedValue: String(detail.value ?? "") },
          };
        }
        break;
      case "umbfy-bi-discovery-bulk-accept":
        this.#bulkAcceptDiscovery();
        break;
      case "umbfy-bi-discovery-save-decisions":
        void this.#saveDiscoveryDecisions();
        break;
      case "umbfy-bi-discovery-apply":
        void this.#applyDiscoveryAccepted();
        break;
      case "umbfy-bi-discovery-reconcile":
        void this.#reconcileDiscoveryApply();
        break;
    }
  }

  async #reconcileDiscoveryApply(): Promise<void> {
    const proposal = this._discoveryProposal ?? this._discoveryApplyResult;
    if (!proposal || this._busy) return;
    const identity = this.#captureDiscoveryMutationScope(proposal);
    if (!identity) return;
    const req = this.#gate.begin(this.#studio?.createScopeSignal());
    const busyToken = ++this.#busyOwner;
    this._busy = true;
    try {
      if (!this.#discoveryMutationStillValid(req, identity)) return;
      const reconciled = await reconcileBusinessDiscoveryApply(
        identity.profileId,
        identity.proposalId,
        identity.proposalRevision,
        () => this.#authConfig(),
        req.signal,
      );
      if (!this.#discoveryMutationStillValid(req, identity)) return;
      if (reconciled.siteRootKey !== identity.siteRootKey) return;
      this._discoveryProposal = reconciled;
      this._discoveryApplyResult = reconciled;
      await this.#loadDiscovery();
    } catch (e) {
      if (!req.isCurrent()) return;
      this.#handleDiscoveryError(e);
    } finally {
      if (this.#busyOwner === busyToken) this._busy = false;
    }
  }

  #stateLabel(state: string): string {
    const termKey = contentProposalStateTermKey(state);
    return termKey ? this.localize.term(`contentStudio_${termKey}`) : state;
  }

  #renderCultureLabel() {
    const cultureState = resolveCultureSelectionState(
      this._snapshot ?? { culturesFailed: true, cultures: [] },
    );
    const label =
      cultureState === "invariant"
        ? this.localize.term("contentStudio_studioCultureEmpty")
        : this._snapshot?.selectedCulture || this.localize.term("contentStudio_studioCultureEmpty");
    return html`
      <div class="culture-label" aria-live="polite">
        <span>${this.localize.term("contentStudio_inventoryFilterCulture")}</span>
        <strong>${label}</strong>
      </div>
    `;
  }

  #renderKindSwitcher() {
    return html`
      <div class="kind-switch" role="tablist" aria-label=${this.localize.term("contentStudio_proposalsTypeFilter")}>
        <uui-button
          role="tab"
          data-testid="cs-proposals-tab-content"
          look=${this._kind === "content" ? "primary" : "secondary"}
          aria-selected=${this._kind === "content" ? "true" : "false"}
          @click=${() => this.#onKindChange("content")}
          >${this.localize.term("contentStudio_proposalsKindContent")}</uui-button
        >
        <uui-button
          role="tab"
          data-testid="cs-proposals-tab-discovery"
          look=${this._kind === "discovery" ? "primary" : "secondary"}
          aria-selected=${this._kind === "discovery" ? "true" : "false"}
          @click=${() => this.#onKindChange("discovery")}
          >${this.localize.term("contentStudio_proposalsKindDiscovery")}</uui-button
        >
      </div>
    `;
  }

  override render() {
    if (this._snapshot?.loading || (this._loading && !this._contentPage && !this._discoveryPage && !this._error)) {
      return html`<div class="page"><uui-loader></uui-loader></div>`;
    }

    if (this._snapshot?.websitesFailed) {
      return html`
        <div class="page" data-testid="cs-proposals-workspace">
          <uui-box>
            <p>${this.localize.term("contentStudio_healthWebsiteFailed")}</p>
          </uui-box>
        </div>
      `;
    }

    if (!this._snapshot?.selectedSiteRootKey) {
      return html`
        <div class="page" data-testid="cs-proposals-workspace">
          <uui-box>
            <p>${this.localize.term("contentStudio_proposalsNeedsWebsite")}</p>
          </uui-box>
        </div>
      `;
    }

    if (resolveCultureSelectionState(this._snapshot) === "unresolved") {
      return html`
        <div class="page" data-testid="cs-proposals-workspace">
          <uui-box>
            <p>${this.localize.term("contentStudio_knowledgeCultureFailed")}</p>
          </uui-box>
        </div>
      `;
    }

    if (this._error && !this._contentPage && !this._discoveryPage) {
      const errorTerm =
        this._error === "unauthorized"
          ? "contentStudio_statusUnauthorized"
          : this._error === "forbidden"
            ? "contentStudio_statusForbidden"
            : "contentStudio_statusFailed";
      return html`
        <div class="page" data-testid="cs-proposals-workspace">
          <uui-box>
            <p>${this.localize.term(errorTerm)}</p>
            <uui-button look="secondary" @click=${() => void this.#loadActiveKind()}
              >${this.localize.term("contentStudio_statusRetry")}</uui-button
            >
          </uui-box>
        </div>
      `;
    }

    return html`
      <div class="page" data-testid="cs-proposals-workspace">
        <header class="header">
          <h1>${this.localize.term("contentStudio_proposalsWorkspaceTitle")}</h1>
          <p>${this.localize.term("contentStudio_proposalsWorkspaceTagline")}</p>
        </header>

        ${this.#renderKindSwitcher()}

        ${this._kind === "content" ? this.#renderContentKind() : this.#renderDiscoveryKind()}
      </div>
    `;
  }

  #renderContentKind() {
    const page = this._contentPage;
    const rows = this.#contentRows();
    return html`
      <div class="filters">
        <label>
          <span>${this.localize.term("contentStudio_proposalState")}</span>
          <select
            @change=${(e: Event) => {
              this._contentState = (e.target as HTMLSelectElement).value;
              this._contentSkip = 0;
              void this.#loadContent();
            }}
          >
            ${CONTENT_STATES.map(
              (state) => html`<option value=${state} .selected=${state === this._contentState}>
                ${this.#stateLabel(state)}
              </option>`,
            )}
          </select>
        </label>
        <uui-input
          label=${this.localize.term("contentStudio_inventorySearch")}
          placeholder=${this.localize.term("contentStudio_inventorySearch")}
          .value=${this._contentSearch}
          @input=${(e: Event) => {
            this._contentSearch = (e.target as HTMLInputElement).value;
          }}
        ></uui-input>
        ${this.#renderCultureLabel()}
        <uui-button look="secondary" @click=${() => void this.#loadContent()}
          >${this.localize.term("contentStudio_refresh")}</uui-button
        >
      </div>

      ${this._loading ? html`<uui-loader></uui-loader>` : nothing}

      <uui-box headline=${this.localize.term("contentStudio_proposalsKindContent")}>
        ${!page || rows.length === 0
          ? html`<p class="empty">${this.localize.term("contentStudio_proposalsEmpty")}</p>`
          : html`
              <table class="table">
                <thead>
                  <tr>
                    <th scope="col">${this.localize.term("contentStudio_proposalsTypeFilter")}</th>
                    <th scope="col">${this.localize.term("contentStudio_proposalState")}</th>
                    <th scope="col">${this.localize.term("contentStudio_aiPreflightCulture")}</th>
                    <th scope="col">${this.localize.term("contentStudio_proposalsContentName")}</th>
                    <th scope="col">${this.localize.term("contentStudio_proposalItems")}</th>
                    <th scope="col">${this.localize.term("contentStudio_inventoryUpdated")}</th>
                    <th scope="col"><span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span></th>
                  </tr>
                </thead>
                <tbody>
                  ${rows.map(
                    (item) => html`<tr>
                      <td>${this.localize.term(reviewKindTerm(item.reviewKind))}</td>
                      <td>${this.#stateLabel(item.state)}</td>
                      <td>${item.culture || "—"}</td>
                      <td>${proposalContentDisplayName(item.contentKey, this._contentNames)}</td>
                      <td>${item.pendingCount}/${item.itemCount}</td>
                      <td>${new Date(item.createdUtc).toLocaleString()}</td>
                      <td>
                        <uui-button look="secondary" compact @click=${() => void this.#openContentProposal(item.id)}
                          >${this.localize.term("contentStudio_aiStudioOpenProposal")}</uui-button
                        >
                      </td>
                    </tr>`,
                  )}
                </tbody>
              </table>
              ${page ? this.#renderPager(page, "content") : nothing}
            `}
      </uui-box>
    `;
  }

  #renderDiscoveryKind() {
    const snap = this._snapshot;
    if (snap?.profilesFailed) {
      return html`<uui-box><p>${this.localize.term("contentStudio_studioProfileUnavailable")}</p></uui-box>`;
    }
    if (!snap?.assignedProfile) {
      return html`<uui-box><p>${this.localize.term("contentStudio_proposalsNoProfile")}</p></uui-box>`;
    }
    if (!this.#canReviewDiscovery()) {
      return html`<uui-box><p>${this.localize.term("contentStudio_biDiscoveryPermissionDenied")}</p></uui-box>`;
    }

    const page = this._discoveryPage;

    return html`
      <div
        @umbfy-bi-discovery-load-proposal=${this.#onDiscoveryChildEvent}
        @umbfy-bi-discovery-decision=${this.#onDiscoveryChildEvent}
        @umbfy-bi-discovery-edit-value=${this.#onDiscoveryChildEvent}
        @umbfy-bi-discovery-bulk-accept=${this.#onDiscoveryChildEvent}
        @umbfy-bi-discovery-save-decisions=${this.#onDiscoveryChildEvent}
        @umbfy-bi-discovery-apply=${this.#onDiscoveryChildEvent}
        @umbfy-bi-discovery-reconcile=${this.#onDiscoveryChildEvent}
      >
        <div class="filters">
          <label>
            <span>${this.localize.term("contentStudio_proposalState")}</span>
            <select
              @change=${(e: Event) => {
                this._discoveryState = (e.target as HTMLSelectElement).value;
                this._discoverySkip = 0;
                this._discoveryProposal = undefined;
                void this.#loadDiscovery();
              }}
            >
              ${DISCOVERY_STATES.map(
                (state) => html`<option value=${state} .selected=${state === this._discoveryState}>
                  ${discoveryProposalStateLabel((t) => this.localize.term(t), state)}
                </option>`,
              )}
            </select>
          </label>
          ${this.#renderCultureLabel()}
          <uui-button look="secondary" @click=${() => void this.#loadDiscovery()}
            >${this.localize.term("contentStudio_refresh")}</uui-button
          >
        </div>

        ${this._loading ? html`<uui-loader></uui-loader>` : nothing}

        <uui-box headline=${this.localize.term("contentStudio_proposalsKindDiscovery")}>
          ${!page || page.items.length === 0
            ? html`<p class="empty">${this.localize.term("contentStudio_proposalsEmpty")}</p>`
            : html`
                <table class="table">
                  <thead>
                    <tr>
                      <th scope="col">${this.localize.term("contentStudio_proposalsTypeFilter")}</th>
                      <th scope="col">${this.localize.term("contentStudio_proposalState")}</th>
                      <th scope="col">${this.localize.term("contentStudio_aiPreflightCulture")}</th>
                      <th scope="col">${this.localize.term("contentStudio_biDiscoverySuggestions")}</th>
                      <th scope="col">${this.localize.term("contentStudio_inventoryUpdated")}</th>
                      <th scope="col"><span class="sr-only">${this.localize.term("contentStudio_inventoryDetails")}</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    ${page.items.map(
                      (item) => html`<tr>
                        <td>${this.localize.term("contentStudio_proposalsKindDiscovery")}</td>
                        <td>${discoveryProposalStateLabel((t) => this.localize.term(t), item.state)}</td>
                        <td>${item.culture || this.localize.term("contentStudio_biInherited")}</td>
                        <td>${item.itemCount}</td>
                        <td>${new Date(item.createdUtc).toLocaleString()}</td>
                        <td>
                          <uui-button look="secondary" compact @click=${() => void this.#openDiscoveryProposal(item.id)}
                            >${this.localize.term("contentStudio_biDiscoveryOpenProposal")}</uui-button
                          >
                        </td>
                      </tr>`,
                    )}
                  </tbody>
                </table>
                ${this.#renderPager(page, "discovery")}
              `}
        </uui-box>

        ${this._discoveryProposal
          ? html`
              <umbfy-content-studio-bi-discovery-review
                .proposals=${[]}
                .proposal=${this._discoveryProposal}
                .sources=${this._discoverySources}
                .documentLabels=${this._documentLabels}
                .localDecisions=${this._discoveryLocalDecisions}
                .canDecide=${!!this._discoveryProposal.canDecide}
                .busy=${this._busy}
              ></umbfy-content-studio-bi-discovery-review>
              <umbfy-content-studio-bi-discovery-apply-result
                .proposal=${this._discoveryApplyResult}
              ></umbfy-content-studio-bi-discovery-apply-result>
            `
          : nothing}
      </div>
    `;
  }

  #renderPager(
    page: { skip: number; take: number; total: number },
    kind: ProposalKind,
  ) {
    const pageNumber = Math.floor(page.skip / page.take) + 1;
    const pageCount = Math.max(1, Math.ceil(page.total / page.take));
    return html`<nav
      class="pager"
      aria-label=${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}
    >
      <uui-button
        look="secondary"
        ?disabled=${page.skip <= 0}
        @click=${() => {
          if (kind === "content") {
            this._contentSkip = Math.max(0, page.skip - page.take);
            void this.#loadContent();
          } else {
            this._discoverySkip = Math.max(0, page.skip - page.take);
            void this.#loadDiscovery();
          }
        }}
        >${this.localize.term("contentStudio_inventoryPrev")}</uui-button
      >
      <span>${this.localize.term("contentStudio_inventoryPage", String(pageNumber), String(pageCount))}</span>
      <uui-button
        look="secondary"
        ?disabled=${page.skip + page.take >= page.total}
        @click=${() => {
          if (kind === "content") {
            this._contentSkip = page.skip + page.take;
            void this.#loadContent();
          } else {
            this._discoverySkip = page.skip + page.take;
            void this.#loadDiscovery();
          }
        }}
        >${this.localize.term("contentStudio_inventoryNext")}</uui-button
      >
    </nav>`;
  }

  static override styles = [
    contentStudioSelectStyles,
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

      .header h1 {
        margin: 0;
        font-size: var(--uui-type-h3-size);
      }

      .header p {
        margin: var(--uui-size-space-2) 0 0;
        color: var(--uui-color-text-alt);
      }

      .kind-switch {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-2);
      }

      .filters {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-3);
        align-items: end;
      }

      .filters label,
      .culture-label {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-1);
        font-size: var(--uui-type-small-size);
      }

      .filters select,
      .filters uui-input {
        min-width: 12rem;
      }

      .culture-label strong {
        font-size: var(--uui-type-default-size);
        font-weight: 600;
        padding: var(--uui-size-space-2) 0;
      }

      .table {
        width: 100%;
        border-collapse: collapse;
      }

      .table th,
      .table td {
        text-align: left;
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        border-bottom: 1px solid var(--uui-color-border);
        vertical-align: top;
      }

      .pager {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-3);
        margin-top: var(--uui-size-space-4);
      }

      .empty {
        color: var(--uui-color-text-alt);
      }

      .sr-only {
        position: absolute;
        width: 1px;
        height: 1px;
        overflow: hidden;
        clip: rect(0 0 0 0);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-proposals-workspace": ContentStudioProposalsWorkspaceElement;
  }
}

export default ContentStudioProposalsWorkspaceElement;
export { ContentStudioProposalsWorkspaceElement as element };