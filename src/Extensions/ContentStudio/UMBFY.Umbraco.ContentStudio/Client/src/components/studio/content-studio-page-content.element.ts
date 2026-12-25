import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import {
  css,
  customElement,
  html,
  nothing,
  property,
  state,
  type PropertyValues,
} from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import {
  approveGeneratedPicture,
  createPageDraft,
  estimatePageContent,
  fetchGeneratedPictureFile,
  fetchGeneratedPictures,
  fetchPageContent,
  fetchPageLinks,
  fetchPagePictures,
  generatePicture,
  rewritePageSection,
  startPageContent,
  type GeneratedPicture,
  type GeneratedPictures,
  type PageContentSection,
  type PageContentValue,
  type PageContentView,
  type PageLinkSlot,
  type PagePictureSlot,
  type PageQualityFinding,
} from "../../api/content-studio-page-content.api.js";
import {
  cancelGenerationJob,
  createJobIdempotencyKey,
  isTerminalJobState,
  type GenerationJobView,
} from "../../api/content-studio-jobs.api.js";
import { pollGenerationJobUntilTerminal } from "../../api/job-polling.js";
import { formatContentStudioValidationError, type ContentStudioAuthConfig } from "../../api/content-studio-http.js";
import { EMPTY_GUID } from "./content-studio-ai-workspace.helpers.js";
import { DestinationRequestGate, documentEditorHref } from "./studio-destination.shared.js";
import "./content-studio-page-link.element.js";
import type { PictureOrder } from "./content-studio-page-picture.element.js";
import "./content-studio-page-picture.element.js";
import {
  chosenLinks,
  chosenPictures,
  findingsFor,
  gapsWithoutControl,
  generatedFor,
  includedSections,
  PAGE_CONTENT_GAP_TERMS,
  PAGE_QUALITY_TERMS,
  pictureId,
  plainText,
  type LinkChoice,
  type PictureChoice,
} from "./page-content.helpers.js";

/** Longer than the default job time limit, so the page appears by itself when it is ready. */
const MAX_POLLS = 100;

const NO_GENERATED: GeneratedPictures = { options: [], order: [], pictures: [] };

/** Writes an approved page plan, shows the result for review and creates the draft page. */
@customElement("umbfy-content-studio-page-content")
export class ContentStudioPageContentElement extends UmbLitElement {
  @property({ attribute: false })
  planProposalId = "";

  @property({ attribute: false })
  planRevision = 0;

  /** Opens a page that is already written, without its plan. */
  @property({ attribute: false })
  proposalId = "";

  @state()
  private _busy = false;

  @state()
  private _estimate?: { usage: number; confirmationBound: string };

  @state()
  private _jobId?: string;

  @state()
  private _view?: PageContentView;

  @state()
  private _excluded: ReadonlySet<string> = new Set();

  @state()
  private _pictures: PagePictureSlot[] = [];

  @state()
  private _choices: ReadonlyMap<string, PictureChoice> = new Map();

  @state()
  private _links: PageLinkSlot[] = [];

  @state()
  private _linkChoices: ReadonlyMap<string, LinkChoice> = new Map();

  @state()
  private _generated: GeneratedPictures = NO_GENERATED;

  /** True while the running job makes a picture instead of text. */
  @state()
  private _drawing = false;

  /** The section whose rewrite form is open. */
  @state()
  private _rewriting?: string;

  @state()
  private _message?: string;

  #instruction = "";

  #gate = new DestinationRequestGate();

  protected override willUpdate(changed: PropertyValues<this>) {
    if (changed.has("planProposalId") || changed.has("planRevision") || changed.has("proposalId")) {
      this.#gate.abort();
      this._busy = false;
      this._estimate = undefined;
      this._jobId = undefined;
      this._view = undefined;
      this._pictures = [];
      this._generated = NO_GENERATED;
      this._choices = new Map();
      this._links = [];
      this._linkChoices = new Map();
      this._drawing = false;
      this._rewriting = undefined;
      this._message = undefined;
      if (this.proposalId) void this.#open(this.proposalId);
    }
  }

  override disconnectedCallback() {
    this.#gate.abort();
    super.disconnectedCallback();
  }

  #auth = async (): Promise<ContentStudioAuthConfig> => {
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) throw new Error("Missing auth context");
    return { token: () => auth.getLatestToken(), credentials: "include" };
  };

  get #request() {
    return { planProposalId: this.planProposalId, expectedPlanRevision: this.planRevision };
  }

  async #run(work: (signal: AbortSignal, isCurrent: () => boolean) => Promise<void>) {
    const request = this.#gate.begin();
    this._busy = true;
    this._message = undefined;
    try {
      await work(request.signal, () => request.isCurrent());
    } catch (error) {
      if (request.isCurrent())
        this._message = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    } finally {
      if (request.isCurrent()) this._busy = false;
    }
  }

  #askEstimate = () =>
    this.#run(async (signal, isCurrent) => {
      const estimate = await estimatePageContent(this.#request, this.#auth, signal);
      if (isCurrent())
        this._estimate = { usage: estimate.estimatedUsage, confirmationBound: estimate.confirmationBound };
    });

  #write = () =>
    this.#run(async (signal, isCurrent) => {
      const confirmationBound = this._estimate?.confirmationBound;
      if (!confirmationBound) return;
      this._estimate = undefined;
      const job = await startPageContent(
        { ...this.#request, confirmationBound, idempotencyKey: createJobIdempotencyKey() },
        this.#auth,
        signal,
      );
      if (!isCurrent()) return;
      this._view = undefined;
      this._excluded = new Set();
      this._pictures = [];
      this._generated = NO_GENERATED;
      this._choices = new Map();
      this._links = [];
      this._linkChoices = new Map();
      await this.#follow(job, signal, isCurrent);
    });

  #rewrite = (sectionId: string) =>
    this.#run(async (signal, isCurrent) => {
      const view = this._view;
      if (!view) return;
      const job = await rewritePageSection(
        view.proposalId,
        sectionId,
        {
          expectedRevision: view.proposalRevision,
          instruction: this.#instruction,
          idempotencyKey: createJobIdempotencyKey(),
        },
        this.#auth,
        signal,
      );
      if (!isCurrent()) return;
      this._rewriting = undefined;
      // The current version stays on screen, and is still valid if the rewrite fails.
      await this.#follow(job, signal, isCurrent);
    });

  async #follow(job: GenerationJobView, signal: AbortSignal, isCurrent: () => boolean) {
    this._jobId = job.id;
    try {
      const finished = await pollGenerationJobUntilTerminal(this.#auth, job.id, { signal, maxAttempts: MAX_POLLS });
      if (!isCurrent()) return;
      if (finished.proposalId && finished.proposalId !== EMPTY_GUID) {
        const view = await fetchPageContent(finished.proposalId, this.#auth, signal);
        if (!isCurrent()) return;
        this._view = view;
        await this.#loadChoices(view.proposalId, signal, isCurrent);
      } else {
        this._message = isTerminalJobState(finished.state)
          ? finished.failureMessage || this.localize.term("contentStudio_statusFailed")
          : this.localize.term("contentStudio_pageContentStillRunning");
      }
    } finally {
      if (isCurrent()) this._jobId = undefined;
    }
  }

  #open = (proposalId: string) =>
    this.#run(async (signal, isCurrent) => {
      const view = await fetchPageContent(proposalId, this.#auth, signal);
      if (!isCurrent()) return;
      this._view = view;
      if (!view.createdDocumentKey) await this.#loadChoices(proposalId, signal, isCurrent);
    });

  /** Pictures and links are optional: without them the reviewer can still create the page. */
  async #loadChoices(proposalId: string, signal: AbortSignal, isCurrent: () => boolean) {
    try {
      const [pictures, links, generated] = await Promise.all([
        fetchPagePictures(proposalId, this.#auth, signal),
        fetchPageLinks(proposalId, this.#auth, signal),
        fetchGeneratedPictures(proposalId, this.#auth, signal).catch(() => NO_GENERATED),
      ]);
      if (!isCurrent()) return;
      this._pictures = pictures;
      this._links = links;
      this._generated = generated;
    } catch {
      if (!isCurrent()) return;
      this._pictures = [];
      this._links = [];
      this._message = this.localize.term("contentStudio_pagePictureLoadFailed");
    }
  }

  #generate = (slot: PagePictureSlot, { description, model }: PictureOrder) =>
    this.#run(async (signal, isCurrent) => {
      const view = this._view;
      if (!view) return;
      const job = await generatePicture(
        view.proposalId,
        {
          sectionId: slot.sectionId,
          slot: slot.slot,
          description,
          providerConnectionId: model?.connectionId,
          modelId: model?.modelId,
          idempotencyKey: createJobIdempotencyKey(),
        },
        this.#auth,
        signal,
      );
      if (!isCurrent()) return;
      this._jobId = job.id;
      this._drawing = true;
      try {
        const finished = await pollGenerationJobUntilTerminal(this.#auth, job.id, { signal, maxAttempts: MAX_POLLS });
        if (!isCurrent()) return;
        if (finished.proposalId && finished.proposalId !== EMPTY_GUID) {
          const generated = await fetchGeneratedPictures(view.proposalId, this.#auth, signal);
          if (isCurrent()) this._generated = generated;
        } else {
          this._message = isTerminalJobState(finished.state)
            ? finished.failureMessage || this.localize.term("contentStudio_statusFailed")
            : this.localize.term("contentStudio_generatedPictureStillRunning");
        }
      } finally {
        if (isCurrent()) {
          this._jobId = undefined;
          this._drawing = false;
        }
      }
    });

  #approve = (slot: PagePictureSlot, picture: GeneratedPicture) =>
    this.#run(async (signal, isCurrent) => {
      const view = this._view;
      if (!view) return;
      const approved = await approveGeneratedPicture(view.proposalId, picture.id, this.#auth, signal);
      if (!isCurrent()) return;
      this._generated = { ...this._generated, pictures: this._generated.pictures.filter((p) => p.id !== picture.id) };
      // A first alternative text to correct: the reviewer has the picture in front of them.
      this.#choose(slot, { mediaKey: approved.mediaKey, altText: approved.description.slice(0, slot.maxAltTextLength) });
    });

  #loadGenerated = (id: string, signal: AbortSignal) =>
    fetchGeneratedPictureFile(this._view?.proposalId ?? "", id, this.#auth, signal);

  #choose(slot: PagePictureSlot, choice?: PictureChoice) {
    const next = new Map(this._choices);
    if (choice) next.set(pictureId(slot), choice);
    else next.delete(pictureId(slot));
    this._choices = next;
  }

  #chooseLink(slot: PageLinkSlot, choice?: LinkChoice) {
    const next = new Map(this._linkChoices);
    if (choice) next.set(pictureId(slot), choice);
    else next.delete(pictureId(slot));
    this._linkChoices = next;
  }

  async #cancel() {
    const id = this._jobId;
    if (!id) return;
    this._jobId = undefined;
    try {
      // The running poll sees the cancelled state and reports it.
      await cancelGenerationJob(this.#auth, id);
    } catch (error) {
      this._message = formatContentStudioValidationError(error, this.localize.term("contentStudio_statusFailed"));
    }
  }

  #create = () =>
    this.#run(async (signal, isCurrent) => {
      const view = this._view;
      if (!view) return;
      try {
        const created = await createPageDraft(
          view.proposalId,
          {
            expectedRevision: view.proposalRevision,
            acceptedSectionIds: includedSections(view.sections, this._excluded).map((s) => s.sectionId),
            pictures: chosenPictures(this._pictures, this._choices),
            links: chosenLinks(this._links, this._linkChoices),
          },
          this.#auth,
          signal,
        );
        if (isCurrent()) this._view = created;
      } catch (error) {
        // Load the stored state, so another try uses the current revision or shows a page that does exist.
        const stored = await fetchPageContent(view.proposalId, this.#auth, signal).catch(() => undefined);
        if (isCurrent() && stored) this._view = stored;
        if (!stored?.createdDocumentKey) throw error;
      }
    });

  #toggle(sectionId: string, include: boolean) {
    const next = new Set(this._excluded);
    if (include) next.delete(sectionId);
    else next.add(sectionId);
    this._excluded = next;
  }

  #renderValue(value: PageContentValue): unknown {
    return html`<dt>${value.name}</dt>
      <dd>
        ${value.items.length
          ? html`<ol>
              ${value.items.map((item) => html`<li><dl>${item.values.map((v) => this.#renderValue(v))}</dl></li>`)}
            </ol>`
          : plainText(value.kind, value.text)}
      </dd>`;
  }

  #renderGaps(sections: PageContentSection[], mandatoryOnly = false) {
    const gaps = sections.flatMap((s) =>
      (mandatoryOnly ? s.gaps : gapsWithoutControl(s, this._pictures, this._links)).filter((g) => g.mandatory || !mandatoryOnly).map((g) => ({ s, g })));
    if (!gaps.length) return nothing;
    return html`<ul class="gaps">
      ${gaps.map(
        ({ s, g }) => html`<li>
          ${mandatoryOnly ? `${s.name} – ` : ""}${this.localize.term(PAGE_CONTENT_GAP_TERMS[g.kind])}: ${g.propertyName}
          ${g.mandatory && !mandatoryOnly
            ? html`<uui-tag look="secondary">${this.localize.term("contentStudio_pageContentRequired")}</uui-tag>`
            : nothing}
        </li>`,
      )}
    </ul>`;
  }

  #renderFindings(findings: PageQualityFinding[]) {
    if (!findings.length) return nothing;
    return html`<ul class="findings">
      ${findings.map(
        (f) => html`<li class=${f.severity}>
          ${this.localize.term(f.severity === "warning" ? "contentStudio_pageQualityWarning" : "contentStudio_pageQualityInfo")}:
          ${this.localize.term(PAGE_QUALITY_TERMS[f.rule])} ${f.detail ? html`<em>${f.detail}</em>` : nothing}
        </li>`,
      )}
    </ul>`;
  }

  #renderRewrite(section: PageContentSection) {
    if (section.state === "no-text") return nothing;
    if (this._rewriting !== section.sectionId)
      return html`<uui-button
        look="secondary"
        ?disabled=${this._busy}
        label=${this.localize.term("contentStudio_pageContentRewrite")}
        @click=${() => {
          this.#instruction = "";
          this._rewriting = section.sectionId;
        }}
      ></uui-button>`;
    return html`<div class="rewrite">
      <uui-textarea
        label=${this.localize.term("contentStudio_pageContentRewriteInstruction")}
        placeholder=${this.localize.term("contentStudio_pageContentRewriteInstruction")}
        maxlength="1000"
        @input=${(e: Event) => (this.#instruction = String((e.target as HTMLInputElement).value))}
      ></uui-textarea>
      <uui-button
        look="primary"
        ?disabled=${this._busy}
        label=${this.localize.term("contentStudio_pageContentRewriteStart")}
        @click=${() => void this.#rewrite(section.sectionId)}
      ></uui-button>
      <uui-button
        look="secondary"
        label=${this.localize.term("contentStudio_pageContentCancel")}
        @click=${() => (this._rewriting = undefined)}
      ></uui-button>
    </div>`;
  }

  #renderPictures(sectionId: string) {
    return this._pictures
      .filter((p) => p.sectionId === sectionId)
      .map(
        (p) => html`<umbfy-content-studio-page-picture
          .slotInfo=${p}
          .choice=${this._choices.get(pictureId(p))}
          ?disabled=${this._busy}
          .models=${this._generated.options}
          .order=${this._generated.order}
          .generated=${generatedFor(p, this._generated.pictures)}
          .loadGenerated=${this.#loadGenerated}
          @umbfy-picture-generate=${(e: CustomEvent<PictureOrder>) => void this.#generate(p, e.detail)}
          @umbfy-picture-approve=${(e: CustomEvent<GeneratedPicture>) => void this.#approve(p, e.detail)}
          @umbfy-picture-change=${(e: CustomEvent<PictureChoice | undefined>) => this.#choose(p, e.detail)}
        ></umbfy-content-studio-page-picture>`,
      );
  }

  #renderLinks(sectionId: string) {
    return this._links
      .filter((l) => l.sectionId === sectionId)
      .map(
        (l) => html`<umbfy-content-studio-page-link
          .slotInfo=${l}
          .choice=${this._linkChoices.get(pictureId(l))}
          ?disabled=${this._busy}
          @umbfy-link-change=${(e: CustomEvent<LinkChoice | undefined>) => this.#chooseLink(l, e.detail)}
        ></umbfy-content-studio-page-link>`,
      );
  }

  #renderSection(section: PageContentSection, included: boolean, findings: PageQualityFinding[]) {
    const name =
      section.sectionId === "$page" ? this.localize.term("contentStudio_pageContentPageFields") : section.name;
    const ticked = !this._excluded.has(section.sectionId);
    return html`<uui-box headline=${name} data-testid=${`cs-page-content-section-${section.sectionId}`}>
      ${section.purpose ? html`<p class="muted">${section.purpose}</p>` : nothing}
      ${section.state === "failed"
        ? html`<p class="problem">
            ${this.localize.term("contentStudio_pageContentSectionFailed")} ${section.failureMessage ?? ""}
          </p>`
        : html`<uui-checkbox
              label=${this.localize.term("contentStudio_pageContentInclude")}
              ?disabled=${this._busy}
              .checked=${ticked}
              @change=${(e: Event) => this.#toggle(section.sectionId, (e.target as HTMLInputElement).checked)}
            ></uui-checkbox>
            ${ticked && !included
              ? html`<p class="muted">${this.localize.term("contentStudio_pageContentParentExcluded")}</p>`
              : nothing}`}
      ${section.state === "no-text"
        ? html`<p class="muted">${this.localize.term("contentStudio_pageContentNoText")}</p>`
        : nothing}
      ${section.values.length ? html`<dl>${section.values.map((v) => this.#renderValue(v))}</dl>` : nothing}
      ${included ? html`${this.#renderPictures(section.sectionId)} ${this.#renderLinks(section.sectionId)}` : nothing}
      ${this.#renderFindings(findingsFor(findings, section.sectionId))} ${this.#renderGaps([section])}
      ${this.#renderRewrite(section)}
    </uui-box>`;
  }

  #renderCreated(view: PageContentView, documentKey: string) {
    const onPage = view.sections.filter((s) => view.acceptedSectionIds.includes(s.sectionId));
    const toDo = this.#renderGaps(onPage, true);
    return html`<uui-box data-testid="cs-page-content-created">
      <p role="status">${this.localize.term("contentStudio_pageContentCreated")}</p>
      ${toDo === nothing
        ? nothing
        : html`<h4>${this.localize.term("contentStudio_pageContentToDo")}</h4>${toDo}`}
      <uui-button
        look="primary"
        href=${documentEditorHref(documentKey)}
        label=${this.localize.term("contentStudio_pageContentOpen")}
      ></uui-button>
    </uui-box>`;
  }

  #renderReview(view: PageContentView) {
    const included = new Set(includedSections(view.sections, this._excluded).map((s) => s.sectionId));
    const page = findingsFor(view.findings);
    return html`${page.length
        ? html`<uui-box headline=${this.localize.term("contentStudio_pageQualityTitle")}>
            ${this.#renderFindings(page)}
          </uui-box>`
        : nothing}
      ${view.sections.map((s) => this.#renderSection(s, included.has(s.sectionId), view.findings))}
      <div>
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-page-content-create"
          ?disabled=${this._busy || ![...included].some((id) => id !== "$page")}
          label=${this.localize.term("contentStudio_pageContentCreate")}
          @click=${this.#create}
        ></uui-button>
        <p class="muted">${this.localize.term("contentStudio_pageContentCreateHint")}</p>
      </div>`;
  }

  override render() {
    const view = this._view;
    if (view?.createdDocumentKey) return this.#renderCreated(view, view.createdDocumentKey);
    return html`
      <uui-box headline=${this.localize.term("contentStudio_pageContentTitle")} data-testid="cs-page-content">
        ${this.proposalId
          ? html`<p>${view?.pageName ?? ""}</p>`
          : html`<p>${this.localize.term("contentStudio_pageContentIntro")}</p>`}
        ${this.proposalId ? nothing : this._estimate
          ? html`<p>${this.localize.term("contentStudio_pageContentEstimate")}: ${this._estimate.usage} tokens</p>
              <uui-button
                look="primary"
                data-testid="cs-page-content-confirm"
                ?disabled=${this._busy}
                label=${this.localize.term("contentStudio_pageContentConfirm")}
                @click=${this.#write}
              ></uui-button>`
          : html`<uui-button
              look=${view ? "secondary" : "primary"}
              data-testid="cs-page-content-write"
              ?disabled=${this._busy}
              label=${this.localize.term(view ? "contentStudio_pageContentWriteAgain" : "contentStudio_pageContentWrite")}
              @click=${this.#askEstimate}
            ></uui-button>`}
        ${this._jobId
          ? html`<p role="status">${this.localize.term(this._drawing ? "contentStudio_generatedPictureWorking" : "contentStudio_pageContentWriting")}</p>
              <uui-button
                look="secondary"
                label=${this.localize.term("contentStudio_pageContentCancel")}
                @click=${() => void this.#cancel()}
              ></uui-button>`
          : nothing}
        ${this._busy ? html`<uui-loader></uui-loader>` : nothing}
        ${this._message ? html`<p role="alert" class="problem">${this._message}</p>` : nothing}
      </uui-box>
      ${view ? this.#renderReview(view) : nothing}
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .problem {
        color: var(--uui-color-danger);
      }
      dt {
        font-weight: 700;
        margin-top: var(--uui-size-space-3);
      }
      dd {
        margin: 0;
        white-space: pre-line;
      }
      .findings .warning {
        color: var(--uui-color-warning-standalone, var(--uui-color-danger));
      }
      uui-box > uui-button:last-child,
      .rewrite {
        margin-top: var(--uui-size-space-4);
      }
      uui-checkbox {
        display: flex;
        margin-top: var(--uui-size-space-3);
      }
      .rewrite {
        display: grid;
        gap: var(--uui-size-space-3);
        justify-items: start;
      }
      .rewrite uui-textarea {
        width: 100%;
      }
      .findings,
      .gaps {
        padding-left: 1.2rem;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-page-content": ContentStudioPageContentElement;
  }
}
