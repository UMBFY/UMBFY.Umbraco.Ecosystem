import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { fetchAiConnections, type AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import {
  cancelBusinessDiscoveryJob,
  createBusinessDiscoveryIdempotencyKey,
  fetchBusinessDiscoveryProposal,
  fetchBusinessDiscoveryProposals,
  fetchBusinessDiscoveryScopes,
  isReviewableDiscoveryProposalState,
  pollBusinessDiscoveryJobUntilTerminal,
  preflightBusinessDiscovery,
  startBusinessDiscovery,
  type BusinessDiscoveryItemDecision,
  type BusinessDiscoveryPreflightResult,
  type BusinessDiscoveryProposalView,
} from "../../api/content-studio-business-discovery.api.js";
import { fetchKnowledgeSources, type KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import { resolveDocumentLabels } from "../../api/content-studio-entity-labels.js";
import { ContentStudioRequestError, formatContentStudioValidationError } from "../../api/content-studio-http.js";
import {
  discoverKnowledgeSources,
  pollKnowledgeExtractionJobUntilTerminal,
  startKnowledgeExtractionJob,
} from "../../api/content-studio-knowledge-extraction.api.js";
import { CONTENT_STUDIO_AI_CONSENT_MODAL } from "../../modals/ai-consent.modal.token.js";
import { contentStudioSelectStyles, selectOptions } from "../../ui/select.js";
import { sourceDisplayLabel } from "../knowledge/knowledge-display.helpers.js";
import { requestAuth } from "../requests/content-requests.shared.js";
import { discoveryScopeLabel } from "./discovery-display.helpers.js";
import type { BiDiscoveryNotifyDetail } from "./discovery-types.js";
import { addSuggestions } from "./suggestion-actions.js";
import { couldNotAdd, openSuggestions } from "./suggestion-values.js";
import "./content-studio-profile-suggestions.element.js";

const EVERY_WEBSITE = "00000000-0000-0000-0000-000000000000";
/** Enough to know a business, and quick to read. More pages can be added under Knowledge. */
const PAGES_TO_READ = 40;

type Phase = "idle" | "reading" | "asking";

/** Lets AI fill in the profile from the website: one button, then a list of suggestions to add. */
@customElement("umbfy-content-studio-bi-discovery")
export class ContentStudioBiDiscoveryElement extends UmbLitElement {
  @property({ attribute: false }) profileId = "";
  @property({ type: Number }) profileRevision = 0;
  @property() siteRootKey = "";
  @property() siteName = "";
  /** Language in which the pages are read. The suggestions are for the profile itself, not for one language. */
  @property() language = "";
  @property({ type: Boolean }) canRun = false;
  @property({ type: Boolean }) canReview = false;
  /** Reading pages of the website belongs to Knowledge, which has its own permission. */
  @property({ type: Boolean }) canRead = false;

  @state() private _loading = true;
  @state() private _loadFailed = false;
  @state() private _phase: Phase = "idle";
  @state() private _pages = 0;
  @state() private _adding = false;
  @state() private _scopes: string[] = [];
  @state() private _wanted = new Set<string>();
  @state() private _useAnswers = true;
  @state() private _readAgain = false;
  @state() private _sources: KnowledgeSourceView[] = [];
  @state() private _sourceNames: Record<string, string> = {};
  @state() private _connections: AiConnectionView[] = [];
  @state() private _connection?: AiConnectionView;
  @state() private _check?: BusinessDiscoveryPreflightResult;
  @state() private _proposal?: BusinessDiscoveryProposalView;
  @state() private _added = false;

  #auth = requestAuth(this);
  #work?: AbortController;
  #jobId = "";
  #loadedFor = "";

  override updated(): void {
    const target = `${this.profileId}|${this.siteRootKey}`;
    if (!this.profileId || !this.siteRootKey || target === this.#loadedFor) return;
    this.#loadedFor = target;
    void this.#load();
  }

  override disconnectedCallback(): void {
    this.#work?.abort();
    this.#loadedFor = "";
    super.disconnectedCallback();
  }

  #term(key: string, ...values: (string | number)[]): string {
    return this.localize.term(`contentStudio_${key}`, ...values);
  }

  #notify(detail: BiDiscoveryNotifyDetail): void {
    this.dispatchEvent(new CustomEvent("umbfy-bi-discovery-notify", { detail, bubbles: true, composed: true }));
  }

  #failed(error: unknown): void {
    const status = error instanceof ContentStudioRequestError ? error.status : 0;
    if (status === 403) this.#notify({ kind: "forbidden" });
    else if (status === 409) this.#notify({ kind: "conflict" });
    else if (status === 400) {
      const text = formatContentStudioValidationError(error as ContentStudioRequestError, this.#term("biFailed"));
      this.#notify({ kind: "validation", text });
    } else this.#notify({ kind: "failed" });
  }

  #begin(): AbortSignal {
    this.#work?.abort();
    this.#work = new AbortController();
    return this.#work.signal;
  }

  async #load(): Promise<void> {
    const signal = this.#begin();
    this._loading = true;
    this._loadFailed = false;
    this._phase = "idle";
    this._proposal = undefined;
    this._added = false;
    try {
      const [scopes, connections] = this.canRun
        ? await Promise.all([fetchBusinessDiscoveryScopes(this.profileId, this.#auth, signal), fetchAiConnections(this.#auth, signal)])
        : [[], []];
      if (signal.aborted) return;
      this._scopes = scopes;
      this._wanted = new Set(scopes);
      this._connections = connections.filter(
        (c) => c.enabled && c.status === "Available" && [EVERY_WEBSITE, this.siteRootKey].includes(c.siteScopeKey),
      );
      this._connection = this._connections[0];
      await Promise.all([this.#loadSources(signal), this.#checkConnection(signal), this.#loadWaiting(signal)]);
    } catch {
      if (!signal.aborted) this._loadFailed = true;
    } finally {
      if (!signal.aborted) this._loading = false;
    }
  }

  /** Someone without the right to see knowledge can still review; the names of the pages are then missing. */
  async #loadSources(signal: AbortSignal): Promise<void> {
    const sources = await fetchKnowledgeSources(this.profileId, this.#auth, signal).catch(() => []);
    if (signal.aborted) return;
    this._sources = sources.filter((s) => s.siteRootKey === this.siteRootKey);
    const keys = this._sources.map((s) => s.contentKey).filter((key): key is string => !!key);
    const labels = await resolveDocumentLabels(keys, this.#auth, signal).catch(() => ({}));
    if (signal.aborted) return;
    this._sourceNames = Object.fromEntries(
      this._sources.map((s) => [s.id, sourceDisplayLabel((t) => this.localize.term(t), labels, s)]),
    );
  }

  async #loadWaiting(signal: AbortSignal): Promise<void> {
    if (!this.canReview) return;
    const query = { siteRootKey: this.siteRootKey, take: 10 };
    const page = await fetchBusinessDiscoveryProposals(this.profileId, query, this.#auth, signal);
    for (const waiting of page.items.filter((p) => isReviewableDiscoveryProposalState(p.state))) {
      if (signal.aborted) return;
      const proposal = await fetchBusinessDiscoveryProposal(this.profileId, waiting.id, this.#auth, signal);
      if (signal.aborted) return;
      if (!proposal.canDecide || !openSuggestions(proposal.suggestions).length) continue;
      this._proposal = proposal;
      return;
    }
  }

  get #useful(): KnowledgeSourceView[] {
    return this._sources.filter((s) => (s.sourceKind === "Manual" ? !!s.manualText?.trim() : (s.itemCount ?? 0) > 0));
  }

  #request() {
    const useful = this.#useful;
    return {
      profileId: this.profileId,
      siteRootKey: this.siteRootKey,
      culture: null,
      sourceIds: useful.filter((s) => s.sourceKind !== "Manual").map((s) => s.id),
      manualSourceIds: useful.filter((s) => s.sourceKind === "Manual").map((s) => s.id),
      scopes: [...this._wanted],
      providerConnectionId: this._connection?.id ?? "",
      includeCurrentDocuments: this._useAnswers,
    };
  }

  /** Asks the server whether this connection may receive the texts, before anyone presses the button. */
  async #checkConnection(signal: AbortSignal): Promise<void> {
    this._check = undefined;
    if (!this._connection) return;
    const check = await preflightBusinessDiscovery(this.profileId, this.#request(), this.#auth, signal);
    if (!signal.aborted) this._check = check;
  }

  async #givePermission(): Promise<void> {
    if (!this._connection) return;
    const result = await umbOpenModal(this, CONTENT_STUDIO_AI_CONSENT_MODAL, { data: { connection: this._connection } }).catch(() => undefined);
    if (!result?.saved) return;
    await this.#checkConnection(this.#begin()).catch((error) => this.#failed(error));
  }

  async #run(): Promise<void> {
    if (this._phase !== "idle" || !this._connection) return;
    const signal = this.#begin();
    this._added = false;
    try {
      if (this.canRead) await this.#readWebsite(signal);
      if (signal.aborted) return;
      if (!this.#useful.length) {
        this.#notify({ kind: "validation", text: this.#term(this.canRead ? "bpAiNothingRead" : "bpAiNoRightToRead") });
        return;
      }
      this._phase = "asking";
      await this.#askForSuggestions(signal);
    } catch (error) {
      if (!signal.aborted) this.#failed(error);
    } finally {
      if (!signal.aborted) {
        this._phase = "idle";
        this.#jobId = "";
      }
    }
  }

  async #readWebsite(signal: AbortSignal): Promise<void> {
    this._phase = "reading";
    this._pages = 0;
    const scope = { siteRootKey: this.siteRootKey, culture: this.language || null };
    const found = await discoverKnowledgeSources(
      this.profileId,
      { ...scope, includeDescendants: true, maxDescendants: PAGES_TO_READ },
      this.#auth,
      signal,
    );
    // Pages that were read before are only read again when that is asked for.
    const known = new Set(this.#useful.map((source) => source.contentKey));
    const contentKeys = found.candidates.map((c) => c.contentKey).filter((key) => this._readAgain || !known.has(key));
    if (!contentKeys.length) return;
    this._pages = contentKeys.length;
    const job = await startKnowledgeExtractionJob(
      this.profileId,
      { ...scope, contentKeys, idempotencyKey: crypto.randomUUID() },
      this.#auth,
      signal,
    );
    const done = await pollKnowledgeExtractionJobUntilTerminal(this.profileId, job.id, this.#auth, { signal });
    if (done.state === "Failed") throw new ContentStudioRequestError(400, "", undefined, done.failureMessage || this.#term("biKnowledgeExtractFailed"));
    this._readAgain = false;
    await this.#loadSources(signal);
  }

  async #askForSuggestions(signal: AbortSignal): Promise<void> {
    const job = await startBusinessDiscovery(
      this.profileId,
      { ...this.#request(), idempotencyKey: createBusinessDiscoveryIdempotencyKey(), expectedProfileRevision: this.profileRevision },
      this.#auth,
      signal,
    );
    this.#jobId = job.id;
    const done = await pollBusinessDiscoveryJobUntilTerminal(this.profileId, job.id, this.#auth, { signal });
    if (done.state === "Cancelled") return;
    if (done.state !== "Completed" || !done.proposalId) {
      this.#notify({ kind: "validation", text: done.failureMessage || this.#term("bpAiFailed") });
      return;
    }
    if (!this.canReview) {
      this.#notify({ kind: "message", text: this.#term("bpAiForReviewer") });
      return;
    }
    this._proposal = await fetchBusinessDiscoveryProposal(this.profileId, done.proposalId, this.#auth, signal);
  }

  async #stop(): Promise<void> {
    const job = this.#jobId;
    this.#work?.abort();
    this._phase = "idle";
    this.#jobId = "";
    if (job) await cancelBusinessDiscoveryJob(this.profileId, job, this.#auth).catch(() => undefined);
  }

  async #decide(decisions: BusinessDiscoveryItemDecision[], add: boolean): Promise<void> {
    const proposal = this._proposal;
    if (!proposal || this._adding) return;
    this._adding = true;
    try {
      const result = await addSuggestions(proposal, decisions, add ? this.profileRevision : undefined, this.#auth);
      // What could not be added stays in view. Without that, and with nothing left to choose, the start returns.
      this._proposal = openSuggestions(result.suggestions).length || couldNotAdd(result.suggestions).length ? result : undefined;
      this._added = add;
      if (add) this.dispatchEvent(new CustomEvent("umbfy-bi-discovery-applied"));
    } catch (error) {
      this.#failed(error);
      // The choices may be stored although adding them failed, so the next try needs the current version.
      const fresh = await fetchBusinessDiscoveryProposal(this.profileId, proposal.id, this.#auth).catch(() => undefined);
      if (fresh) this._proposal = fresh;
    } finally {
      this._adding = false;
    }
  }

  override render() {
    if (this._loading) return html`<uui-loader aria-label=${this.#term("biLoading")}></uui-loader>`;
    if (this._loadFailed) {
      return html`<uui-box>
        <p role="alert">${this.#term("biFailed")}</p>
        <uui-button look="secondary" label=${this.#term("biRetry")} @click=${() => void this.#load()}></uui-button>
      </uui-box>`;
    }
    return html`${this._added
        ? html`<uui-box>
            <p class="good" role="status">${this.#term("bpAiAdded")}</p>
          </uui-box>`
        : nothing}
      ${this._proposal
        ? html`<umbfy-content-studio-profile-suggestions
            .proposal=${this._proposal}
            .sourceNames=${this._sourceNames}
            .busy=${this._adding}
            @profile-suggestions-add=${(e: CustomEvent) => void this.#decide(e.detail.decisions, true)}
            @profile-suggestions-dismiss=${(e: CustomEvent) => void this.#decide(e.detail.decisions, false)}
          ></umbfy-content-studio-profile-suggestions>`
        : nothing}
      ${this._proposal && openSuggestions(this._proposal.suggestions).length
        ? nothing
        : this.canRun
          ? this.#renderStart()
          : html`<uui-box headline=${this.#term("bpStepAi")}><p>${this.#term("bpAiNothingWaiting")}</p></uui-box>`}`;
  }

  #renderStart() {
    return html`<uui-box headline=${this.#term("bpStepAi")}>
      <p>${this.#term("bpAiIntro")}</p>
      <ol>
        <li>${this.#term("bpAiStep1", this.siteName)}</li>
        <li>${this.#term("bpAiStep2")}</li>
        <li>${this.#term("bpAiStep3")}</li>
      </ol>
      ${this.#renderAction()}
    </uui-box>`;
  }

  #renderAction() {
    if (this._phase !== "idle") {
      return html`<div class="working" role="status">
        <uui-loader-circle></uui-loader-circle>
        <span>${this._phase === "reading" ? this.#term("bpAiReading", this._pages || "…") : this.#term("bpAiAsking")}</span>
        <uui-button look="secondary" label=${this.#term("bpAiStop")} @click=${() => void this.#stop()}></uui-button>
      </div>`;
    }
    if (!this._connection) {
      return html`<p>${this.#term("bpAiNoConnection")}</p>
        <uui-button look="primary" href="/umbraco/section/content-studio/view/ai-connectors" label=${this.#term("bpAiConnect")}></uui-button>`;
    }
    const receiver = this._connection.displayName;
    return html`${this._connections.length > 1
        ? html`<label class="choice">
            <strong>${this.#term("bpAiWhich")}</strong>
            <select
              @change=${(e: Event) => {
                this._connection = this._connections.find((c) => c.id === (e.target as HTMLSelectElement).value);
                void this.#checkConnection(this.#begin()).catch((error) => this.#failed(error));
              }}
            >
              ${selectOptions(this._connections.map((c) => ({ name: c.displayName, value: c.id, selected: c.id === this._connection?.id })))}
            </select>
          </label>`
        : nothing}
      ${this._check?.requiresConsent
        ? html`<div class="permission">
            <div>
              <strong>${this.#term("bpAiPermissionTitle", receiver)}</strong>
              <p>${this.#term("bpAiPermissionBody")}</p>
            </div>
            <uui-button look="primary" label=${this.#term("aiConsentGive")} @click=${() => void this.#givePermission()}></uui-button>
          </div>`
        : html`<p class="muted">${this.#term("bpAiSentTo", receiver, this._check?.destinationHost ?? this._connection.endpointHost)}</p>
            <uui-button
              look="primary"
              color="positive"
              data-testid="cs-profile-ai-start"
              label=${this.#term("bpAiRun")}
              ?disabled=${!this._check || !this._wanted.size}
              @click=${() => void this.#run()}
            ></uui-button>`}
      ${this.#renderOptions()}`;
  }

  #renderOptions() {
    return html`<details>
      <summary>${this.#term("bpAiOptions")}</summary>
      <div class="options">
        <uui-toggle
          label=${this.#term("bpAiUseAnswers")}
          .checked=${this._useAnswers}
          @change=${(e: Event) => (this._useAnswers = (e.target as HTMLInputElement).checked)}
        ></uui-toggle>
        ${this.canRead && this.#useful.length
          ? html`<uui-toggle
              label=${this.#term("bpAiReadAgain")}
              .checked=${this._readAgain}
              @change=${(e: Event) => (this._readAgain = (e.target as HTMLInputElement).checked)}
            ></uui-toggle>`
          : nothing}
        <fieldset>
          <legend>${this.#term("bpAiLookFor")}</legend>
          ${this._scopes.map(
            (scope) => html`<uui-checkbox
              label=${discoveryScopeLabel((t) => this.localize.term(t), scope)}
              .checked=${this._wanted.has(scope)}
              @change=${(e: Event) => {
                const next = new Set(this._wanted);
                if ((e.target as HTMLInputElement).checked) next.add(scope);
                else next.delete(scope);
                this._wanted = next;
              }}
            ></uui-checkbox>`,
          )}
        </fieldset>
      </div>
    </details>`;
  }

  static override styles = [
    contentStudioSelectStyles,
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-5);
      }

      p:first-child {
        margin-top: 0;
      }

      ol {
        padding-left: 1.2rem;
        line-height: 1.8;
      }

      .muted {
        color: var(--uui-color-text-alt);
        font-size: var(--uui-type-small-size);
      }

      .good {
        margin: 0;
        color: var(--uui-color-positive-standalone);
      }

      .working {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-4);
      }

      .working span {
        flex: 1;
      }

      .choice {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-2);
        max-width: 24rem;
        margin-bottom: var(--uui-size-space-4);
      }

      .permission {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--uui-size-space-4);
        padding: var(--uui-size-space-4);
        border: 1px solid var(--uui-color-border);
        border-left: 4px solid var(--uui-color-warning-standalone, #a17700);
        border-radius: var(--uui-border-radius);
      }

      .permission > div {
        flex: 1 1 20rem;
      }

      .permission p {
        margin: var(--uui-size-space-1) 0 0;
      }

      details {
        margin-top: var(--uui-size-space-5);
      }

      summary {
        font-weight: 600;
        cursor: pointer;
      }

      .options {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
        margin-top: var(--uui-size-space-4);
      }

      fieldset {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(15rem, 1fr));
        gap: var(--uui-size-space-2);
        margin: 0;
        padding: 0;
        border: 0;
      }

      legend {
        margin-bottom: var(--uui-size-space-2);
        font-weight: 600;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-bi-discovery": ContentStudioBiDiscoveryElement;
  }
}
