import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, property, state, type PropertyValues } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { fetchAiChoices, type AiChoices, type AiJobModel } from "../../api/content-studio-ai-models.api.js";
import { formatContentStudioValidationError, type ContentStudioAuthConfig } from "../../api/content-studio-http.js";
import { cancelGenerationJob, createJobIdempotencyKey, isTerminalJobState } from "../../api/content-studio-jobs.api.js";
import { fetchContentStudioLanguagesResult, type ContentStudioLanguage } from "../../api/content-studio-languages.js";
import {
  applyTranslation,
  fetchTranslation,
  previewTranslation,
  rejectTranslation,
  startTranslation,
  type TranslationPreview,
  type TranslationRequest,
  type TranslationText,
  type TranslationView,
} from "../../api/content-studio-translations.api.js";
import { pollGenerationJobUntilTerminal } from "../../api/job-polling.js";
import { defaultModel, modelsFor, noModelTerm } from "./ai-model-choice.js";
import "./content-studio-ai-model-select.element.js";
import { EMPTY_GUID } from "./content-studio-ai-workspace.helpers.js";
import { PAGE_QUALITY_TERMS, plainText } from "./page-content.helpers.js";
import { DestinationRequestGate, documentEditorHref } from "./studio-destination.shared.js";
import { acceptedTextIds, canAccept, groupTexts, skippedByReason, TRANSLATION_SKIP_TERMS } from "./translation.helpers.js";
import { contentStudioSelectStyles, selectOptions } from "../../ui/select.js";
import "../plan/content-studio-plan.element.js";

/** The same review is used for a translation and for better text in the same language. */
const WORDS = {
  translation: {
    changed: "contentStudio_translationChanged",
    failed: "contentStudio_translationFailed",
    use: "contentStudio_translationUse",
    saved: "contentStudio_translationSaved",
    rejected: "contentStudio_translationRejected",
    reject: "contentStudio_translationReject",
    saveHint: "contentStudio_translationSaveHint",
  },
  improvement: {
    changed: "contentStudio_betterTextChanged",
    failed: "contentStudio_betterTextFailed",
    use: "contentStudio_betterTextUse",
    saved: "contentStudio_betterTextSaved",
    rejected: "contentStudio_betterTextRejected",
    reject: "contentStudio_betterTextReject",
    saveHint: "contentStudio_betterTextSaveHint",
  },
};

/** Longer than the default job time limit, so the translation appears by itself when it is ready. */
const MAX_POLLS = 100;

/** Translates one page, or shows better text for it, side by side with the original. Accepted texts are saved as a draft. */
@customElement("umbfy-content-studio-translation")
export class ContentStudioTranslationElement extends UmbLitElement {
  @property({ attribute: false })
  siteRootKey = "";

  @property({ attribute: false })
  contentKey = "";

  @property({ attribute: false })
  pageName = "";

  @property({ attribute: false })
  sourceCulture = "";

  /** Opens a finished translation for review, without the form to start a new one. */
  @property({ attribute: false })
  proposalId = "";

  @state()
  private _languages: ContentStudioLanguage[] = [];

  @state()
  private _choices?: AiChoices;

  @state()
  private _source = "";

  @state()
  private _target = "";

  @state()
  private _model?: AiJobModel;

  @state()
  private _replace = false;

  @state()
  private _busy = false;

  @state()
  private _preview?: TranslationPreview;

  @state()
  private _jobId?: string;

  @state()
  private _view?: TranslationView;

  @state()
  private _excluded: ReadonlySet<string> = new Set();

  @state()
  private _message?: string;

  #gate = new DestinationRequestGate();

  protected override willUpdate(changed: PropertyValues<this>) {
    if (changed.has("contentKey") || changed.has("siteRootKey") || changed.has("proposalId")) {
      this.#reset();
      this._view = undefined;
      if (this.proposalId) void this.#open(this.proposalId);
      else if (this.contentKey) void this.#load();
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

  get #request(): TranslationRequest {
    return {
      siteRootKey: this.siteRootKey,
      contentKey: this.contentKey,
      sourceCulture: this._source,
      targetCulture: this._target,
      providerConnectionId: this._model?.connectionId ?? "",
      modelId: this._model?.modelId ?? "",
      replaceExisting: this._replace,
    };
  }

  #reset() {
    this.#gate.abort();
    this._busy = false;
    this._preview = undefined;
    this._jobId = undefined;
    this._message = undefined;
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

  #load = () =>
    this.#run(async (signal, isCurrent) => {
      const [languages, choices] = await Promise.all([
        fetchContentStudioLanguagesResult(this.#auth, signal),
        fetchAiChoices(this.siteRootKey, this.#auth, signal),
      ]);
      if (!isCurrent()) return;
      if (languages.failed) this._message = this.localize.term("contentStudio_statusFailed");
      this._languages = languages.languages;
      this._choices = choices;
      this._model = defaultModel(choices, "translate");
      this._source =
        this.sourceCulture || (languages.languages.find((l) => l.isDefault) ?? languages.languages[0])?.isoCode || "";
      this._target = languages.languages.find((l) => l.isoCode !== this._source)?.isoCode ?? "";
    });

  #open = (proposalId: string) =>
    this.#run(async (signal, isCurrent) => {
      const view = await fetchTranslation(proposalId, this.#auth, signal);
      if (isCurrent()) this._view = view;
    });

  #check = () =>
    this.#run(async (signal, isCurrent) => {
      const preview = await previewTranslation(this.#request, this.#auth, signal);
      if (isCurrent()) this._preview = preview;
    });

  #translate = () =>
    this.#run(async (signal, isCurrent) => {
      const confirmationBound = this._preview?.confirmationBound;
      if (!confirmationBound) return;
      this._preview = undefined;
      const job = await startTranslation(
        { ...this.#request, confirmationBound, idempotencyKey: createJobIdempotencyKey() },
        this.#auth,
        signal,
      );
      if (!isCurrent()) return;
      this._jobId = job.id;
      try {
        const finished = await pollGenerationJobUntilTerminal(this.#auth, job.id, { signal, maxAttempts: MAX_POLLS });
        if (!isCurrent()) return;
        if (finished.proposalId && finished.proposalId !== EMPTY_GUID) {
          const view = await fetchTranslation(finished.proposalId, this.#auth, signal);
          if (!isCurrent()) return;
          this._excluded = new Set();
          this._view = view;
        } else {
          this._message = isTerminalJobState(finished.state)
            ? finished.failureMessage || this.localize.term("contentStudio_statusFailed")
            : this.localize.term("contentStudio_translationStillRunning");
        }
      } finally {
        if (isCurrent()) this._jobId = undefined;
      }
    });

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

  #save = () =>
    this.#run(async (signal, isCurrent) => {
      const view = this._view;
      if (!view) return;
      try {
        const saved = await applyTranslation(
          view.proposalId,
          { expectedRevision: view.proposalRevision, acceptedTextIds: acceptedTextIds(view, this._excluded) },
          this.#auth,
          signal,
        );
        if (isCurrent()) this._view = saved;
      } catch (error) {
        // Load the stored state, so the reviewer sees which texts changed and can save the others.
        const stored = await fetchTranslation(view.proposalId, this.#auth, signal).catch(() => undefined);
        if (isCurrent() && stored) this._view = stored;
        if (stored?.state !== "Applied") throw error;
      }
    });

  #reject = () =>
    this.#run(async (signal, isCurrent) => {
      const view = this._view;
      if (!view) return;
      const rejected = await rejectTranslation(view.proposalId, view.proposalRevision, this.#auth, signal);
      if (isCurrent()) this._view = rejected;
    });

  #toggle(id: string, include: boolean) {
    const next = new Set(this._excluded);
    if (include) next.delete(id);
    else next.add(id);
    this._excluded = next;
  }

  /** Any other choice needs a new check, because the confirmation covers exactly what was shown. */
  #choose(change: () => void) {
    change();
    this._preview = undefined;
    this._message = undefined;
  }

  #select(id: string, term: string, value: string, options: { name: string; value: string }[], pick: (value: string) => void) {
    return html`<div class="field">
      <uui-label for=${id}>${this.localize.term(term)}</uui-label>
      <select
        id=${id}
        aria-label=${this.localize.term(term)}
        ?disabled=${this._busy}
        @change=${(e: Event) => this.#choose(() => pick((e.target as HTMLSelectElement).value))}
      >${selectOptions(options.map((o) => ({ ...o, selected: o.value === value })))}</select>
    </div>`;
  }

  #renderChoices() {
    const languages = this._languages.map((l) => ({ name: l.name, value: l.isoCode }));
    return html`<div class="choices">
        ${this.#select("cs-tr-source", "contentStudio_translationFrom", this._source, languages, (v) => {
          this._source = v;
          if (this._target === v) this._target = this._languages.find((l) => l.isoCode !== v)?.isoCode ?? "";
        })}
        ${this.#select("cs-tr-target", "contentStudio_translationTo", this._target, languages.filter((l) => l.value !== this._source), (v) => (this._target = v))}
        <umbfy-content-studio-ai-model-select
          .models=${modelsFor(this._choices, "translate")}
          .order=${this._choices?.tasks.translate ?? []}
          .value=${this._model}
          ?disabled=${this._busy}
          @umbfy-ai-model-change=${(e: CustomEvent<AiJobModel>) => this.#choose(() => (this._model = e.detail))}
        ></umbfy-content-studio-ai-model-select>
      </div>
      <uui-checkbox
        label=${this.localize.term("contentStudio_translationReplace")}
        ?disabled=${this._busy}
        .checked=${this._replace}
        @change=${(e: Event) => this.#choose(() => (this._replace = (e.target as HTMLInputElement).checked))}
      ></uui-checkbox>`;
  }

  #renderPreview(preview: TranslationPreview) {
    return html`<dl class="counts">
        <dt>${this.localize.term("contentStudio_translationMissing")}</dt>
        <dd>${preview.missingTexts}</dd>
        <dt>${this.localize.term("contentStudio_translationOutdated")}</dt>
        <dd>${preview.outdatedTexts}</dd>
        <dt>${this.localize.term("contentStudio_translationExisting")}</dt>
        <dd>${preview.existingTexts}</dd>
      </dl>
      ${preview.skipped.length
        ? html`<h4>${this.localize.term("contentStudio_translationSkipped")}</h4>
            <ul>
              ${skippedByReason(preview.skipped).map(
                ({ reason, fields }) => html`<li>${this.localize.term(TRANSLATION_SKIP_TERMS[reason])} ${fields.join(", ")}</li>`,
              )}
            </ul>`
        : nothing}
      ${preview.textsToTranslate === 0
        ? html`<p role="status">${this.localize.term("contentStudio_translationNothing")}</p>`
        : html`<p>${this.localize.term("contentStudio_pageContentEstimate")}: ${preview.estimatedUsage} tokens</p>
            ${preview.continuesWith.length
              ? html`<p>${this.localize.term("contentStudio_aiModelContinues", preview.continuesWith.join(", "))}</p>`
              : nothing}
            <uui-button
              look="primary"
              data-testid="cs-translation-confirm"
              ?disabled=${this._busy}
              label=${this.localize.term("contentStudio_translationConfirm")}
              @click=${this.#translate}
            ></uui-button>`}`;
  }

  #words = (view: TranslationView) => WORDS[view.improvement ? "improvement" : "translation"];

  #renderText(view: TranslationView, text: TranslationText) {
    const name = text.name || this.localize.term("contentStudio_translationPageName");
    const changed = view.changedTextIds.includes(text.id);
    const heading = (term: string) =>
      view.improvement ? html`<div class="muted">${this.localize.term(term)}</div>` : nothing;
    return html`<div class="text" data-testid=${`cs-translation-text-${text.id}`}>
      <h4>${name}</h4>
      <div class="columns">
        <div lang=${view.sourceCulture || nothing}>
          ${heading("contentStudio_betterTextNow")}
          <div class="copy">${plainText(text.kind, text.source)}</div>
        </div>
        <div lang=${view.targetCulture || nothing}>
          ${heading("contentStudio_betterTextSuggested")}
          <div class="copy">${plainText(text.kind, text.translation)}</div>
        </div>
      </div>
      ${text.shared ? html`<p class="muted">${this.localize.term("contentStudio_betterTextShared")}</p>` : nothing}
      ${text.existing
        ? html`<details>
            <summary>${this.localize.term("contentStudio_translationCurrent")}</summary>
            <div lang=${view.targetCulture} class="copy">${plainText(text.kind, text.existing)}</div>
          </details>`
        : nothing}
      ${text.findings.length
        ? html`<ul class="findings">
            ${text.findings.map((f) => html`<li>${this.localize.term(PAGE_QUALITY_TERMS[f.rule])} <em>${f.detail}</em></li>`)}
          </ul>`
        : nothing}
      ${changed
        ? html`<p class="problem">${this.localize.term(this.#words(view).changed)}</p>`
        : text.translation.length === 0
          ? html`<p class="problem">${this.localize.term(this.#words(view).failed)} ${text.failureMessage ?? ""}</p>`
          : nothing}
      ${canAccept(view, text)
        ? html`<uui-checkbox
            label=${`${this.localize.term(this.#words(view).use)}: ${name}`}
            ?disabled=${this._busy}
            .checked=${!this._excluded.has(text.id)}
            @change=${(e: Event) => this.#toggle(text.id, (e.target as HTMLInputElement).checked)}
          ></uui-checkbox>`
        : nothing}
    </div>`;
  }

  #renderReview(view: TranslationView) {
    if (view.state === "Applied")
      return html`<uui-box data-testid="cs-translation-saved">
        <p role="status">${this.localize.term(this.#words(view).saved)}</p>
        <uui-button
          look="primary"
          href=${documentEditorHref(
            view.contentKey,
            view.targetCulture ? { kind: "culture", culture: view.targetCulture } : { kind: "invariant" },
          )}
          label=${this.localize.term("contentStudio_pageContentOpen")}
        ></uui-button>
      </uui-box>`;
    if (view.state === "Rejected")
      return html`<uui-box data-testid="cs-translation-rejected">
        <p role="status">${this.localize.term(this.#words(view).rejected)}</p>
      </uui-box>`;
    return html`${groupTexts(view.texts).map(
        (g) => html`<uui-box headline=${g.name || this.localize.term("contentStudio_translationPageFields")}>
          ${g.texts.map((t) => this.#renderText(view, t))}
        </uui-box>`,
      )}
      <div>
        <uui-button
          look="primary"
          color="positive"
          data-testid="cs-translation-save"
          ?disabled=${this._busy || acceptedTextIds(view, this._excluded).length === 0}
          label=${this.localize.term("contentStudio_translationSave")}
          @click=${this.#save}
        ></uui-button>
        <uui-button
          look="secondary"
          data-testid="cs-translation-reject"
          ?disabled=${this._busy}
          label=${this.localize.term(this.#words(view).reject)}
          @click=${this.#reject}
        ></uui-button>
        <p class="muted">${this.localize.term(this.#words(view).saveHint)}</p>
      </div>`;
  }

  #renderStatus() {
    return html`${this._busy ? html`<uui-loader></uui-loader>` : nothing}
      ${this._message ? html`<p role="alert" class="problem">${this._message}</p>` : nothing}`;
  }

  override render() {
    if (this.proposalId) return html`${this.#renderStatus()} ${this._view ? this.#renderReview(this._view) : nothing}`;
    const ready = this._source && this._target && this._source !== this._target && this._model;
    return html`
      <uui-box
        headline=${`${this.localize.term("contentStudio_translationTitle")}: ${this.pageName}`}
        data-testid="cs-translation"
      >
        <p>${this.localize.term("contentStudio_translationIntro")}</p>
        <umbfy-content-studio-plan topic="translation"></umbfy-content-studio-plan>
        ${this._choices?.blocked ? html`<p role="status">${this.localize.term(noModelTerm(this._choices))}</p>` : nothing}
        ${this.#renderChoices()}
        ${this._preview
          ? this.#renderPreview(this._preview)
          : html`<p>
              <uui-button
                look=${this._view ? "secondary" : "primary"}
                data-testid="cs-translation-check"
                ?disabled=${this._busy || !ready}
                label=${this.localize.term("contentStudio_translationCheck")}
                @click=${this.#check}
              ></uui-button>
            </p>`}
        ${this._jobId
          ? html`<p role="status">${this.localize.term("contentStudio_translationRunning")}</p>
              <uui-button
                look="secondary"
                label=${this.localize.term("contentStudio_pageContentCancel")}
                @click=${() => void this.#cancel()}
              ></uui-button>`
          : nothing}
        ${this.#renderStatus()}
      </uui-box>
      ${this._view ? this.#renderReview(this._view) : nothing}
    `;
  }

  static override styles = [
    contentStudioSelectStyles,
    UmbTextStyles,
    css`
      :host {
        display: flex;
        flex-direction: column;
        gap: var(--uui-size-space-4);
      }
      .choices {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-space-4);
        margin-bottom: var(--uui-size-space-3);
      }
      .field {
        display: grid;
        gap: var(--uui-size-space-1);
      }
      .counts {
        display: grid;
        grid-template-columns: max-content auto;
        gap: var(--uui-size-space-1) var(--uui-size-space-4);
      }
      .counts dd {
        margin: 0;
      }
      .text + .text {
        border-top: 1px solid var(--uui-color-border);
        margin-top: var(--uui-size-space-4);
      }
      .columns {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(18rem, 1fr));
        gap: var(--uui-size-space-5);
      }
      .copy {
        white-space: pre-line;
        overflow-wrap: anywhere;
      }
      .text > uui-checkbox {
        display: flex;
        margin-top: var(--uui-size-space-3);
      }
      .findings {
        color: var(--uui-color-warning-standalone, var(--uui-color-danger));
        padding-left: 1.2rem;
      }
      .muted {
        color: var(--uui-color-text-alt);
      }
      .problem {
        color: var(--uui-color-danger);
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-translation": ContentStudioTranslationElement;
  }
}
