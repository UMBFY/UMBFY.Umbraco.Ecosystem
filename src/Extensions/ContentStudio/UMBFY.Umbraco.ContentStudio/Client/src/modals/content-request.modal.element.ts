import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { fetchAiChoices, type AiChoices, type AiJobModel } from "../api/content-studio-ai-models.api.js";
import { ContentStudioRequestError, formatContentStudioValidationError } from "../api/content-studio-http.js";
import { fetchContentStudioInventoryItem } from "../api/content-studio-intelligence.api.js";
import { fetchContentStudioLanguagesResult, type ContentStudioLanguage } from "../api/content-studio-languages.js";
import {
  previewContentRequest,
  startContentRequest,
  type ContentRequest,
  type ContentRequestKind,
  type ContentRequestPreview,
} from "../api/content-studio-requests.api.js";
import { announceRequestChange, languageName, requestAuth, summarize } from "../components/requests/content-requests.shared.js";
import { defaultModel, modelsFor, noModelTerm } from "../components/studio/ai-model-choice.js";
import "../components/studio/content-studio-ai-model-select.element.js";
import { DestinationRequestGate } from "../components/studio/studio-destination.shared.js";
import { contentStudioSelectStyles, selectOptions, type SelectChoice } from "../ui/select.js";
import type { ContentRequestModalData } from "./content-request.modal.token.js";
import "../components/plan/content-studio-plan.element.js";

const OPERATIONS = [
  { value: "improve-existing", term: "contentStudio_requestFocusText" },
  { value: "seo", term: "contentStudio_requestFocusSeo" },
  { value: "social", term: "contentStudio_requestFocusSocial" },
  { value: "rewrite-brand-voice", term: "contentStudio_requestFocusBrand" },
];

/** Asks for work on a page. The work runs in the background, so the person can go on with something else. */
@customElement("umbfy-content-studio-request-modal")
export class ContentStudioRequestModalElement extends UmbModalBaseElement<ContentRequestModalData, undefined> {
  @state()
  private _pageName = "";

  @state()
  private _languages: ContentStudioLanguage[] = [];

  @state()
  private _choices?: AiChoices;

  @state()
  private _request: ContentRequest = {
    kind: "improve",
    contentKey: "",
    includePagesBelow: false,
    culture: "",
    targetCultures: [],
    operation: OPERATIONS[0].value,
    instructions: "",
    providerConnectionId: "",
    modelId: "",
    highPriority: false,
  };

  @state()
  private _preview?: ContentRequestPreview;

  @state()
  private _loaded = false;

  @state()
  private _busy = false;

  @state()
  private _message?: string;

  #auth = requestAuth(this);
  #gate = new DestinationRequestGate();
  #requestId = "";

  override connectedCallback() {
    super.connectedCallback();
    void this.#load();
  }

  override disconnectedCallback() {
    this.#gate.abort();
    super.disconnectedCallback();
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
      const contentKey = this.data?.contentKey ?? "";
      const [page, languages] = await Promise.all([
        fetchContentStudioInventoryItem(this.#auth, contentKey, undefined, signal).catch((error: unknown) => {
          if (error instanceof ContentStudioRequestError && error.status === 404) return undefined;
          throw error;
        }),
        fetchContentStudioLanguagesResult(this.#auth, signal),
      ]);
      if (!isCurrent()) return;
      if (!page) {
        this._message = this.localize.term("contentStudio_requestSaveFirst");
        return;
      }

      const choices = await fetchAiChoices(page.siteRootKey ?? "", this.#auth, signal);
      if (!isCurrent()) return;
      this._pageName = page.name;
      this._languages = languages.languages;
      this._choices = choices;
      const known = (culture?: string | null) => languages.languages.find((l) => l.isoCode === culture)?.isoCode;
      const culture =
        known(this.data?.culture) ?? (languages.languages.find((l) => l.isDefault) ?? languages.languages[0])?.isoCode ?? "";
      const operation = OPERATIONS.find((o) => o.value === this.data?.operation)?.value ?? this._request.operation;
      this._request = { ...this._request, contentKey, culture, operation, ...this.#startModel(this._request.kind) };
      this.#pickOnlyTarget();
      this._loaded = true;
    });

  /** Each kind of work starts with its own default model. */
  #startModel(kind: ContentRequestKind) {
    const model = defaultModel(this._choices, kind);
    return { providerConnectionId: model?.connectionId ?? "", modelId: model?.modelId ?? "" };
  }

  /** With two languages there is nothing to choose. */
  #pickOnlyTarget() {
    const others = this.#targets();
    const chosen = this._request.targetCultures.filter((c) => others.some((l) => l.isoCode === c));
    this._request = { ...this._request, targetCultures: others.length === 1 ? [others[0].isoCode] : chosen };
  }

  #targets = () => this._languages.filter((l) => l.isoCode !== this._request.culture);

  /** Any other choice needs a new check, because the confirmation covers exactly what was shown. */
  #choose(change: Partial<ContentRequest>) {
    this.#gate.abort();
    this._busy = false;
    this._request = { ...this._request, ...change };
    this._preview = undefined;
    this._message = undefined;
  }

  #check = () =>
    this.#run(async (signal, isCurrent) => {
      const preview = await previewContentRequest(this._request, this.#auth, signal);
      if (!isCurrent()) return;
      this.#requestId = crypto.randomUUID();
      this._preview = preview;
    });

  #start = () =>
    this.#run(async (signal, isCurrent) => {
      const confirmationBound = this._preview?.confirmationBound;
      if (!confirmationBound) return;
      const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
      let result;
      try {
        result = await startContentRequest(
          { ...this._request, requestId: this.#requestId, confirmationBound },
          this.#auth,
          signal,
        );
      } catch (error) {
        if (isCurrent() && error instanceof ContentStudioRequestError) this._preview = undefined;
        throw error;
      }
      announceRequestChange();
      if (!isCurrent()) return;
      notifications?.peek("positive", {
        data: {
          headline: this.localize.term("contentStudio_requestStarted", result.started),
          message: this.localize.term("contentStudio_requestStartedHint"),
        },
      });
      this.modalContext?.submit();
    });

  #select(id: string, term: string, choices: SelectChoice[], pick: (value: string) => void) {
    return html`<div class="field">
      <uui-label for=${id}>${this.localize.term(term)}</uui-label>
      <select id=${id} aria-label=${this.localize.term(term)} @change=${(e: Event) => pick((e.target as HTMLSelectElement).value)}>
        ${selectOptions(choices)}
      </select>
    </div>`;
  }

  #checkbox(label: string, checked: boolean, pick: (checked: boolean) => void, testId?: string) {
    return html`<uui-checkbox
      label=${label}
      data-testid=${testId ?? nothing}
      .checked=${checked}
      @change=${(e: Event) => pick((e.target as HTMLInputElement).checked)}
    ></uui-checkbox>`;
  }

  #renderKind() {
    const kinds: { value: ContentRequestKind; term: string }[] = [
      { value: "improve", term: "contentStudio_requestKindImprove" },
      { value: "translate", term: "contentStudio_requestKindTranslate" },
    ];
    return html`<uui-button-group role="group" aria-label=${this.localize.term("contentStudio_requestWhat")}>
      ${kinds.map(
        ({ value, term }) => html`<uui-button
          look=${this._request.kind === value ? "primary" : "outline"}
          aria-pressed=${this._request.kind === value ? "true" : "false"}
          data-testid=${`cs-request-kind-${value}`}
          ?disabled=${value === "translate" && this._languages.length < 2}
          label=${this.localize.term(term)}
          @click=${() => this.#choose({ kind: value, ...this.#startModel(value) })}
        ></uui-button>`,
      )}
    </uui-button-group>`;
  }

  #renderForm() {
    const r = this._request;
    const languages = this._languages.map((l) => ({ name: l.name, value: l.isoCode, selected: l.isoCode === r.culture }));
    const translate = r.kind === "translate";
    return html`${this.#renderKind()}
      <umbfy-content-studio-plan topic=${translate ? "translation" : "text"}></umbfy-content-studio-plan>
      ${languages.length > 1
        ? this.#select(
            "cs-rq-culture",
            translate ? "contentStudio_translationFrom" : "contentStudio_requestLanguage",
            languages,
            (culture) => {
              this.#choose({ culture });
              this.#pickOnlyTarget();
            },
          )
        : nothing}
      ${translate
        ? html`<fieldset>
            <legend>${this.localize.term("contentStudio_translationTo")}</legend>
            ${this.#targets().map((l) =>
              this.#checkbox(l.name, r.targetCultures.includes(l.isoCode), (checked) =>
                this.#choose({
                  targetCultures: checked ? [...r.targetCultures, l.isoCode] : r.targetCultures.filter((c) => c !== l.isoCode),
                }),
              ),
            )}
          </fieldset>`
        : html`${this.#select(
              "cs-rq-operation",
              "contentStudio_requestFocus",
              OPERATIONS.map((o) => ({ name: this.localize.term(o.term), value: o.value, selected: o.value === r.operation })),
              (operation) => this.#choose({ operation }),
            )}
            <div class="field">
              <uui-label for="cs-rq-instructions">${this.localize.term("contentStudio_requestInstructions")}</uui-label>
              <uui-textarea
                id="cs-rq-instructions"
                label=${this.localize.term("contentStudio_requestInstructions")}
                placeholder=${this.localize.term("contentStudio_requestInstructionsExample")}
                maxlength="4000"
                .value=${r.instructions}
                @input=${(e: Event) => this.#choose({ instructions: (e.target as HTMLInputElement).value })}
              ></uui-textarea>
            </div>`}
      <umbfy-content-studio-ai-model-select
        .models=${modelsFor(this._choices, r.kind)}
        .order=${this._choices?.tasks[r.kind] ?? []}
        .value=${{ connectionId: r.providerConnectionId, modelId: r.modelId }}
        @umbfy-ai-model-change=${(e: CustomEvent<AiJobModel>) =>
          this.#choose({ providerConnectionId: e.detail.connectionId, modelId: e.detail.modelId })}
      ></umbfy-content-studio-ai-model-select>
      <div class="options">
        ${this.#checkbox(
          this.localize.term("contentStudio_requestPagesBelow"),
          r.includePagesBelow,
          (includePagesBelow) => this.#choose({ includePagesBelow }),
          "cs-request-below",
        )}
        ${this.#checkbox(
          this.localize.term("contentStudio_requestUrgent"),
          r.highPriority,
          (highPriority) => this.#choose({ highPriority }),
          "cs-request-urgent",
        )}
      </div>`;
  }

  #renderPreview(preview: ContentRequestPreview) {
    const { included, skipped } = summarize(preview.items, (culture) => languageName(culture, this.localize.lang()));
    return html`<uui-box headline=${this.localize.term("contentStudio_requestSummary")} data-testid="cs-request-summary">
      ${included.length
        ? html`<ul>
              ${included.map((page) => html`<li>${page.name} <span class="muted">${page.languages}</span></li>`)}
            </ul>
            <p>${this.localize.term(
                "contentStudio_requestSentTo",
                [preview.connectionName, preview.modelId].filter(Boolean).join(" · "),
                preview.connectionHost,
              )}
            </p>
            ${preview.continuesWith.length
              ? html`<p>${this.localize.term("contentStudio_aiModelContinues", preview.continuesWith.join(", "))}</p>`
              : nothing}
            ${preview.includesBusinessContext
              ? html`<p>${this.localize.term("contentStudio_requestBusiness")}</p>`
              : nothing}
            <p>${this.localize.term("contentStudio_pageContentEstimate")}: ${this.localize.number(preview.estimatedUsage)} tokens</p>`
        : html`<p role="status">${this.localize.term("contentStudio_requestNothing")}</p>`}
      ${skipped.length
        ? html`<h4>${this.localize.term("contentStudio_requestSkipped")}</h4>
            <ul>
              ${skipped.map(({ reason, pages }) => html`<li>${pages} <span class="muted">${reason}</span></li>`)}
            </ul>`
        : nothing}
    </uui-box>`;
  }

  override render() {
    const r = this._request;
    const canCheck = r.providerConnectionId && (r.kind === "improve" || r.targetCultures.length > 0);
    return html`<umb-body-layout headline=${this.localize.term("contentStudio_requestAsk")}>
      <div class="body">
        ${this._pageName ? html`<h3>${this._pageName}</h3>` : nothing}
        ${this._loaded
          ? this._request.providerConnectionId
            ? this.#renderForm()
            : html`<p role="status">${this.localize.term(noModelTerm(this._choices))}</p>`
          : nothing}
        ${this._preview ? this.#renderPreview(this._preview) : nothing}
        ${this._busy ? html`<uui-loader></uui-loader>` : nothing}
        ${this._message ? html`<p role="alert" class="problem">${this._message}</p>` : nothing}
      </div>
      <uui-button
        slot="actions"
        label=${this.localize.term("general_close")}
        @click=${() => this.modalContext?.reject()}
      ></uui-button>
      ${this._preview?.confirmationBound
        ? html`<uui-button
            slot="actions"
            look="primary"
            color="positive"
            data-testid="cs-request-start"
            ?disabled=${this._busy}
            label=${this.localize.term("contentStudio_requestStart")}
            @click=${this.#start}
          ></uui-button>`
        : html`<uui-button
            slot="actions"
            look="primary"
            data-testid="cs-request-check"
            ?disabled=${this._busy || !this._loaded || !canCheck}
            label=${this.localize.term("contentStudio_requestCheck")}
            @click=${this.#check}
          ></uui-button>`}
    </umb-body-layout>`;
  }

  static override styles = [
    contentStudioSelectStyles,
    UmbTextStyles,
    css`
      .body {
        display: grid;
        gap: var(--uui-size-space-5);
      }
      h3 {
        margin: 0;
      }
      .field {
        display: grid;
        gap: var(--uui-size-space-1);
      }
      fieldset {
        border: 0;
        margin: 0;
        padding: 0;
        display: grid;
        gap: var(--uui-size-space-2);
      }
      legend {
        padding: 0;
        font-weight: 700;
      }
      .options {
        display: grid;
        gap: var(--uui-size-space-2);
      }
      ul {
        margin: 0;
        padding-left: 1.2rem;
        max-height: 14rem;
        overflow-y: auto;
      }
      .muted {
        display: block;
        color: var(--uui-color-text-alt);
      }
      .problem {
        color: var(--uui-color-danger);
        white-space: pre-line;
      }
    `,
  ];
}

export default ContentStudioRequestModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-request-modal": ContentStudioRequestModalElement;
  }
}
